using Client.Core.State;
using Shared.Data;

namespace Client.Core.Services;

public enum AutoPilotActionKind
{
    Move = 0,
    InteractNpc = 1,
    AttackTarget = 2,
    TeleportToNpc = 3,
}

public sealed record AutoPilotAction(
    AutoPilotActionKind Kind,
    MirDirection Direction = MirDirection.Up,
    bool Run = false,
    uint TargetObjectId = 0,
    int? NpcIndex = null);

/// <summary>
/// Pure state machine driving auto-pathing: cross-map navigation via
/// <see cref="IWorldNavigator"/>, local walking via <see cref="ILocalPathFinder"/>,
/// NPC interaction and monster hunting. Emits at most one <see cref="AutoPilotAction"/>
/// per <see cref="Step"/> call; the caller sends it to the session and calls
/// <see cref="OnMapChanged"/> whenever the client's map changes.
/// </summary>
public sealed class TaskAutoPilot
{
    private const int WalkIntervalMs = 600; // server MoveDelay
    private const int RunIntervalMs = 620; // a run covers 2 cells at the same server delay
    private const int MoveTimeoutMs = 1400; // move rejected/dropped — allow a retry
    private const int AttackIntervalMs = 900;
    private const int TeleportRetryMs = 3000;
    private const int MaxTeleportAttempts = 3;
    private const int StallTimeoutMs = 15000;
    private const int HuntSearchRadius = 12;

    private readonly ILocalPathFinder _localPathFinder;
    private readonly IWorldNavigator _worldNavigator;

    private readonly List<CorePoint> _localPath = new();

    private AutoPilotState _state = AutoPilotState.Idle;
    private string _description = string.Empty;
    private WorldRoute? _route;
    private int _hopIndex;
    private int? _targetMapIndex;
    private CorePoint? _targetPoint;
    private int? _questIndex;
    private int? _interactNpcIndex;
    private int? _huntMonsterIndex;
    private string _huntMonsterName = string.Empty;

    private CorePoint _lastSeenLocation;
    private CorePoint _pendingFrom;
    private long _lastMoveEmitMs;
    private long _lastAttackMs;
    private long _lastTeleportMs;
    private long _lastProgressMs = -1; // -1 = re-arm on next Step with the caller's clock
    private int _teleportAttempts;
    private bool _pendingMove;

    public TaskAutoPilot(ILocalPathFinder localPathFinder, IWorldNavigator worldNavigator)
    {
        _localPathFinder = localPathFinder ?? throw new ArgumentNullException(nameof(localPathFinder));
        _worldNavigator = worldNavigator ?? throw new ArgumentNullException(nameof(worldNavigator));
    }

    public AutoPilotStatus Status => new(
        _state,
        _description,
        _targetMapIndex,
        _targetPoint,
        _questIndex,
        RemainingHops: _route is null ? 0 : Math.Max(0, _route.Hops.Count - _hopIndex),
        RemainingLocalSteps: _localPath.Count);

    public bool IsActive =>
        _state is AutoPilotState.NavigatingMap or AutoPilotState.WalkingLocal or AutoPilotState.InteractingNpc or AutoPilotState.HuntingMonster;

    /// <summary>Routes to a map coordinate, optionally interacting with an NPC or hunting a monster on arrival.</summary>
    public bool StartRoute(WorldNavGraphData graph, WorldState world, PlayerState player, int targetMapIndex, CorePoint destination, int? questIndex = null, int? interactNpcIndex = null, int? huntMonsterIndex = null, string description = "")
    {
        ResetRoute();
        if (graph is null || world is null || player is null)
            return false;

        var route = _worldNavigator.FindRoute(graph, world.MapIndex, player.Location, targetMapIndex, destination);
        if (route is null || route.Hops.Count == 0)
        {
            _state = AutoPilotState.Blocked;
            _description = string.IsNullOrWhiteSpace(description) ? "No route found." : description + " — no route found.";
            return false;
        }

        _route = route;
        _hopIndex = 0;
        _targetMapIndex = targetMapIndex;
        _targetPoint = destination;
        _questIndex = questIndex;
        _interactNpcIndex = interactNpcIndex;
        _huntMonsterIndex = huntMonsterIndex;
        _huntMonsterName = ResolveMonsterName(graph, huntMonsterIndex);
        _description = description ?? string.Empty;
        _lastSeenLocation = player.Location;
        _lastProgressMs = -1;
        _state = AutoPilotState.NavigatingMap;
        return true;
    }

    /// <summary>Routes for a quest: turn in when completed, otherwise hunt the monster named in the task text or visit the quest NPC.</summary>
    public bool StartQuest(WorldNavGraphData graph, WorldState world, PlayerState player, CatalogState catalog, int questIndex)
    {
        ResetRoute();
        if (graph is null || world is null || player is null || catalog is null)
            return false;
        if (!catalog.Quests.TryGetValue(questIndex, out var quest) || quest is null)
            return false;

        ClientQuestProgress? progress = null;
        foreach (var entry in player.CurrentQuests)
        {
            if (entry.Id == questIndex || (entry.QuestInfo?.Index ?? -1) == questIndex)
            {
                progress = entry;
                break;
            }
        }

        string description = string.IsNullOrWhiteSpace(quest.Name) ? $"Quest {questIndex}" : $"Quest: {quest.Name}";

        if (progress?.Completed == true)
        {
            var finishNpc = ResolveNpc(graph, (int)quest.FinishNPCIndex);
            if (finishNpc is null)
                return false;
            return StartRoute(graph, world, player, finishNpc.MapIndex, new CorePoint(finishNpc.X, finishNpc.Y),
                questIndex, (int)quest.FinishNPCIndex, null, description + " — turn in");
        }

        var spawn = FindQuestMonsterSpawn(graph, quest, progress, world.MapIndex, player.Location);
        if (spawn is not null)
        {
            return StartRoute(graph, world, player, spawn.MapIndex, new CorePoint(spawn.X, spawn.Y),
                questIndex, null, spawn.MonsterIndex, description + $" — hunt {spawn.MonsterName}");
        }

        // Not completed and no monster match: head for the quest giver, or the
        // finish NPC once the quest has been taken.
        int preferred = progress is { Taken: true } ? (int)quest.FinishNPCIndex : (int)quest.NPCIndex;
        int alternate = preferred == (int)quest.FinishNPCIndex ? (int)quest.NPCIndex : (int)quest.FinishNPCIndex;
        foreach (int candidate in new[] { preferred, alternate })
        {
            if (candidate <= 0)
                continue;
            var npc = ResolveNpc(graph, candidate);
            if (npc is null)
                continue;
            return StartRoute(graph, world, player, npc.MapIndex, new CorePoint(npc.X, npc.Y),
                questIndex, candidate, null, description);
        }
        return false;
    }

    public void Cancel()
    {
        ResetRoute();
        _state = AutoPilotState.Idle;
        _description = string.Empty;
    }

    /// <summary>Called whenever the client's map changes: pops the hop that caused the transition and drops stale local pathing.</summary>
    public void OnMapChanged(int newMapIndex)
    {
        _localPath.Clear();
        _pendingMove = false;
        _lastProgressMs = -1;

        if (_route is null || _hopIndex >= _route.Hops.Count)
            return;

        WorldRouteHop hop = _route.Hops[_hopIndex];
        int expectedMap = hop.Kind switch
        {
            RouteHopKind.TakePortal => hop.TargetMapIndex ?? -1,
            RouteHopKind.NpcTeleport => hop.MapIndex,
            _ => -1, // walking hops do not change maps
        };
        if (expectedMap < 0)
            return;

        if (expectedMap == newMapIndex)
        {
            PopHop();
            if (_route is null || _hopIndex >= _route.Hops.Count)
            {
                _state = AutoPilotState.Completed;
                _description = string.IsNullOrWhiteSpace(_description) ? "Arrived." : _description + " — arrived.";
                return;
            }
            _state = AutoPilotState.NavigatingMap;
        }
        else
        {
            // Arrived somewhere the route did not expect — it is stale now.
            _route = null;
            _localPath.Clear();
            _state = AutoPilotState.Blocked;
            _description = string.IsNullOrWhiteSpace(_description) ? "Route invalidated." : _description + " — route invalidated.";
        }
    }

    /// <summary>Computes the next action, or null while waiting (movement in flight, teleport pending, no monster in sight…).</summary>
    public AutoPilotAction? Step(WorldState world, PlayerState player, long nowMs)
    {
        if (!IsActive || _state == AutoPilotState.InteractingNpc)
            return null;
        if (_route is null || _hopIndex >= _route.Hops.Count)
        {
            _state = AutoPilotState.Completed;
            _description = string.IsNullOrWhiteSpace(_description) ? "Arrived." : _description + " — arrived.";
            return null;
        }

        if (_lastProgressMs < 0)
        {
            _lastSeenLocation = player.Location;
            _lastProgressMs = nowMs;
        }
        else if (player.Location != _lastSeenLocation)
        {
            _lastSeenLocation = player.Location;
            _lastProgressMs = nowMs;
        }
        else if (_state is AutoPilotState.NavigatingMap or AutoPilotState.WalkingLocal && nowMs - _lastProgressMs > StallTimeoutMs)
        {
            _state = AutoPilotState.Blocked;
            _description = string.IsNullOrWhiteSpace(_description) ? "Auto-path stalled." : _description + " — stalled.";
            return null;
        }

        WorldRouteHop hop = _route.Hops[_hopIndex];
        bool isFinalHop = _hopIndex == _route.Hops.Count - 1;

        switch (hop.Kind)
        {
            case RouteHopKind.NpcTeleport:
                if (world.MapIndex == hop.MapIndex && player.Location.ChebyshevDistanceTo(hop.Destination) <= 2)
                {
                    PopHop();
                    if (_route is null || _hopIndex >= _route.Hops.Count)
                    {
                        _state = AutoPilotState.Completed;
                        _description = string.IsNullOrWhiteSpace(_description) ? "Arrived." : _description + " — arrived.";
                    }
                    else
                    {
                        _state = AutoPilotState.NavigatingMap;
                    }
                    return null;
                }
                return EmitTeleport(nowMs, hop);

            case RouteHopKind.TakePortal:
            case RouteHopKind.WalkToCoord:
                if (world.MapIndex != hop.MapIndex)
                    return null; // in transit — wait for OnMapChanged
                break;
        }

        if (_state == AutoPilotState.NavigatingMap)
            _state = AutoPilotState.WalkingLocal;

        // Hunting takes precedence on the final hop: attack or chase a matching monster.
        if (isFinalHop && _huntMonsterIndex is not null)
        {
            var monster = FindHuntTarget(world, player, _huntMonsterName);
            if (monster is not null)
                return HuntStep(world, player, nowMs, monster);
            if (_state == AutoPilotState.HuntingMonster)
                _state = AutoPilotState.WalkingLocal;
        }

        // Within talking range of the target NPC: interact instead of walking on.
        if (isFinalHop && _interactNpcIndex is not null)
        {
            var npc = FindNearestNpc(world, player.Location, 2);
            if (npc is not null)
            {
                _state = AutoPilotState.InteractingNpc;
                _lastProgressMs = nowMs;
                _localPath.Clear();
                return new AutoPilotAction(AutoPilotActionKind.InteractNpc, TargetObjectId: npc.ObjectId, NpcIndex: _interactNpcIndex);
            }
        }

        return WalkStep(world, player, nowMs, hop, isFinalHop);
    }

    private AutoPilotAction? WalkStep(WorldState world, PlayerState player, long nowMs, WorldRouteHop hop, bool isFinalHop)
    {
        // Drop steps the actor already walked (a run advances two cells).
        while (_localPath.Count > 0 && _localPath[0] == player.Location)
            _localPath.RemoveAt(0);

        bool atDestination = player.Location.ChebyshevDistanceTo(hop.Destination) == 0;
        if (!atDestination && (_localPath.Count == 0 || !_localPathFinder.ValidateRemainingPath(world.Grid, player.Location, _localPath, IsBlockedFor(world))))
        {
            _localPath.Clear();
            foreach (var point in _localPathFinder.FindPath(world.Grid, player.Location, hop.Destination, isBlocked: IsBlockedFor(world)))
                _localPath.Add(point);
        }

        if (_localPath.Count == 0)
        {
            if (!atDestination)
                return null; // unreachable (or still in flight) — the stall guard blocks eventually

            if (!isFinalHop)
                return null; // standing on a portal cell — wait for the server teleport

            if (_huntMonsterIndex is not null)
            {
                _state = AutoPilotState.HuntingMonster;
                return null; // arrived at the spawn area — wait for a monster
            }

            if (_interactNpcIndex is not null)
                return null; // NPC entity not visible yet — keep waiting

            _state = AutoPilotState.Completed;
            _description = string.IsNullOrWhiteSpace(_description) ? "Arrived." : _description + " — arrived.";
            return null;
        }

        return EmitNextLocalMove(world, player, nowMs);
    }

    private AutoPilotAction? HuntStep(WorldState world, PlayerState player, long nowMs, EntityModel monster)
    {
        _state = AutoPilotState.HuntingMonster;

        if (player.Location.ChebyshevDistanceTo(monster.Location) <= 1)
        {
            _localPath.Clear();
            if (nowMs - _lastAttackMs < AttackIntervalMs)
                return null; // hold position between attacks
            _lastAttackMs = nowMs;
            _lastProgressMs = nowMs;
            return new AutoPilotAction(AutoPilotActionKind.AttackTarget, DirectionTo(player.Location, monster.Location), TargetObjectId: monster.ObjectId);
        }

        // Chase: step straight at the monster when the cell is free, otherwise path around.
        MirDirection direction = DirectionTo(player.Location, monster.Location);
        CorePoint stepCell = StepCell(player.Location, direction);
        if (_pendingMove && player.Location != _pendingFrom)
            _pendingMove = false;
        if (_pendingMove && nowMs - _lastMoveEmitMs > MoveTimeoutMs)
            _pendingMove = false;
        if (_pendingMove || nowMs - _lastMoveEmitMs < WalkIntervalMs)
            return null;

        if (world.Grid.IsWalkable(stepCell.X, stepCell.Y) && !world.IsCellBlockedByEntity(stepCell.X, stepCell.Y, player.ObjectId))
        {
            _localPath.Clear();
            _pendingMove = true;
            _pendingFrom = player.Location;
            _lastMoveEmitMs = nowMs;
            _lastProgressMs = nowMs;
            return new AutoPilotAction(AutoPilotActionKind.Move, direction);
        }

        _localPath.Clear();
        foreach (var point in _localPathFinder.FindPath(world.Grid, player.Location, monster.Location, isBlocked: IsBlockedFor(world)))
            _localPath.Add(point);
        return EmitNextLocalMove(world, player, nowMs);
    }

    private AutoPilotAction? EmitNextLocalMove(WorldState world, PlayerState player, long nowMs)
    {
        while (_localPath.Count > 0 && _localPath[0] == player.Location)
            _localPath.RemoveAt(0);
        if (_localPath.Count == 0)
            return null;

        CorePoint next = _localPath[0];
        MirDirection direction = DirectionTo(player.Location, next);

        bool run = false;
        if (_localPath.Count >= 2 && player.HP >= 10)
        {
            CorePoint second = _localPath[1];
            CorePoint runCell = StepCell(next, direction);
            if (DirectionTo(next, second) == direction && world.Grid.IsWalkable(runCell.X, runCell.Y) && !world.IsCellBlockedByEntity(runCell.X, runCell.Y, player.ObjectId))
                run = true;
        }

        long interval = run ? RunIntervalMs : WalkIntervalMs;
        if (_pendingMove && player.Location != _pendingFrom)
            _pendingMove = false;
        if (_pendingMove && nowMs - _lastMoveEmitMs > MoveTimeoutMs)
            _pendingMove = false;
        if (_pendingMove || nowMs - _lastMoveEmitMs < interval)
            return null;

        _localPath.RemoveAt(0);
        if (run && _localPath.Count > 0 && _localPath[0] == StepCell(next, direction))
            _localPath.RemoveAt(0);

        _pendingMove = true;
        _pendingFrom = player.Location;
        _lastMoveEmitMs = nowMs;
        _lastProgressMs = nowMs;
        return new AutoPilotAction(AutoPilotActionKind.Move, direction, run);
    }

    private AutoPilotAction? EmitTeleport(long nowMs, WorldRouteHop hop)
    {
        if (_teleportAttempts >= MaxTeleportAttempts)
        {
            _state = AutoPilotState.Blocked;
            _description = string.IsNullOrWhiteSpace(_description) ? "NPC teleport unavailable." : _description + " — teleport unavailable.";
            return null;
        }
        if (_teleportAttempts > 0 && nowMs - _lastTeleportMs < TeleportRetryMs)
            return null;

        _teleportAttempts++;
        _lastTeleportMs = nowMs;
        _lastProgressMs = nowMs;
        return new AutoPilotAction(AutoPilotActionKind.TeleportToNpc, NpcIndex: hop.NpcIndex);
    }

    private void PopHop()
    {
        _hopIndex++;
        _teleportAttempts = 0;
        _localPath.Clear();
    }

    private void ResetRoute()
    {
        _route = null;
        _hopIndex = 0;
        _localPath.Clear();
        _targetMapIndex = null;
        _targetPoint = null;
        _questIndex = null;
        _interactNpcIndex = null;
        _huntMonsterIndex = null;
        _huntMonsterName = string.Empty;
        _teleportAttempts = 0;
        _pendingMove = false;
        _lastProgressMs = -1;
    }

    private static Func<int, int, bool> IsBlockedFor(WorldState world) => (x, y) => world.IsCellBlockedByEntity(x, y);

    private static MirDirection DirectionTo(CorePoint from, CorePoint to)
    {
        int dx = Math.Sign(to.X - from.X);
        int dy = Math.Sign(to.Y - from.Y);
        if (dy < 0)
            return dx > 0 ? MirDirection.UpRight : dx < 0 ? MirDirection.UpLeft : MirDirection.Up;
        if (dy > 0)
            return dx > 0 ? MirDirection.DownRight : dx < 0 ? MirDirection.DownLeft : MirDirection.Down;
        return dx > 0 ? MirDirection.Right : dx < 0 ? MirDirection.Left : MirDirection.Up;
    }

    private static CorePoint StepCell(CorePoint from, MirDirection direction) => direction switch
    {
        MirDirection.Up => from.Offset(0, -1),
        MirDirection.UpRight => from.Offset(1, -1),
        MirDirection.Right => from.Offset(1, 0),
        MirDirection.DownRight => from.Offset(1, 1),
        MirDirection.Down => from.Offset(0, 1),
        MirDirection.DownLeft => from.Offset(-1, 1),
        MirDirection.Left => from.Offset(-1, 0),
        MirDirection.UpLeft => from.Offset(-1, -1),
        _ => from,
    };

    private static EntityModel? FindNearestNpc(WorldState world, CorePoint origin, int radius)
    {
        EntityModel? best = null;
        int bestDistance = int.MaxValue;
        foreach (var entity in world.QueryNearby(origin, radius, e => e.Kind == EntityKind.Npc && !e.Dead && !e.Hidden))
        {
            int distance = origin.ChebyshevDistanceTo(entity.Location);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = entity;
            }
        }
        return best;
    }

    private static EntityModel? FindHuntTarget(WorldState world, PlayerState player, string monsterName)
    {
        EntityModel? best = null;
        int bestDistance = int.MaxValue;
        foreach (var entity in world.Entities.Values)
        {
            if (entity.Kind != EntityKind.Monster || entity.Dead || entity.Hidden)
                continue;
            if (!MatchesMonsterName(entity.Name, monsterName))
                continue;
            int distance = player.Location.ChebyshevDistanceTo(entity.Location);
            if (distance > HuntSearchRadius || distance >= bestDistance)
                continue;
            bestDistance = distance;
            best = entity;
        }
        return best;
    }

    private static bool MatchesMonsterName(string entityName, string monsterName)
    {
        if (string.IsNullOrWhiteSpace(monsterName))
            return true; // no name known — treat any living monster as a target
        if (string.IsNullOrWhiteSpace(entityName))
            return false;
        return entityName.Contains(monsterName, StringComparison.OrdinalIgnoreCase);
    }

    private static WorldNavNpcNode? ResolveNpc(WorldNavGraphData graph, int npcIndex)
    {
        foreach (var npc in graph.Npcs)
        {
            if (npc.NpcIndex == npcIndex)
                return npc;
        }
        return null;
    }

    private static string ResolveMonsterName(WorldNavGraphData graph, int? monsterIndex)
    {
        if (monsterIndex is null)
            return string.Empty;
        foreach (var spawn in graph.Spawns)
        {
            if (spawn.MonsterIndex == monsterIndex.Value)
                return spawn.MonsterName ?? string.Empty;
        }
        return string.Empty;
    }

    private static WorldNavMonsterSpawn? FindQuestMonsterSpawn(WorldNavGraphData graph, ClientQuestInfo quest, ClientQuestProgress? progress, int currentMapIndex, CorePoint playerLocation)
    {
        var taskTexts = new List<string>();
        if (quest.TaskDescription is not null)
            taskTexts.AddRange(quest.TaskDescription);
        if (progress?.TaskList is not null)
            taskTexts.AddRange(progress.TaskList);
        if (taskTexts.Count == 0)
            return null;

        WorldNavMonsterSpawn? best = null;
        int bestCost = int.MaxValue;
        foreach (var spawn in graph.Spawns)
        {
            if (string.IsNullOrWhiteSpace(spawn.MonsterName))
                continue;
            bool matches = false;
            foreach (string text in taskTexts)
            {
                if (!string.IsNullOrEmpty(text) && text.Contains(spawn.MonsterName, StringComparison.OrdinalIgnoreCase))
                {
                    matches = true;
                    break;
                }
            }
            if (!matches)
                continue;

            // Prefer the current map, then the closest spawn by walk distance.
            int cost = (spawn.MapIndex == currentMapIndex ? 0 : 1 << 20) + OctileDistance(playerLocation, new CorePoint(spawn.X, spawn.Y));
            if (cost < bestCost)
            {
                bestCost = cost;
                best = spawn;
            }
        }
        return best;
    }

    private static int OctileDistance(CorePoint from, CorePoint to)
    {
        int dx = Math.Abs(from.X - to.X);
        int dy = Math.Abs(from.Y - to.Y);
        return dx > dy
            ? 14 * dy + 10 * (dx - dy)
            : 14 * dx + 10 * (dy - dx);
    }
}
