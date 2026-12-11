using System.Drawing;
using Client.Core;
using Client.Core.Net;
using Client.Core.Services;
using Client.Core.State;
using Shared.Data;
using Xunit;
using C = ClientPackets;
using S = ServerPackets;

namespace Crystal.Tests;

internal sealed class FakeTransport : IGameTransport
{
    public bool IsConnected { get; private set; }
    public long BytesSent => Sent.Count;
    public long BytesReceived => 0;

    public Queue<Packet> Incoming { get; } = new();
    public List<Packet> Sent { get; } = new();

    public event Action? Connected;
    public event Action<string>? Disconnected;
    public event Action<string>? Error;

    public void Connect(string host, int port)
    {
        IsConnected = true;
        Connected?.Invoke();
    }

    public void Disconnect(string reason = "client requested")
    {
        if (!IsConnected) return;
        IsConnected = false;
        Disconnected?.Invoke(reason);
    }

    public void Enqueue(Packet packet)
    {
        if (IsConnected) Sent.Add(packet);
    }

    public void DrainReceived(Action<Packet> onPacket, long nowMs, long keepAliveIntervalMs = 2000)
    {
        while (Incoming.Count > 0)
            onPacket(Incoming.Dequeue());
    }

    public void PushServer(Packet packet) => Incoming.Enqueue(packet);
    public void RaiseError(string msg) => Error?.Invoke(msg);
    public void Dispose() => Disconnect("disposed");
}

[Collection("PacketStatic")]
public sealed class ClientCoreTests
{
    [Fact]
    public void LocalPathFinder_AvoidsObstaclesAndValidatesWithoutRecompute()
    {
        var grid = new SimpleMapGrid(12, 12, defaultWalkable: true);
        for (int y = 0; y < 8; y++)
            grid.SetWalkable(5, y, false);

        var finder = new LocalPathFinder();
        var path = finder.FindPath(grid, new CorePoint(2, 2), new CorePoint(8, 2));

        Assert.NotEmpty(path);
        Assert.Equal(new CorePoint(8, 2), path[^1]);
        Assert.DoesNotContain(path, p => p.X == 5 && p.Y < 8);

        Assert.True(finder.ValidateRemainingPath(grid, new CorePoint(2, 2), path));
        // Blocking the immediate next step invalidates the cached path
        grid.SetWalkable(path[0].X, path[0].Y, false);
        Assert.False(finder.ValidateRemainingPath(grid, new CorePoint(2, 2), path));
    }

    [Fact]
    public void WorldNavigator_FindsCrossMapPortalAndNpcTeleportRoutes()
    {
        var graph = new WorldNavGraphData
        {
            Maps =
            {
                new WorldNavMapNode { MapIndex = 1, FileName = "0", Title = "Bichon" },
                new WorldNavMapNode { MapIndex = 2, FileName = "1", Title = "Wooma" },
                new WorldNavMapNode { MapIndex = 3, FileName = "2", Title = "Zuma" },
            },
            Portals =
            {
                new WorldNavPortalEdge { SourceMapIndex = 1, SourceX = 100, SourceY = 100, DestMapIndex = 2, DestX = 10, DestY = 10 },
                new WorldNavPortalEdge { SourceMapIndex = 2, SourceX = 80, SourceY = 80, DestMapIndex = 3, DestX = 5, DestY = 5 },
            },
            Npcs =
            {
                new WorldNavNpcNode { NpcIndex = 77, Name = "ZumaGuide", MapIndex = 3, X = 20, Y = 20, CanTeleportTo = true },
            }
        };

        var nav = new WorldNavigator();

        var portalRoute = nav.FindRoute(graph, 1, new CorePoint(90, 90), 3, new CorePoint(40, 40), allowNpcTeleport: false);
        Assert.NotNull(portalRoute);
        Assert.Equal(3, portalRoute!.Hops.Count);
        Assert.Equal(RouteHopKind.TakePortal, portalRoute.Hops[0].Kind);
        Assert.Equal(2, portalRoute.Hops[0].TargetMapIndex);
        Assert.Equal(RouteHopKind.TakePortal, portalRoute.Hops[1].Kind);
        Assert.Equal(3, portalRoute.Hops[1].TargetMapIndex);
        Assert.Equal(RouteHopKind.WalkToCoord, portalRoute.Hops[2].Kind);

        var npcRoute = nav.FindRouteToNpc(graph, 1, new CorePoint(90, 90), 77, allowNpcTeleport: true);
        Assert.NotNull(npcRoute);
        Assert.Contains(npcRoute!.Hops, h => h.Kind == RouteHopKind.NpcTeleport && h.NpcIndex == 77);
    }

    [Fact]
    public void TargetSelector_GroupsMonstersAndPlayersAndRespectsLockIn()
    {
        var world = new WorldState();
        var player = new PlayerState { ObjectId = 1, Name = "Hero", Location = new CorePoint(50, 50), AttackMode = AttackMode.Peace };

        world.UpsertEntity(new EntityModel { ObjectId = 10, Kind = EntityKind.Monster, Name = "Hen", Location = new CorePoint(52, 50), PercentHealth = 100 });
        world.UpsertEntity(new EntityModel { ObjectId = 11, Kind = EntityKind.Monster, Name = "WoomaTaurus", Location = new CorePoint(56, 50), PercentHealth = 80, IsBoss = true });
        world.UpsertEntity(new EntityModel { ObjectId = 12, Kind = EntityKind.Monster, Name = "Skeleton(Ally)", Location = new CorePoint(51, 50), IsPet = true });
        world.UpsertEntity(new EntityModel { ObjectId = 20, Kind = EntityKind.Player, Name = "Rival", Location = new CorePoint(53, 50), PercentHealth = 90 });

        var selector = new TargetSelectorService();
        // In Peace mode, friendly summoned pet is excluded from Monster list
        var peaceMonsters = selector.GetTargets(world, player, TargetGroup.Monster);
        Assert.Equal(2, peaceMonsters.Count);
        Assert.Equal(11u, peaceMonsters[0].ObjectId); // Boss prioritized

        // In All mode, rival player is marked hostile
        player.AttackMode = AttackMode.All;
        var players = selector.GetTargets(world, player, TargetGroup.Player);
        Assert.Single(players);
        Assert.Equal(20u, players[0].ObjectId);
        Assert.True(players[0].IsHostile);

        var locked = selector.SelectTarget(world, player, 11, lockIn: true);
        Assert.NotNull(locked);
        Assert.True(selector.IsLocked);
        Assert.Equal(11u, selector.LockedTargetId);

        // Killing the locked target releases lock on Tick
        world.Entities[11].Dead = true;
        selector.Tick(world, player);
        Assert.False(selector.IsLocked);
        Assert.Null(selector.LockedTargetId);
    }

    [Fact]
    public void ClientSession_ProcessesHandshakeLoginWorldAndLiveLanguage()
    {
        var transport = new FakeTransport();
        var textDir = "/Users/jinyangli/src/Crystal/GameData/Text/Client";
        using var session = ClientSessionFactory.Create(transport, textDir, "English");

        session.Connect("127.0.0.1", 7000);
        transport.PushServer(new S.Connected());
        session.Tick(100);
        Assert.Contains(transport.Sent, p => p is C.ClientVersion);

        transport.PushServer(new S.ClientVersion { Result = 1 });
        session.Tick(200);
        Assert.Equal(SessionStage.Login, session.Stage);

        transport.PushServer(new S.LoginSuccess
        {
            Characters = new List<SelectInfo>
            {
                new() { Index = 1, Name = "HeroOne", Class = MirClass.Warrior, Gender = MirGender.Male, Level = 12 }
            }
        });
        session.Tick(300);
        Assert.Equal(SessionStage.Select, session.Stage);
        Assert.Single(session.Player.Characters);

        transport.PushServer(new S.MapInformation { FileName = "0", Title = "Bichon Province" });
        transport.PushServer(new S.UserInformation
        {
            ObjectID = 42,
            Name = "HeroOne",
            Location = new Point(100, 100),
            Direction = MirDirection.Down,
            Level = 12,
            HP = 250,
            MP = 100,
            Gold = 5000,
            Inventory = new UserItem[46],
            Equipment = new UserItem[14],
            QuestInventory = new UserItem[40],
        });
        session.Tick(400);
        Assert.Equal(SessionStage.InGame, session.Stage);
        Assert.Equal(42u, session.Player.ObjectId);
        Assert.Equal(new CorePoint(100, 100), session.Player.Location);

        // Live language switch sends C.SetLanguage and updates UI string lookup
        string enGameName = session.Localization.T(ClientTextKeys.GameName);
        session.SetLanguage("Chinese");
        string zhGameName = session.Localization.T(ClientTextKeys.GameName);
        Assert.Equal("Chinese", session.Localization.CurrentLanguage);
        Assert.Contains(transport.Sent, p => p is C.SetLanguage sl && sl.Language == "Chinese");
        Assert.False(string.IsNullOrWhiteSpace(enGameName));
        Assert.False(string.IsNullOrWhiteSpace(zhGameName));
    }

    [Fact]
    public void Packet_CompressedRoundTripSlicingFixWorks()
    {
        Packet.IsServer = false;
        var nav = new S.WorldNavGraph
        {
            Graph = new WorldNavGraphData
            {
                Maps = { new WorldNavMapNode { MapIndex = 1, FileName = "0", Title = "比奇省" } },
                Portals = { new WorldNavPortalEdge { SourceMapIndex = 1, SourceX = 10, SourceY = 20, DestMapIndex = 2, DestX = 30, DestY = 40 } }
            }
        };

        using var ms = new MemoryStream();
        nav.WritePacketTo(ms);
        byte[] wire = ms.ToArray();

        Assert.True(Packet.TryReceivePacket(wire, 0, wire.Length, out int consumed, out Packet decoded));
        Assert.Equal(wire.Length, consumed);
        var typed = Assert.IsType<S.WorldNavGraph>(decoded);
        Assert.Single(typed.Graph.Maps);
        Assert.Equal("比奇省", typed.Graph.Maps[0].Title);
    }
}
