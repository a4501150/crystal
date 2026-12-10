using Client.Core.State;
using Shared.Data;

namespace Client.Core.Services;

public enum RouteHopKind
{
    WalkToCoord = 0,
    TakePortal = 1,
    NpcTeleport = 2,
}

public sealed record WorldRouteHop(
    int MapIndex,
    string MapTitle,
    CorePoint Destination,
    RouteHopKind Kind,
    int? TargetMapIndex = null,
    int? NpcIndex = null);

public sealed record WorldRoute(
    IReadOnlyList<WorldRouteHop> Hops,
    int EstimatedCost);

public enum AutoPilotState
{
    Idle = 0,
    NavigatingMap = 1,
    WalkingLocal = 2,
    InteractingNpc = 3,
    HuntingMonster = 4,
    Completed = 5,
    Blocked = 6,
}

public sealed record AutoPilotStatus(
    AutoPilotState State,
    string Description,
    int? TargetMapIndex,
    CorePoint? TargetPoint,
    int? QuestIndex,
    int RemainingHops,
    int RemainingLocalSteps);

public enum TargetGroup
{
    Monster = 0,
    Player = 1,
}

public sealed record TargetEntry(
    uint ObjectId,
    EntityKind Kind,
    string Name,
    CorePoint Location,
    int Distance,
    byte PercentHealth,
    int Health,
    int MaxHealth,
    bool IsBoss,
    bool IsHostile,
    bool IsLocked);

public interface ILocalPathFinder
{
    IReadOnlyList<CorePoint> FindPath(IMapGrid grid, CorePoint start, CorePoint target, int maxNodes = 4096, Func<int, int, bool>? isBlocked = null);
    bool ValidateRemainingPath(IMapGrid grid, CorePoint current, IReadOnlyList<CorePoint> remaining, Func<int, int, bool>? isBlocked = null);
}

public interface IWorldNavigator
{
    WorldRoute? FindRoute(WorldNavGraphData graph, int startMapIndex, CorePoint startPos, int destMapIndex, CorePoint destPos, bool allowNpcTeleport = true);
    WorldRoute? FindRouteToNpc(WorldNavGraphData graph, int startMapIndex, CorePoint startPos, int npcIndex, bool allowNpcTeleport = true);
    WorldRoute? FindRouteToMonster(WorldNavGraphData graph, int startMapIndex, CorePoint startPos, int monsterIndex, bool allowNpcTeleport = true);
}

public interface ITargetSelector
{
    TargetGroup ActiveGroup { get; set; }
    uint? SelectedTargetId { get; }
    uint? LockedTargetId { get; }
    bool IsLocked { get; }

    IReadOnlyList<TargetEntry> GetTargets(WorldState world, PlayerState player, TargetGroup group, int maxRadius = 18);
    TargetEntry? SelectTarget(WorldState world, PlayerState player, uint objectId, bool lockIn = false);
    TargetEntry? CycleTarget(WorldState world, PlayerState player, TargetGroup group, int maxRadius = 18);
    void SetLock(bool locked);
    void ClearTarget();
    void Tick(WorldState world, PlayerState player, int maxLockRange = 20);
}

public interface ILocalizationService
{
    string CurrentLanguage { get; }
    IReadOnlyList<string> AvailableLanguages { get; }
    event Action<string>? LanguageChanged;

    void LoadFromDirectory(string clientTextDirectory);
    bool SetLanguage(string language, bool notifyServer = true);
    string T(ClientTextKeys key, params object[] args);
    string T(string key, string? fallback = null);
}
