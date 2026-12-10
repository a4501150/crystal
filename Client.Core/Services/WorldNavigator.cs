using Shared.Data;

namespace Client.Core.Services;

/// <summary>
/// Computes cross-map routes over a <see cref="WorldNavGraphData"/> navigation
/// graph: portals become map-to-map edges and (optionally) NPCs flagged
/// <c>CanTeleportTo</c> act as direct jump edges. Local walking inside a map is
/// left to <see cref="LocalPathFinder"/>; edge costs only estimate the walk
/// distance between coordinates.
/// </summary>
public sealed class WorldNavigator : IWorldNavigator
{
    private const int PortalBaseCost = 20;
    private const int NeedMovePortalCost = 40;
    private const int NpcTeleportCost = 50;

    public WorldRoute? FindRoute(WorldNavGraphData graph, int startMapIndex, CorePoint startPos, int destMapIndex, CorePoint destPos, bool allowNpcTeleport = true)
    {
        if (graph is null)
            return null;

        if (startMapIndex == destMapIndex)
        {
            var hop = new WorldRouteHop(destMapIndex, GetMapTitle(graph, destMapIndex), destPos, RouteHopKind.WalkToCoord);
            return new WorldRoute(new[] { hop }, OctileDistance(startPos, destPos));
        }

        return SearchCrossMap(graph, startMapIndex, startPos, destMapIndex, destPos, allowNpcTeleport);
    }

    public WorldRoute? FindRouteToNpc(WorldNavGraphData graph, int startMapIndex, CorePoint startPos, int npcIndex, bool allowNpcTeleport = true)
    {
        if (graph is null)
            return null;

        foreach (var npc in graph.Npcs)
        {
            if (npc.NpcIndex != npcIndex)
                continue;
            return FindRoute(graph, startMapIndex, startPos, npc.MapIndex, new CorePoint(npc.X, npc.Y), allowNpcTeleport);
        }
        return null;
    }

    public WorldRoute? FindRouteToMonster(WorldNavGraphData graph, int startMapIndex, CorePoint startPos, int monsterIndex, bool allowNpcTeleport = true)
    {
        if (graph is null)
            return null;

        WorldRoute? best = null;
        var visited = new HashSet<(int MapIndex, int X, int Y)>();
        foreach (var spawn in graph.Spawns)
        {
            if (spawn.MonsterIndex != monsterIndex)
                continue;
            if (!visited.Add((spawn.MapIndex, spawn.X, spawn.Y)))
                continue;

            var route = FindRoute(graph, startMapIndex, startPos, spawn.MapIndex, new CorePoint(spawn.X, spawn.Y), allowNpcTeleport);
            if (route is not null && (best is null || route.EstimatedCost < best.EstimatedCost))
                best = route;
        }
        return best;
    }

    /// <summary>
    /// Dijkstra over ("portal endpoint") states. A state is (map, x, y); edges:
    /// walk to a portal on the same map and take it, jump to any teleport-capable
    /// NPC for a flat cost, and finish with a local walk once the destination map
    /// is reached. Reconstructs one hop per map transition plus a final
    /// <see cref="RouteHopKind.WalkToCoord"/> hop to <paramref name="destPos"/>.
    /// </summary>
    private static WorldRoute? SearchCrossMap(WorldNavGraphData graph, int startMapIndex, CorePoint startPos, int destMapIndex, CorePoint destPos, bool allowNpcTeleport)
    {
        var portalsBySource = new Dictionary<int, List<WorldNavPortalEdge>>();
        foreach (var portal in graph.Portals)
        {
            if (portal.NeedHole || portal.ConquestIndex != 0)
                continue;
            if (!portalsBySource.TryGetValue(portal.SourceMapIndex, out var list))
            {
                list = new List<WorldNavPortalEdge>();
                portalsBySource.Add(portal.SourceMapIndex, list);
            }
            list.Add(portal);
        }

        var teleporters = new List<WorldNavNpcNode>();
        if (allowNpcTeleport)
        {
            foreach (var npc in graph.Npcs)
            {
                if (npc.CanTeleportTo)
                    teleporters.Add(npc);
            }
        }

        var titles = new Dictionary<int, string>();
        foreach (var map in graph.Maps)
            titles.TryAdd(map.MapIndex, map.Title ?? string.Empty);

        string Title(int mapIndex) => titles.TryGetValue(mapIndex, out var title) ? title : string.Empty;

        var start = (startMapIndex, startPos.X, startPos.Y);

        var bestCost = new Dictionary<(int MapIndex, int X, int Y), int> { [start] = 0 };
        var cameFrom = new Dictionary<(int MapIndex, int X, int Y), ((int MapIndex, int X, int Y) From, WorldRouteHop Hop)>();
        var queue = new PriorityQueue<((int MapIndex, int X, int Y) Node, int Cost), int>();
        queue.Enqueue((start, 0), 0);

        int bestFinishCost = int.MaxValue;
        (int MapIndex, int X, int Y) bestFinishNode = default;

        while (queue.Count > 0)
        {
            var (node, cost) = queue.Dequeue();
            if (!bestCost.TryGetValue(node, out var recorded) || recorded < cost)
                continue; // stale queue entry
            if (cost >= bestFinishCost)
                break; // nothing left can beat the best finish

            var position = new CorePoint(node.X, node.Y);

            if (node.MapIndex == destMapIndex)
            {
                int finishCost = cost + OctileDistance(position, destPos);
                if (finishCost < bestFinishCost)
                {
                    bestFinishCost = finishCost;
                    bestFinishNode = node;
                }
            }

            if (portalsBySource.TryGetValue(node.MapIndex, out var portalList))
            {
                foreach (var portal in portalList)
                {
                    var source = new CorePoint(portal.SourceX, portal.SourceY);
                    int nextCost = cost + OctileDistance(position, source) + (portal.NeedMove ? NeedMovePortalCost : PortalBaseCost);
                    Relax(
                        node, (portal.DestMapIndex, portal.DestX, portal.DestY), nextCost,
                        new WorldRouteHop(portal.SourceMapIndex, Title(portal.SourceMapIndex), source, RouteHopKind.TakePortal, portal.DestMapIndex, null));
                }
            }

            foreach (var npc in teleporters)
            {
                Relax(
                    node, (npc.MapIndex, npc.X, npc.Y), cost + NpcTeleportCost,
                    new WorldRouteHop(npc.MapIndex, Title(npc.MapIndex), new CorePoint(npc.X, npc.Y), RouteHopKind.NpcTeleport, null, npc.NpcIndex));
            }
        }

        if (bestFinishCost == int.MaxValue)
            return null;

        var hops = new List<WorldRouteHop>();
        var cursor = bestFinishNode;
        while (cursor != start)
        {
            if (!cameFrom.TryGetValue(cursor, out var link))
                return null; // defensive: broken chain
            hops.Add(link.Hop);
            cursor = link.From;
        }
        hops.Reverse();
        hops.Add(new WorldRouteHop(destMapIndex, Title(destMapIndex), destPos, RouteHopKind.WalkToCoord, null, null));

        return new WorldRoute(hops, bestFinishCost);

        void Relax((int MapIndex, int X, int Y) from, (int MapIndex, int X, int Y) next, int nextCost, WorldRouteHop hop)
        {
            if (bestCost.TryGetValue(next, out var existing) && existing <= nextCost)
                return;
            bestCost[next] = nextCost;
            cameFrom[next] = (from, hop);
            queue.Enqueue((next, nextCost), nextCost);
        }
    }

    private static string GetMapTitle(WorldNavGraphData graph, int mapIndex)
    {
        foreach (var map in graph.Maps)
        {
            if (map.MapIndex == mapIndex)
                return map.Title ?? string.Empty;
        }
        return string.Empty;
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
