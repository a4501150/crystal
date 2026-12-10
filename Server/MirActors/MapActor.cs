#nullable enable
using System.Drawing;
using System.Threading.Channels;
using Server.MirDatabase;
using Server.MirEnvir;
using Server.MirNetwork;
using Server.MirObjects;
using S = ServerPackets;

namespace Server.MirActors;

/// <summary>
/// Per-map actor: owns one or more <see cref="Map"/> instances and processes every inbound
/// message plus every object tick for them strictly single-threaded on its owning worker
/// thread, so maps owned by different actors never race on shared memory.
/// </summary>
public sealed class MapActor
{
    private const int EmptyMapProcessIntervalMs = 1000;
    private const int NearbyScanMargin = 2;
    private const int TransferSearchRadius = 12;
    private const int FollowerSearchRadius = 4;

    // PlayerObject exposes RefreshVisibleObjectsForTransfer() / ApplyMapEntryRulesForTransfer()
    // (Stage 5D): the transfer protocol calls them directly instead of via cached reflection.

    private readonly Channel<IMapMessage> _inbox = Channel.CreateUnbounded<IMapMessage>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private long _pendingMessageCount;
    private readonly long[] _nextEmptyProcess;
    private readonly Dictionary<Map, HashSet<MapObject>> _cellObjectRegistry = new();
    private readonly List<MapObject> _processScratch = new();

    private long _processedMessages;
    private long _ticksExecuted;
    private long _faultCount;

    public int ActorId { get; }
    public IReadOnlyList<Map> Maps { get; }

    // ---- Delegates injected by MapActorScheduler ----

    /// <summary>Executes a gameplay packet on this map actor's worker thread.</summary>
    public Action<MirConnection, Packet>? PacketExecutor { get; set; }

    /// <summary>Routes cross-map handoffs / rollbacks to the actor owning the target map.</summary>
    public Func<int, IMapMessage, bool>? RouteToMap { get; set; }

    /// <summary>Queues a dirty character snapshot to the PersistenceActor.</summary>
    public Action<PlayerObject>? OnPlayerDirty { get; set; }

    /// <summary>Notifies the SocialActor that a player moved to a new map.</summary>
    public Action<int, int, string>? OnPlayerMapUpdated { get; set; }

    /// <summary>Updates the connection's active map actor and flushes buffered packets.</summary>
    public Action<MapTransferBundle, MirConnection>? OnConnectionMapSwitched { get; set; }

    /// <summary>
    /// Fallback for <see cref="MapEconomyRefundMessage"/> when the player is no longer on any
    /// map owned by this actor — the item/gold must be delivered by mail instead so nothing is lost.
    /// </summary>
    public Action<MapEconomyRefundMessage>? OnRefundFallbackToMail { get; set; }

    /// <summary>Wake-up hook invoked after every successful <see cref="Post"/>.</summary>
    public Action? OnMessagePosted { get; set; }

    // ---- Telemetry ----

    public long ProcessedMessages => _processedMessages;
    public long TicksExecuted => _ticksExecuted;
    public long FaultCount => _faultCount;
    public long PendingMessages => Interlocked.Read(ref _pendingMessageCount);

    public bool HasPlayers
    {
        get
        {
            for (int i = 0; i < Maps.Count; i++)
            {
                if (Maps[i].Players.Count > 0) return true;
            }
            return false;
        }
    }

    public bool HasActiveWork => Interlocked.Read(ref _pendingMessageCount) > 0;

    public MapActor(int actorId, IReadOnlyList<Map> maps)
    {
        ActorId = actorId;
        Maps = maps ?? throw new ArgumentNullException(nameof(maps));

        _nextEmptyProcess = new long[maps.Count];
        for (int i = 0; i < maps.Count; i++)
        {
            Map map = maps[i];
            if (map == null) throw new ArgumentException("Map list contains a null entry.", nameof(maps));
            _cellObjectRegistry.Add(map, new HashSet<MapObject>());
        }
    }

    /// <summary>Writes a message to the inbox and wakes the owning worker via <see cref="OnMessagePosted"/>.</summary>
    public bool Post(IMapMessage message)
    {
        if (message == null) return false;
        if (!_inbox.Writer.TryWrite(message)) return false;

        Interlocked.Increment(ref _pendingMessageCount);
        OnMessagePosted?.Invoke();
        return true;
    }

    /// <summary>
    /// Reads up to <paramref name="maxBatch"/> messages from the inbox and handles every
    /// <see cref="IMapMessage"/> strictly single-threaded, each with an isolated try/catch.
    /// </summary>
    public int DrainMessages(int maxBatch = 256)
    {
        if (maxBatch <= 0) return 0;

        ChannelReader<IMapMessage> reader = _inbox.Reader;
        int drained = 0;
        while (drained < maxBatch && reader.TryRead(out IMapMessage? message))
        {
            if (message == null) continue;

            drained++;
            Interlocked.Decrement(ref _pendingMessageCount);
            Interlocked.Increment(ref _processedMessages);
            try
            {
                HandleMessage(message);
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _faultCount);
                Log("message handling failed", ex);
            }
        }
        return drained;
    }

    private void HandleMessage(IMapMessage message)
    {
        switch (message)
        {
            case MapConnectionPacketMessage m:
                PacketExecutor?.Invoke(m.Connection, m.Packet);
                break;

            case MapTransferInMessage m:
                HandleTransferIn(m.Bundle);
                break;

            case MapTransferRollbackMessage m:
                HandleTransferRollback(m.Bundle);
                break;

            case MapEnterPlayerMessage m:
                HandleEnterPlayer(m);
                break;

            case MapDisconnectPlayerMessage m:
                HandleDisconnectPlayer(m);
                break;

            case MapEconomyRefundMessage m:
                HandleEconomyRefund(m);
                break;

            case MapGrantBonusExpMessage m:
                HandleGrantBonusExp(m);
                break;

            case MapSendPacketToPlayerMessage m:
                HandleSendPacketToPlayer(m);
                break;

            case MapCallbackMessage m:
                HandleCallback(m.Callback);
                break;

            default:
                Log("dropping unknown message type " + message.GetType().Name, null);
                break;
        }
    }

    // ---- Tick ----

    /// <summary>
    /// Advances every owned map. Maps with players get the full process cadence; empty maps
    /// only run a lightweight <see cref="Map.Process"/> (respawn check, doors, hazards,
    /// map-local delayed actions) once per <see cref="EmptyMapProcessIntervalMs"/>.
    /// </summary>
    public void Tick(long nowMs)
    {
        Interlocked.Increment(ref _ticksExecuted);

        for (int i = 0; i < Maps.Count; i++)
        {
            Map map = Maps[i];
            try
            {
                if (map.Players.Count > 0)
                {
                    TickActiveMap(map, nowMs);
                }
                else if (nowMs >= _nextEmptyProcess[i])
                {
                    _nextEmptyProcess[i] = nowMs + EmptyMapProcessIntervalMs + (i % 16) * 125;
                    map.Process();
                }
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _faultCount);
                Log("tick failed for map " + map.Info.Index, ex);
            }
        }
    }

    private void TickActiveMap(Map map, long nowMs)
    {
        // Doors, respawns, lightning/fire hazards, map-local ActionList.
        map.Process();

        // Due objects strictly owned by this map, each isolated so one bad object
        // cannot stall the whole actor.
        ProcessDueList(map.Players, nowMs);
        ProcessDueList(map.Heroes, nowMs);
        ProcessDueList(map.Spells, nowMs);
        ProcessDueList(map.NPCs, nowMs);

        // Monsters, creatures, ground items and decorations live only in the map's cells
        // (no per-map list in the legacy engine). A registry is maintained from cell scans
        // around players so they can be processed here without racing any other actor.
        UpdateCellObjectRegistry(map);
        ProcessDueCellObjects(map, nowMs);
    }

    private void ProcessDueList<T>(List<T> list, long nowMs) where T : MapObject
    {
        for (int i = 0; i < list.Count; i++)
        {
            MapObject? ob = list[i];
            if (ob == null || ob.Node == null) continue;
            if (nowMs <= ob.OperateTime) continue;

            try
            {
                ob.Process();
                ob.SetOperateTime();
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _faultCount);
                Log("process failed for " + ob.GetType().Name, ex);
            }
        }
    }

    private void UpdateCellObjectRegistry(Map map)
    {
        if (map.Cells == null) return;

        HashSet<MapObject> registry = _cellObjectRegistry[map];
        int width = map.Width;
        int height = map.Height;

        List<PlayerObject> players = map.Players;
        for (int p = 0; p < players.Count; p++)
        {
            PlayerObject? player = players[p];
            if (player == null || player.Node == null) continue;

            Point loc = player.CurrentLocation;
            int minX = Math.Max(0, loc.X - Globals.DataRange - NearbyScanMargin);
            int maxX = Math.Min(width - 1, loc.X + Globals.DataRange + NearbyScanMargin);
            int minY = Math.Max(0, loc.Y - Globals.DataRange - NearbyScanMargin);
            int maxY = Math.Min(height - 1, loc.Y + Globals.DataRange + NearbyScanMargin);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Cell? cell = map.Cells[x, y];
                    if (cell == null || !cell.Valid || cell.Objects == null) continue;

                    List<MapObject> objects = cell.Objects;
                    for (int k = 0; k < objects.Count; k++)
                    {
                        MapObject? ob = objects[k];
                        if (ob == null) continue;

                        // Players, merchants, spells and heroes have their own per-map lists
                        // and are processed above; everything else lives only in cells.
                        ObjectType race = ob.Race;
                        if (race == ObjectType.Player || race == ObjectType.Merchant ||
                            race == ObjectType.Spell || race == ObjectType.Hero) continue;

                        registry.Add(ob);
                    }
                }
            }
        }
    }

    private void ProcessDueCellObjects(Map map, long nowMs)
    {
        HashSet<MapObject> registry = _cellObjectRegistry[map];
        if (registry.Count == 0) return;

        _processScratch.Clear();
        _processScratch.AddRange(registry);

        for (int i = 0; i < _processScratch.Count; i++)
        {
            MapObject? ob = _processScratch[i];
            if (ob == null) continue;
            if (ob.Node == null || !ReferenceEquals(ob.CurrentMap, map) || ob is MonsterObject { Dead: true })
            {
                registry.Remove(ob);
                continue;
            }
            if (nowMs <= ob.OperateTime) continue;

            try
            {
                ob.Process();
                ob.SetOperateTime();
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _faultCount);
                Log("cell object process failed for " + ob.GetType().Name, ex);
            }
        }
    }

    // ---- Source side: One-Way Player Transfer Protocol ----

    /// <summary>
    /// Detaches a player (plus pets and hero) from its current map and returns an immutable
    /// <see cref="MapTransferBundle"/> ready to be posted to the destination <see cref="MapActor"/>
    /// via <see cref="MapActorScheduler.TransferPlayer"/>. Must be called on this actor's thread.
    /// The player's <c>CurrentMap</c> keeps pointing at the source map during flight so a
    /// rollback returns to a coherent state.
    /// </summary>
    public MapTransferBundle DetachPlayerForTransfer(
        PlayerObject player,
        int targetMapIndex,
        Point targetLocation,
        MapTransferReason reason,
        bool randomizeIfBlocked = true,
        Action<bool>? onCompleted = null)
    {
        if (player == null) throw new ArgumentNullException(nameof(player));

        Map? sourceMap = player.CurrentMap;
        MapTransferBundle bundle = new MapTransferBundle
        {
            Player = player,
            SourceMapIndex = sourceMap != null ? sourceMap.Info.Index : player.CurrentMapIndex,
            SourceLocation = player.CurrentLocation,
            TargetMapIndex = targetMapIndex,
            TargetLocation = targetLocation,
            Reason = reason,
            RandomizeIfBlocked = randomizeIfBlocked,
            OnCompleted = onCompleted,
        };

        // Never carry an open trade (or item rental) across maps.
        player.TradeCancel();
        if (player.ItemRentalPartner != null) player.CancelItemRental();

        // Detach pets with the full logout-style unhook (cell removal + Envir node cleanup)
        // so they can be cleanly re-spawned on the destination map.
        for (int i = player.Pets.Count - 1; i >= 0; i--)
        {
            MonsterObject? pet = player.Pets[i];
            if (pet == null || pet.Dead) continue;

            pet.Target = null;
            pet.ActionList.Clear();
            if (pet.CurrentMap != null && pet.Node != null)
            {
                Envir.Main.MonsterCount--;
                pet.CurrentMap.MonsterCount--;
                pet.CurrentMap.RemoveObject(pet);
                pet.Despawn();
            }
            bundle.DetachedPets.Add(pet);
        }

        // Detach the hero, keeping the live instance for re-attachment.
        if (player.Hero != null)
        {
            bundle.DetachedHero = player.Hero;
            player.Hero.Despawn();
        }

        // Remove the player from the source map and tell nearby observers.
        if (sourceMap != null)
        {
            sourceMap.RemoveObject(player);
            player.Broadcast(new S.ObjectRemove { ObjectID = player.ObjectID });
        }

        return bundle;
    }

    // ---- Destination side: One-Way Player Transfer Protocol ----

    private void HandleTransferIn(MapTransferBundle bundle)
    {
        PlayerObject player = bundle.Player;

        Map? targetMap = FindOwnedMap(bundle.TargetMapIndex);
        if (targetMap == null)
        {
            Log("transfer-in: target map " + bundle.TargetMapIndex + " is not owned by actor " + ActorId, null);
            Rollback(bundle, "Destination map not owned by this actor");
            return;
        }

        // 1. Validate the destination cell; find the nearest valid cell when allowed.
        Point dest = bundle.TargetLocation;
        if (!targetMap.ValidPoint(dest))
        {
            if (!bundle.RandomizeIfBlocked)
            {
                Rollback(bundle, "Destination cell is blocked");
                return;
            }

            Point near = FindNearestValidPoint(targetMap, dest, TransferSearchRadius);
            if (!targetMap.ValidPoint(near)) near = GetRandomWalkablePoint(targetMap);
            if (!targetMap.ValidPoint(near))
            {
                Rollback(bundle, "No valid destination cell found");
                return;
            }
            dest = near;
        }

        // 2. Attach the player to the destination map.
        DetachFromOwnedMap(player, targetMap);
        player.CurrentMap = targetMap;
        player.CurrentLocation = dest;
        targetMap.AddObject(player);
        player.MovementTime = Envir.Main.Time + PlayerObject.MovementDelay;

        UpdateBindInfo(player, targetMap);
        player.Enqueue(GetMapChangedPacket(targetMap, player));
        if (player.RidingMount) player.RefreshMount();
        InvokeGetObjects(player);

        // 3. Re-attach pets near the player; stale target/action state is cleared per pet.
        ReattachPets(bundle, targetMap, dest);

        // 4. Apply destination entry rules (NoPets freeze, NoHero despawn, NoGroup,
        //    MapEnter NPC hook, party UI refresh) with full parity to the legacy path.
        InvokeApplyMapEntryRules(player, mapChanged: true);

        ReattachHero(bundle, targetMap, dest);
        ClearStaleCrossMapActions(player, targetMap);
        player.CheckConquest(true);

        // 5. Notify the surrounding actors.
        OnConnectionMapSwitched?.Invoke(bundle, player.Connection);
        OnPlayerMapUpdated?.Invoke(player.Info.Index, targetMap.Info.Index, targetMap.Info.Title);
        OnPlayerDirty?.Invoke(player);
        bundle.OnCompleted?.Invoke(true);
    }

    /// <summary>Rollback side of the transfer protocol: re-attach everything on the source map.</summary>
    private void HandleTransferRollback(MapTransferBundle bundle)
    {
        Map? sourceMap = FindOwnedMap(bundle.SourceMapIndex);
        if (sourceMap == null)
        {
            // Last resort after mis-routing: attach to the Envir map instance anyway so the
            // player never vanishes; ownership discipline is already broken at this point.
            sourceMap = Envir.Main.GetMap(bundle.SourceMapIndex);
        }
        if (sourceMap == null)
        {
            Log("rollback: source map " + bundle.SourceMapIndex + " does not exist; player " + bundle.Player.Name + " could not be re-attached", null);
            bundle.OnCompleted?.Invoke(false);
            return;
        }

        PlayerObject player = bundle.Player;
        Point dest = ResolveSpawnPoint(sourceMap, bundle.SourceLocation, player.CurrentLocation);

        DetachFromOwnedMap(player, sourceMap);
        player.CurrentMap = sourceMap;
        player.CurrentLocation = dest;
        sourceMap.AddObject(player);
        player.MovementTime = Envir.Main.Time + PlayerObject.MovementDelay;

        UpdateBindInfo(player, sourceMap);
        player.Enqueue(GetMapChangedPacket(sourceMap, player));
        if (player.RidingMount) player.RefreshMount();
        InvokeGetObjects(player);

        ReattachPets(bundle, sourceMap, dest);
        if (sourceMap.Info.NoPets) FreezePetsForNoPets(player);
        ReattachHero(bundle, sourceMap, dest);
        ClearStaleCrossMapActions(player, sourceMap);
        player.CheckConquest(true);

        OnConnectionMapSwitched?.Invoke(bundle, player.Connection);
        OnPlayerMapUpdated?.Invoke(player.Info.Index, sourceMap.Info.Index, sourceMap.Info.Title);
        OnPlayerDirty?.Invoke(player);
        bundle.OnCompleted?.Invoke(false);
    }

    private void Rollback(MapTransferBundle bundle, string reason)
    {
        Func<int, IMapMessage, bool>? route = RouteToMap;
        bool posted = route != null && route(bundle.SourceMapIndex, new MapTransferRollbackMessage(bundle, reason));
        if (!posted)
        {
            Log("rollback to map " + bundle.SourceMapIndex + " failed: " + reason, null);
            bundle.OnCompleted?.Invoke(false);
        }
    }

    // ---- Player entry / exit ----

    private void HandleEnterPlayer(MapEnterPlayerMessage message)
    {
        PlayerObject player = message.Player;

        Map? map = ResolveOwnedMap(player);
        if (map == null)
        {
            Log("enter-player: no owned map for player " + player.Name + " (map index " + player.CurrentMapIndex + ")", null);
            return;
        }

        if (!map.Players.Contains(player))
        {
            Point dest = ResolveSpawnPoint(map, message.SpawnLocation, player.CurrentLocation);
            if (!map.ValidPoint(dest))
            {
                Log("enter-player: no valid spawn point on map " + map.Info.Index + " for player " + player.Name, null);
                return;
            }

            DetachFromOwnedMap(player, map);
            player.CurrentMap = map;
            player.CurrentLocation = dest;
            map.AddObject(player);
            player.MovementTime = Envir.Main.Time + PlayerObject.MovementDelay;

            if (message.InitialEntry)
            {
                // The StartGame flow owns the full greeting sequence; just make the newcomer
                // aware of its surroundings.
                InvokeGetObjects(player);
            }
            else
            {
                player.Enqueue(GetMapChangedPacket(map, player));
                InvokeGetObjects(player);
                InvokeApplyMapEntryRules(player, mapChanged: true);
                UpdateBindInfo(player, map);
                player.CheckConquest(true);
            }
        }

        OnPlayerMapUpdated?.Invoke(player.Info.Index, map.Info.Index, map.Info.Title);
        OnPlayerDirty?.Invoke(player);
    }

    private void HandleDisconnectPlayer(MapDisconnectPlayerMessage message)
    {
        PlayerObject player = message.Player;

        // Cancel everything that is map-local and must never survive the disconnect.
        player.TradeCancel();
        player.CancelItemRental();

        // Pets: full logout-style cleanup so nothing lingers in the map cells or registries.
        for (int i = player.Pets.Count - 1; i >= 0; i--)
        {
            MonsterObject? pet = player.Pets[i];
            player.Pets.RemoveAt(i);
            if (pet == null || pet.Dead) continue;

            if (pet.CurrentMap != null && pet.Node != null)
            {
                Envir.Main.MonsterCount--;
                pet.CurrentMap.MonsterCount--;
                pet.CurrentMap.RemoveObject(pet);
                pet.Despawn();
            }
        }

        player.DespawnHero();

        Map? map = player.CurrentMap;
        if (map != null)
        {
            map.RemoveObject(player);
            player.Broadcast(new S.ObjectRemove { ObjectID = player.ObjectID });
        }

        // Note: player.Despawn() / Envir.Players teardown stays with the connection layer;
        // this handler only cleans map-local state.
        OnPlayerDirty?.Invoke(player);
    }

    // ---- Player-scoped utility messages ----

    private void HandleEconomyRefund(MapEconomyRefundMessage message)
    {
        PlayerObject? player = FindPlayerByCharacterIndex(message.CharacterIndex);
        if (player == null)
        {
            // Player already moved on or logged out — nothing may vanish, hand it to mail.
            OnRefundFallbackToMail?.Invoke(message);
            return;
        }

        if (message.Item != null) player.GainItem(message.Item);
        if (message.Gold > 0) player.GainGold(message.Gold);
        OnPlayerDirty?.Invoke(player);
    }

    private void HandleGrantBonusExp(MapGrantBonusExpMessage message)
    {
        PlayerObject? player = FindPlayerByCharacterIndex(message.CharacterIndex);
        if (player == null) return;
        player.GainExp(message.Amount);
    }

    private void HandleSendPacketToPlayer(MapSendPacketToPlayerMessage message)
    {
        PlayerObject? player = FindPlayerByCharacterIndex(message.CharacterIndex);
        if (player == null) return;
        player.Enqueue(message.Packet);
    }

    /// <summary>
    /// Runs the callback safely on this actor's thread. Because an actor may own several maps,
    /// the callback is invoked once per owned map; callbacks targeting one specific map should
    /// filter on the received map's index.
    /// </summary>
    private void HandleCallback(Action<Map> callback)
    {
        for (int i = 0; i < Maps.Count; i++)
        {
            callback(Maps[i]);
        }
    }

    // ---- Helpers ----

    private Map? FindOwnedMap(int mapIndex)
    {
        for (int i = 0; i < Maps.Count; i++)
        {
            if (Maps[i].Info.Index == mapIndex) return Maps[i];
        }
        return null;
    }

    private bool IsOwned(Map map)
    {
        for (int i = 0; i < Maps.Count; i++)
        {
            if (ReferenceEquals(Maps[i], map)) return true;
        }
        return false;
    }

    private Map? ResolveOwnedMap(PlayerObject player)
    {
        Map? current = player.CurrentMap;
        if (current != null && IsOwned(current)) return current;
        return FindOwnedMap(player.CurrentMapIndex);
    }

    private PlayerObject? FindPlayerByCharacterIndex(int characterIndex)
    {
        for (int i = 0; i < Maps.Count; i++)
        {
            List<PlayerObject> players = Maps[i].Players;
            for (int j = 0; j < players.Count; j++)
            {
                PlayerObject? player = players[j];
                if (player == null || player.Info == null) continue;
                if (player.Info.Index == characterIndex) return player;
            }
        }
        return null;
    }

    /// <summary>Safety net: if the player is still attached to another map owned by this actor, detach there first.</summary>
    private void DetachFromOwnedMap(PlayerObject player, Map keepMap)
    {
        Map? current = player.CurrentMap;
        if (current == null || ReferenceEquals(current, keepMap)) return;
        if (!IsOwned(current)) return; // never touch another actor's map from this thread

        current.RemoveObject(player);
        player.Broadcast(new S.ObjectRemove { ObjectID = player.ObjectID });
    }

    private static Point ResolveSpawnPoint(Map map, Point preferred, Point fallback)
    {
        if (map.ValidPoint(preferred)) return preferred;
        if (map.ValidPoint(fallback)) return fallback;

        Point near = FindNearestValidPoint(map, fallback, TransferSearchRadius);
        if (map.ValidPoint(near)) return near;

        near = GetRandomWalkablePoint(map);
        if (map.ValidPoint(near)) return near;

        return preferred;
    }

    /// <summary>Spiral search for the closest valid cell; returns <paramref name="center"/> when it is already valid.</summary>
    private static Point FindNearestValidPoint(Map map, Point center, int maxRadius)
    {
        if (map.ValidPoint(center)) return center;

        for (int radius = 1; radius <= maxRadius; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius) continue;

                    Point candidate = new Point(center.X + dx, center.Y + dy);
                    if (map.ValidPoint(candidate)) return candidate;
                }
            }
        }
        return center;
    }

    private static Point GetRandomWalkablePoint(Map map)
    {
        List<Point> walkable = map.WalkableCells;
        if (walkable == null || walkable.Count == 0) return new Point(-1, -1);
        return walkable[Envir.Main.Random.Next(walkable.Count)];
    }

    private static S.MapChanged GetMapChangedPacket(Map map, PlayerObject player)
    {
        string title = Server.MirLocalization.BilingualCatalog.Instance.GetMapTitle(
            player?.Connection?.Language ?? Settings.Language, map.Info.Index, map.Info.Title);
        return new S.MapChanged
        {
            MapIndex = map.Info.Index,
            FileName = map.Info.FileName,
            Title = title,
            Weather = map.Info.WeatherParticles,
            MiniMap = map.Info.MiniMap,
            BigMap = map.Info.BigMap,
            Lights = map.Info.Light,
            Location = player.CurrentLocation,
            Direction = player.Direction,
            MapDarkLight = map.Info.MapDarkLight,
            Music = map.Info.Music
        };
    }

    private static void UpdateBindInfo(PlayerObject player, Map map)
    {
        SafeZoneInfo? szi = map.GetSafeZone(player.CurrentLocation);
        if (szi != null)
        {
            player.BindLocation = szi.Location;
            player.BindMapIndex = map.Info.Index;
            player.InSafeZone = true;
        }
        else
        {
            player.InSafeZone = false;
        }
    }

    private static void ReattachPets(MapTransferBundle bundle, Map map, Point center)
    {
        List<MonsterObject> pets = bundle.DetachedPets;
        for (int i = 0; i < pets.Count; i++)
        {
            MonsterObject? pet = pets[i];
            if (pet == null || pet.Dead) continue;

            pet.Target = null;
            pet.ActionList.Clear();

            Point p = FindNearestValidPoint(map, center, FollowerSearchRadius);
            if (!map.ValidPoint(p)) p = GetRandomWalkablePoint(map);

            if (map.ValidPoint(p))
            {
                if (!pet.Spawn(map, p) && map.ValidPoint(center)) pet.Spawn(map, center);
            }
        }
    }

    private static void ReattachHero(MapTransferBundle bundle, Map map, Point center)
    {
        HeroObject? hero = bundle.DetachedHero;
        if (hero == null) return;

        PlayerObject player = bundle.Player;
        if (map.Info.NoHero)
        {
            player.DespawnHero();
            return;
        }
        if (player.Hero != null && !ReferenceEquals(player.Hero, hero)) return;

        player.Hero = hero;

        Point p = FindNearestValidPoint(map, center, FollowerSearchRadius);
        if (map.ValidPoint(p)) hero.Spawn(map, p);
        else if (map.ValidPoint(center)) hero.Spawn(map, center);
        else player.DespawnHero();
    }

    private static void FreezePetsForNoPets(PlayerObject player)
    {
        for (int i = 0; i < player.Pets.Count; i++)
        {
            MonsterObject? pet = player.Pets[i];
            if (pet == null || pet.Dead || pet.IgnoresNoPetRestriction) continue;

            pet.Target = null;
            pet.Frozen = true;
            pet.PMode = PetMode.None;
            pet.Broadcast(new S.ObjectTurn { Direction = pet.Direction, Location = pet.CurrentLocation });
        }
    }

    /// <summary>
    /// Removes delayed actions that reference maps/objects left behind on other maps, so stale
    /// cross-map work never executes on (or mutates) the wrong actor's state.
    /// </summary>
    private static void ClearStaleCrossMapActions(PlayerObject player, Map map)
    {
        List<DelayedAction> actions = player.ActionList;
        for (int i = actions.Count - 1; i >= 0; i--)
        {
            DelayedAction? action = actions[i];
            if (action?.Params == null) continue;

            bool stale = false;
            for (int p = 0; p < action.Params.Length; p++)
            {
                object? param = action.Params[p];
                if (param is Map targetMap && !ReferenceEquals(targetMap, map))
                {
                    stale = true;
                    break;
                }
                if (param is MapObject target && !ReferenceEquals(target, player) &&
                    target.CurrentMap != null && !ReferenceEquals(target.CurrentMap, map))
                {
                    stale = true;
                    break;
                }
            }
            if (stale) actions.RemoveAt(i);
        }
    }

    private void InvokeGetObjects(PlayerObject player)
    {
        try
        {
            player.RefreshVisibleObjectsForTransfer();
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _faultCount);
            Log("GetObjects invocation failed", ex);
        }
    }

    private void InvokeApplyMapEntryRules(PlayerObject player, bool mapChanged)
    {
        try
        {
            player.ApplyMapEntryRulesForTransfer(mapChanged);
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _faultCount);
            Log("ApplyMapEntryRules invocation failed", ex);
        }
    }

    private void Log(string message, Exception? ex)
    {
        try
        {
            string text = "[MapActor " + ActorId + "] " + message;
            MessageQueue.Instance.Enqueue(ex != null ? text + ": " + ex : text);
        }
        catch
        {
            // Logging must never break the actor.
        }
    }
}
