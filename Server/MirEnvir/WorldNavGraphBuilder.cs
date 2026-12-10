using Server.MirDatabase;
using Server.MirLocalization;
using Server.MirObjects;
using Shared.Data;

namespace Server.MirEnvir
{
    /// <summary>
    /// Builds the world navigation graph (maps, portals, NPCs and representative
    /// monster spawn points) from live Envir data, localized for one language so
    /// clients can route to quest targets in their own language.
    /// </summary>
    public static class WorldNavGraphBuilder
    {
        public static WorldNavGraphData Build(Envir envir, string language = "English")
        {
            WorldNavGraphData graph = new WorldNavGraphData();
            if (envir == null) return graph;

            BilingualCatalog catalog = BilingualCatalog.Instance;

            var monsterNames = new Dictionary<int, string>();
            foreach (MonsterInfo monster in envir.MonsterInfoList)
                if (monster != null)
                    monsterNames[monster.Index] = monster.Name ?? string.Empty;

            foreach (MapInfo mapInfo in envir.MapInfoList)
            {
                if (mapInfo == null) continue;

                graph.Maps.Add(new WorldNavMapNode
                {
                    MapIndex = mapInfo.Index,
                    FileName = mapInfo.FileName ?? string.Empty,
                    Title = catalog.GetMapTitle(language, mapInfo.Index, mapInfo.Title),
                    BigMap = mapInfo.BigMap,
                    MiniMap = mapInfo.MiniMap
                });

                foreach (MovementInfo movement in mapInfo.Movements)
                {
                    if (movement == null) continue;

                    graph.Portals.Add(new WorldNavPortalEdge
                    {
                        SourceMapIndex = mapInfo.Index,
                        SourceX = movement.Source.X,
                        SourceY = movement.Source.Y,
                        DestMapIndex = movement.MapIndex,
                        DestX = movement.Destination.X,
                        DestY = movement.Destination.Y,
                        NeedHole = movement.NeedHole,
                        NeedMove = movement.NeedMove,
                        ConquestIndex = movement.ConquestIndex
                    });
                }
            }

            var npcObjectIdByIndex = new Dictionary<int, uint>();
            foreach (NPCObject liveNpc in envir.NPCs)
            {
                if (liveNpc?.Info != null)
                    npcObjectIdByIndex[liveNpc.Info.Index] = liveNpc.ObjectID;
            }

            foreach (NPCInfo npcInfo in envir.NPCInfoList)
            {
                if (npcInfo == null) continue;

                npcObjectIdByIndex.TryGetValue(npcInfo.Index, out uint objId);
                graph.Npcs.Add(new WorldNavNpcNode
                {
                    NpcIndex = npcInfo.Index,
                    ObjectID = objId,
                    Name = catalog.GetNpcName(language, npcInfo.Index, npcInfo.Name),
                    MapIndex = npcInfo.MapIndex,
                    X = npcInfo.Location.X,
                    Y = npcInfo.Location.Y,
                    CanTeleportTo = npcInfo.CanTeleportTo
                });
            }

            // one representative spawn point per (MapIndex, MonsterIndex)
            var seenSpawns = new HashSet<(int MapIndex, int MonsterIndex)>();
            foreach (Map map in envir.MapList)
            {
                if (map?.Info == null) continue;

                foreach (MapRespawn respawn in map.Respawns)
                {
                    RespawnInfo info = respawn?.Info;
                    if (info == null || info.MonsterIndex <= 0) continue;
                    if (!seenSpawns.Add((map.Info.Index, info.MonsterIndex))) continue;

                    string fallback = monsterNames.TryGetValue(info.MonsterIndex, out string name) ? name : string.Empty;

                    graph.Spawns.Add(new WorldNavMonsterSpawn
                    {
                        MonsterIndex = info.MonsterIndex,
                        MonsterName = catalog.GetMonsterName(language, info.MonsterIndex, fallback),
                        MapIndex = map.Info.Index,
                        X = info.Location.X,
                        Y = info.Location.Y
                    });
                }
            }

            return graph;
        }
    }
}
