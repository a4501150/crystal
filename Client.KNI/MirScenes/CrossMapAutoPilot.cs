using Client.Core;
using Client.Core.Services;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirUi;
using Shared.Data;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using C = ClientPackets;
using S = ServerPackets;
using Font = System.Drawing.Font;

namespace Client.MirScenes
{
    public enum AutoPilotGoalKind
    {
        None,
        Coord,
        Npc,
        MonsterHunt,
    }

    /// <summary>
    /// Cross-map Dijkstra auto-navigator and one-click quest auto-pilot integrated
    /// cleanly with <see cref="GameScene"/>'s native <see cref="MapControl"/> A*
    /// pathfinder and <see cref="WorldNavGraphData"/> received from the server.
    /// </summary>
    public sealed class CrossMapAutoPilot
    {
        private readonly WorldNavigator _navigator = new WorldNavigator();

        private WorldRoute _route;
        private int _hopIndex;
        private AutoPilotGoalKind _goalKind = AutoPilotGoalKind.None;
        private string _goalLabel = string.Empty;
        private uint _goalNpcObjectId;
        private int _goalNpcIndex;
        private string _goalMonsterName = string.Empty;
        private int _goalMonsterIndex;

        // Live monster-position query (C.QueryMonsterPositions / S.MonsterPositions).
        private (int MonsterIndex, string Name, bool AllowTeleport)? _pendingMobQuery;
        private bool _awaitingMobPositions;
        private long _nextMobQueryTime;
        private long _nextRepathTime;
        private long _lastNpcCallTime;
        private long _lastTeleportTime;
        private Point _lastLocalGoal = Point.Empty;
        private uint _trackedMonsterId;

        // Advanced quest mode: chain through each remaining task target in sequence.
        public static bool AdvancedMode;
        private bool _chainActive;
        private ClientQuestProgress _chainQuest;
        private string _chainTaskLine;
        private bool _chainWaitingNpc;
        private bool _chainRouting;
        private long _nextChainCheckTime;
        private long _nextChainRetryTime;
        private long _nextChainLockTime;
        private long _nextChainFleeTime;
        private bool _chainLowHP;
        private bool _reviveWait;
        private long _nextTraceTime;

        // Quest loot support: harvest adjacent corpses (尸体采集) and pick up
        // ground drops matching the quest's incomplete collect tasks.
        private ClientQuestProgress _lootQuest;
        private bool _lootCollectMode;
        private long _nextHarvestTime;
        private long _nextLootPathTime;
        private long _nextLootTraceTime;
        private long _nextFightTraceTime;
        private long _collectDoneTime;

        // Post-arrival fighting state. ResetRoute clears _goalKind/_goalMonsterName,
        // so the kill-harvest-loot loop keeps its own copy of the hunted species.
        private bool _fightEngaged;
        private string _fightMonsterName = string.Empty;
        private readonly Dictionary<uint, int> _harvestAttempts = new Dictionary<uint, int>();
        private readonly Dictionary<uint, int> _lootFailures = new Dictionary<uint, int>();
        private static readonly Regex CollectTaskRegex = new Regex(@"^(?:收集|Collect)\s+(?<name>.+?):\s*\d+\s*/\s*\d+", RegexOptions.Compiled);

        public bool IsActive => _route != null && _hopIndex < _route.Hops.Count;
        public bool ChainActive => _chainActive;
        public int LootQuestId => _lootQuest?.Id ?? 0;
        public bool FightEngaged => _fightEngaged;
        public string FightMonsterName => _fightMonsterName;
        public bool LootCollectMode => _lootCollectMode;
        public AutoPilotGoalKind GoalKind => _goalKind;
        public string GoalLabel => _goalLabel;
        public int CurrentHopIndex => _hopIndex;
        public int TotalHops => _route?.Hops.Count ?? 0;

        public string CurrentStatusText
        {
            get
            {
                if (!IsActive) return string.Empty;
                var hop = _route.Hops[_hopIndex];
                bool zh = IsChinese();
                string prefix = zh ? "自动寻路" : "Auto-Path";
                string mapTitle = string.IsNullOrEmpty(hop.MapTitle) ? $"Map#{hop.MapIndex}" : hop.MapTitle;
                string stepTag = TotalHops > 1 ? $" [{_hopIndex + 1}/{TotalHops}]" : string.Empty;
                string label = string.IsNullOrEmpty(_goalLabel) ||
                               string.Equals(_goalLabel, mapTitle, StringComparison.OrdinalIgnoreCase)
                    ? $"{mapTitle} ({hop.Destination.X},{hop.Destination.Y})"
                    : $"{_goalLabel} · {mapTitle} ({hop.Destination.X},{hop.Destination.Y})";
                return $"{prefix}: {label}{stepTag}";
            }
        }

        private static bool IsChinese() =>
            string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);

        public bool StartRouteToCoord(int destMapIndex, Point destLoc, string label = null, bool allowNpcTeleport = false)
        {
            var scene = GameScene.Scene;
            if (scene?.MapControl == null || MapObject.User == null)
                return false;

            var graph = scene.WorldNavGraph;
            bool canTeleport = allowNpcTeleport && GameScene.Gold >= GameScene.TeleportToNPCCost;

            WorldRoute route;
            if (scene.MapControl.Index == destMapIndex)
            {
                route = new WorldRoute(
                    new[] { new WorldRouteHop(destMapIndex, scene.MapControl.Title ?? string.Empty, new CorePoint(destLoc.X, destLoc.Y), RouteHopKind.WalkToCoord) },
                    Functions.MaxDistance(MapObject.User.CurrentLocation, destLoc));
            }
            else if (graph != null)
            {
                route = _navigator.FindRoute(
                    graph,
                    scene.MapControl.Index,
                    new CorePoint(MapObject.User.CurrentLocation.X, MapObject.User.CurrentLocation.Y),
                    destMapIndex,
                    new CorePoint(destLoc.X, destLoc.Y),
                    allowNpcTeleport: canTeleport);
            }
            else
            {
                route = null;
            }

            if (route == null || route.Hops.Count == 0)
            {
                scene.ChatDialog?.ReceiveChat(
                    IsChinese() ? "无法规划跨图路线（未找到连通传送门）。" : "Unable to find a cross-map route to destination.",
                    ChatType.System);
                return false;
            }

            BeginRoute(route, AutoPilotGoalKind.Coord, label ?? string.Empty);
            return true;
        }

        public bool StartRouteToNpc(int npcIndex, string label = null, uint npcObjectId = 0, bool allowNpcTeleport = false)
        {
            var scene = GameScene.Scene;
            if (scene?.MapControl == null || MapObject.User == null)
                return false;

            var graph = scene.WorldNavGraph;
            if (graph == null)
                return false;

            bool canTeleport = allowNpcTeleport && GameScene.Gold >= GameScene.TeleportToNPCCost;
            WorldRoute route = _navigator.FindRouteToNpc(
                graph,
                scene.MapControl.Index,
                new CorePoint(MapObject.User.CurrentLocation.X, MapObject.User.CurrentLocation.Y),
                npcIndex,
                allowNpcTeleport: canTeleport);

            if (route == null || route.Hops.Count == 0)
                return false;

            string resolvedLabel = label;
            if (string.IsNullOrEmpty(resolvedLabel))
            {
                foreach (var n in graph.Npcs)
                {
                    if (n.NpcIndex == npcIndex) { resolvedLabel = n.Name; break; }
                }
            }

            _goalNpcIndex = npcIndex;
            _goalNpcObjectId = npcObjectId;
            BeginRoute(route, AutoPilotGoalKind.Npc, resolvedLabel ?? string.Empty);
            return true;
        }

        public bool StartRouteToMonster(int monsterIndex, string monsterName = null, bool allowNpcTeleport = false)
        {
            var scene = GameScene.Scene;
            if (scene?.MapControl == null || MapObject.User == null || scene.WorldNavGraph == null)
                return false;

            Console.WriteLine($"[Chain] StartRouteToMonster idx={monsterIndex} name={monsterName}");

            // Ask the server for LIVE positions of this species and route to the
            // nearest real mob; falls back to the static spawn if the reply never
            // arrives or has no live mobs (see OnMonsterPositions / Tick timeout).
            _pendingMobQuery = (monsterIndex, monsterName ?? string.Empty, allowNpcTeleport);
            _awaitingMobPositions = true;
            _nextMobQueryTime = CMain.Time + 3000;
            Network.Enqueue(new C.QueryMonsterPositions
            {
                MonsterIndex = monsterIndex,
                MapIndex = scene.MapControl.Index,
                X = MapObject.User.CurrentLocation.X,
                Y = MapObject.User.CurrentLocation.Y,
            });
            GameScene.Scene?.AutoPathBanner?.Refresh();
            return true;
        }

        private void RouteToMonsterSpawn(int monsterIndex, string monsterName, bool allowNpcTeleport)
        {
            var scene = GameScene.Scene;
            if (scene?.MapControl == null || MapObject.User == null || scene.WorldNavGraph == null)
                return;

            bool canTeleport = allowNpcTeleport && GameScene.Gold >= GameScene.TeleportToNPCCost;
            WorldRoute route = _navigator.FindRouteToMonster(
                scene.WorldNavGraph,
                scene.MapControl.Index,
                new CorePoint(MapObject.User.CurrentLocation.X, MapObject.User.CurrentLocation.Y),
                monsterIndex,
                allowNpcTeleport: canTeleport);

            if (route == null || route.Hops.Count == 0)
                return;

            string resolvedName = monsterName;
            if (string.IsNullOrEmpty(resolvedName))
            {
                foreach (var s in scene.WorldNavGraph.Spawns)
                {
                    if (s.MonsterIndex == monsterIndex) { resolvedName = s.MonsterName; break; }
                }
            }

            _goalMonsterIndex = monsterIndex;
            _goalMonsterName = resolvedName ?? string.Empty;
            BeginRoute(route, AutoPilotGoalKind.MonsterHunt, _goalMonsterName);
        }

        /// <summary>
        /// Server reply with live positions of the queried species. Routes to the
        /// nearest live mob on the current map outright; across maps picks the map
        /// with the cheapest Dijkstra route; falls back to the static spawn route
        /// when no live mob is reachable.
        /// </summary>
        public void OnMonsterPositions(S.MonsterPositions p)
        {
            if (p?.Entries == null) return;

            // The reply routes on behalf of whoever started the query — when a quest
            // chain owns it, keep the chain alive across BeginRoute.
            bool chainOwned = _chainActive;
            if (chainOwned) _chainRouting = true;
            try
            {
                OnMonsterPositionsCore(p);
            }
            finally
            {
                if (chainOwned) _chainRouting = false;
            }
        }

        private void OnMonsterPositionsCore(S.MonsterPositions p)
        {

            // Refresh case: a route is already running toward this species; a live
            // mob on the current map meaningfully closer than the hop goal wins.
            if (!_awaitingMobPositions)
            {
                var scene = GameScene.Scene;
                var user = MapObject.User;
                if (scene?.MapControl == null || user == null || !IsActive ||
                    _goalKind != AutoPilotGoalKind.MonsterHunt || p.Entries.Count == 0)
                    return;

                int hopIndex = _hopIndex;
                if (hopIndex >= _route.Hops.Count) return;
                var hop = _route.Hops[hopIndex];
                if (hop.MapIndex != scene.MapControl.Index) return;

                Point hopDest = new Point(hop.Destination.X, hop.Destination.Y);
                int curDist = Functions.MaxDistance(user.CurrentLocation, hopDest);
                int bestDist = curDist;
                Point bestLoc = hopDest;
                foreach (var e in p.Entries)
                {
                    if (e.MapIndex != scene.MapControl.Index) continue;
                    int d = Functions.MaxDistance(user.CurrentLocation, new Point(e.X, e.Y));
                    if (d < bestDist) { bestDist = d; bestLoc = new Point(e.X, e.Y); }
                }

                if (bestDist < curDist - 4)
                {
                    if (StartRouteToCoord(scene.MapControl.Index, bestLoc, _goalLabel))
                    {
                        _goalKind = AutoPilotGoalKind.MonsterHunt;
                        _nextRepathTime = 0;
                    }
                }
                return;
            }

            // Start case: a StartRouteToMonster request is waiting for positions.
            if (_pendingMobQuery == null) return;
            var (monsterIndex, monsterName, allowTeleport) = _pendingMobQuery.Value;
            _pendingMobQuery = null;
            _awaitingMobPositions = false;

            var sc = GameScene.Scene;
            if (sc?.MapControl == null || MapObject.User == null) return;

            int curMap = sc.MapControl.Index;
            Point userLoc = new Point(MapObject.User.CurrentLocation.X, MapObject.User.CurrentLocation.Y);

            int bestSameMap = int.MaxValue;
            Point bestSameMapLoc = Point.Empty;
            var otherMaps = new List<int>();
            foreach (var e in p.Entries)
            {
                if (e.MapIndex == curMap)
                {
                    int d = Functions.MaxDistance(userLoc, new Point(e.X, e.Y));
                    if (d < bestSameMap) { bestSameMap = d; bestSameMapLoc = new Point(e.X, e.Y); }
                }
                else if (!otherMaps.Contains(e.MapIndex) && otherMaps.Count < 8)
                    otherMaps.Add(e.MapIndex);
            }

            if (bestSameMap != int.MaxValue)
            {
                if (StartRouteToCoord(curMap, bestSameMapLoc, monsterName))
                {
                    _goalKind = AutoPilotGoalKind.MonsterHunt;
                    _goalMonsterIndex = monsterIndex;
                    _goalMonsterName = monsterName ?? string.Empty;
                    return;
                }
            }

            WorldRoute bestCross = null;
            var coreUserLoc = new CorePoint(userLoc.X, userLoc.Y);
            foreach (int mapIdx in otherMaps)
            {
                var rep = p.Entries.First(x => x.MapIndex == mapIdx);
                var route = _navigator.FindRoute(sc.WorldNavGraph, curMap, coreUserLoc,
                    mapIdx, new CorePoint(rep.X, rep.Y), allowNpcTeleport: false);
                if (route != null && (bestCross == null || route.EstimatedCost < bestCross.EstimatedCost))
                    bestCross = route;
            }

            if (bestCross != null)
            {
                _goalMonsterIndex = monsterIndex;
                _goalMonsterName = monsterName ?? string.Empty;
                BeginRoute(bestCross, AutoPilotGoalKind.MonsterHunt, _goalMonsterName);
                return;
            }

            RouteToMonsterSpawn(monsterIndex, monsterName, allowTeleport);
        }

        public bool StartQuestAutoPilot(ClientQuestProgress quest)
        {
            if (AdvancedMode && quest != null)
                return StartQuestChain(quest, null);

            var scene = GameScene.Scene;
            if (quest?.QuestInfo == null || scene?.MapControl == null || MapObject.User == null)
                return false;

            var info = quest.QuestInfo;
            _lootQuest = quest;
            _lootCollectMode = GetNeededQuestItemNames().Count > 0;
            _collectDoneTime = 0;
            _harvestAttempts.Clear();
            _lootFailures.Clear();
            var graph = scene.WorldNavGraph;

            // 1. If quest is ready to turn in, route straight to FinishNPC and open dialog.
            if (quest.Completed)
                return RouteToQuestNpc(info.FinishNPCIndex, info.Name);

            // 2. If there is an incomplete kill/item task, match target monster in WorldNavGraph.Spawns.
            if (graph != null && quest.TaskList != null)
            {
                foreach (string taskLine in quest.TaskList)
                {
                    if (string.IsNullOrWhiteSpace(taskLine)) continue;
                    if (taskLine.Contains("(Completed)", StringComparison.OrdinalIgnoreCase) ||
                        taskLine.Contains("已完成", StringComparison.OrdinalIgnoreCase))
                        continue;

                    WorldNavMonsterSpawn matched = FindSpawnMentionedInTask(graph, taskLine);
                    if (matched != null)
                    {
                        if (StartRouteToMonster(matched.MonsterIndex, matched.MonsterName))
                            return true;
                    }
                }
            }

            // 3. Fallback: route to FinishNPC (talk/delivery/flag quest) or quest giver NPC.
            if (RouteToQuestNpc(info.FinishNPCIndex, info.Name))
                return true;

            return RouteToQuestNpc(info.NPCIndex, info.Name);
        }

        /// <summary>
        /// Autopilot for one specific tracked task line (e.g. "消灭 稻草人: 9/10"):
        /// routes to the monster named in THAT line, falling back to the quest's
        /// finish/giver NPC when the task has no monster target.
        /// </summary>
        public bool StartQuestTaskAutoPilot(ClientQuestProgress quest, string taskLine)
        {
            if (AdvancedMode && quest != null)
                return StartQuestChain(quest, taskLine);

            var scene = GameScene.Scene;
            if (quest?.QuestInfo == null || scene?.MapControl == null || MapObject.User == null)
                return false;

            _lootQuest = quest;
            _lootCollectMode = GetNeededQuestItemNames().Count > 0;
            _collectDoneTime = 0;
            _harvestAttempts.Clear();
            _lootFailures.Clear();
            var graph = scene.WorldNavGraph;
            if (graph != null && !string.IsNullOrWhiteSpace(taskLine) &&
                !taskLine.Contains("(Completed)", StringComparison.OrdinalIgnoreCase) &&
                !taskLine.Contains("已完成", StringComparison.OrdinalIgnoreCase))
            {
                WorldNavMonsterSpawn matched = FindSpawnMentionedInTask(graph, taskLine);
                if (matched != null && StartRouteToMonster(matched.MonsterIndex, matched.MonsterName))
                    return true;
            }

            // Fallback: turn-in / quest giver NPC (collect/talk tasks end there).
            var info = quest.QuestInfo;
            if (RouteToQuestNpc(info.FinishNPCIndex, info.Name))
                return true;

            return RouteToQuestNpc(info.NPCIndex, info.Name);
        }

        /// <summary>
        /// Advanced quest mode: routes to each remaining task target in sequence —
        /// walks to the nearest live monster of the task (re-aiming while it moves,
        /// switching when it dies), keeps monitoring live quest progress, advances
        /// to the next task the moment it completes, and finishes at the turn-in NPC.
        /// </summary>
        public bool StartQuestChain(ClientQuestProgress quest, string startTaskLine)
        {
            var scene = GameScene.Scene;
            if (quest?.QuestInfo == null || scene?.MapControl == null || MapObject.User == null || scene.WorldNavGraph == null)
                return false;

            _chainQuest = quest;
            _chainActive = true;
            _chainTaskLine = null;
            _chainWaitingNpc = false;
            _nextChainCheckTime = CMain.Time + 800;
            _lootQuest = quest;
            _lootCollectMode = GetNeededQuestItemNames().Count > 0;
            _collectDoneTime = 0;
            _harvestAttempts.Clear();
            _lootFailures.Clear();

            // When started from a clicked task line, begin with that exact task.
            if (!string.IsNullOrWhiteSpace(startTaskLine) && !IsTaskLineComplete(startTaskLine))
            {
                WorldNavMonsterSpawn matched = FindSpawnMentionedInTask(scene.WorldNavGraph, startTaskLine);
                if (matched != null)
                {
                    bool started;
                    _chainRouting = true;
                    try { started = StartRouteToMonster(matched.MonsterIndex, matched.MonsterName); }
                    finally { _chainRouting = false; }

                    if (started)
                    {
                        _chainTaskLine = startTaskLine;
                        AnnounceChainStep(startTaskLine);
                        return true;
                    }
                }
            }

            if (AdvanceChain())
                return true;

            FinishChain();
            return false;
        }

        private bool AdvanceChain()
        {
            var scene = GameScene.Scene;
            var user = MapObject.User;
            if (scene == null || user == null || _chainQuest == null)
            {
                FinishChain();
                return false;
            }

            var current = user.CurrentQuests?.FirstOrDefault(q => q.Id == _chainQuest.Id);
            if (current == null)
            {
                FinishChain();
                return false;
            }

            var graph = scene.WorldNavGraph;
            if (current.TaskList != null && graph != null)
            {
                foreach (string taskLine in current.TaskList)
                {
                    if (string.IsNullOrWhiteSpace(taskLine) || IsTaskLineComplete(taskLine))
                        continue;

                    WorldNavMonsterSpawn matched = FindSpawnMentionedInTask(graph, taskLine);
                    if (matched == null)
                        continue;

                    bool started;
                    _chainRouting = true;
                    try { started = StartRouteToMonster(matched.MonsterIndex, matched.MonsterName); }
                    finally { _chainRouting = false; }

                    if (started)
                    {
                        bool changed = !string.Equals(_chainTaskLine, taskLine, StringComparison.Ordinal);
                        _chainTaskLine = taskLine;
                        _chainWaitingNpc = false;
                        if (changed)
                            AnnounceChainStep(taskLine);
                        return true;
                    }
                }
            }

            // No routable task target left (collect/talk tasks or all done): head to
            // the quest NPC and keep monitoring for completion there.
            _chainTaskLine = null;
            _chainWaitingNpc = true;
            var info = current.QuestInfo;
            bool routed;
            _chainRouting = true;
            try
            {
                routed = RouteToQuestNpc(info.FinishNPCIndex, info.Name) ||
                         RouteToQuestNpc(info.NPCIndex, info.Name);
            }
            finally { _chainRouting = false; }

            if (routed)
            {
                scene.ChatDialog?.ReceiveChat(
                    IsChinese() ? "[进阶] 前往任务NPC。" : "[Advanced] Heading to quest NPC.",
                    ChatType.System);
                return true;
            }

            FinishChain();
            return false;
        }

        private void MonitorChain()
        {
            var user = MapObject.User;
            if (user == null)
            {
                FinishChain();
                return;
            }

            Console.WriteLine($"[Chain] monitor: active={_chainActive} task={(_chainTaskLine ?? "null")} routeActive={IsActive} dead={user.Dead} lowHP={_chainLowHP}");

            // Dead: hold the chain (auto-revive is on the way), retry after waking.
            if (user.Dead)
            {
                _nextChainRetryTime = CMain.Time + 3000;
                return;
            }

            var current = user.CurrentQuests?.FirstOrDefault(q => q.Id == _chainQuest.Id);
            if (current == null)
            {
                FinishChain();
                return;
            }

            // Ready to turn in and nothing routed: make the turn-in trip once.
            if (current.Completed && !IsActive)
            {
                if (!_chainWaitingNpc)
                {
                    _chainTaskLine = null;
                    _chainWaitingNpc = true;
                    var info = current.QuestInfo;
                    bool routed;
                    _chainRouting = true;
                    try
                    {
                        routed = RouteToQuestNpc(info.FinishNPCIndex, info.Name) ||
                                 RouteToQuestNpc(info.NPCIndex, info.Name);
                    }
                    finally { _chainRouting = false; }

                    if (routed)
                    {
                        GameScene.Scene?.ChatDialog?.ReceiveChat(
                            IsChinese() ? "[进阶] 任务完成，前往交付。" : "[Advanced] Quest complete, heading to turn-in.",
                            ChatType.System);
                        return;
                    }
                }
                return;
            }

            // Current routed task just completed → advance to the next objective.
            if (_chainTaskLine != null && IsTaskLineComplete(_chainTaskLine))
            {
                if (IsActive)
                    ResetRoute();
                AdvanceChain();
                return;
            }

            // Route lost (e.g. path planning failed mid-way): re-plan toward the
            // current task from wherever we stand, periodically. Waiting-at-NPC
            // steps are not retried to avoid reopening the NPC dialog in a loop.
            if (!IsActive && _chainTaskLine != null && CMain.Time >= _nextChainRetryTime)
            {
                _nextChainRetryTime = CMain.Time + 5000;
                AdvanceChain();
            }
        }

        private void AnnounceChainStep(string taskLine)
        {
            GameScene.Scene?.ChatDialog?.ReceiveChat(
                IsChinese() ? $"[进阶] 下一目标：{taskLine.Trim()}" : $"[Advanced] Next objective: {taskLine.Trim()}",
                ChatType.System);
        }

        private void FinishChain()
        {
            if (_chainActive)
                Console.WriteLine("[Chain] FinishChain:\n" + Environment.StackTrace);
            _chainActive = false;
            _chainQuest = null;
            _chainTaskLine = null;
            _chainWaitingNpc = false;
            _chainRouting = false;
            _chainLowHP = false;
            // Loot state is intentionally NOT cleared here: BeginRoute calls
            // FinishChain when a non-chain route starts, and that must not wipe
            // the loot quest the caller just set. Cancel() owns loot teardown.
        }

        private static readonly Regex TaskProgressRegex = new Regex(@"(?<cur>\d+)\s*/\s*(?<max>\d+)", RegexOptions.Compiled);

        /// <summary>True when the tracked task line shows a full progress count or a completed marker.</summary>
        private static bool IsTaskLineComplete(string taskLine)
        {
            if (string.IsNullOrWhiteSpace(taskLine)) return false;
            if (taskLine.Contains("(Completed)", StringComparison.OrdinalIgnoreCase) ||
                taskLine.Contains("已完成", StringComparison.OrdinalIgnoreCase))
                return true;

            Match m = TaskProgressRegex.Match(taskLine);
            return m.Success &&
                int.TryParse(m.Groups["cur"].Value, out int cur) &&
                int.TryParse(m.Groups["max"].Value, out int max) &&
                max > 0 && cur >= max;
        }

        public bool StartRouteToNpcAt(int destMapIndex, Point destLoc, uint npcObjectId = 0, string label = null, bool allowNpcTeleport = false)
        {
            _goalNpcObjectId = npcObjectId;
            _goalNpcIndex = 0;
            if (!StartRouteToCoord(destMapIndex, destLoc, label, allowNpcTeleport))
                return false;

            _goalKind = AutoPilotGoalKind.Npc;
            GameScene.Scene?.AutoPathBanner?.Refresh();
            return true;
        }

        public bool StartRouteToNpcByObjectId(uint npcObjectId, string label = null, bool allowNpcTeleport = false)
        {
            return RouteToQuestNpc(npcObjectId, label ?? string.Empty, allowNpcTeleport);
        }

        public bool TryResolveNpcTarget(string mentionText, ClientQuestProgress questContext, out int mapIndex, out Point location, out uint objectId, out string displayName)
        {
            mapIndex = 0;
            location = Point.Empty;
            objectId = 0;
            displayName = string.Empty;

            var scene = GameScene.Scene;
            if (scene?.MapControl == null || string.IsNullOrWhiteSpace(mentionText))
                return false;

            string normMention = NormalizeEntityName(mentionText);
            if (normMention.Length == 0)
                return false;

            // 1. Prefer the quest's own FinishNPC / QuestGiver NPC when the mention matches it
            if (questContext?.QuestInfo != null)
            {
                uint[] preferredIds = questContext.QuestInfo.SameFinishNPC
                    ? new[] { questContext.QuestInfo.NPCIndex }
                    : new[] { questContext.QuestInfo.FinishNPCIndex, questContext.QuestInfo.NPCIndex };

                foreach (uint prefId in preferredIds)
                {
                    if (prefId == 0) continue;
                    if (TryLocateNpcByObjectId(prefId, out int pMap, out Point pLoc, out string pName) &&
                        NameMatches(pName, normMention))
                    {
                        mapIndex = pMap;
                        location = pLoc;
                        objectId = prefId;
                        displayName = pName;
                        return true;
                    }
                }
            }

            // 2. Check live NPCs on current map
            int bestLiveScore = int.MaxValue;
            NPCObject bestLive = null;
            foreach (var ob in MapControl.Objects.Values)
            {
                if (ob is NPCObject npc && NameMatches(npc.Name, normMention, out int score))
                {
                    int dist = MapObject.User != null ? Functions.MaxDistance(MapObject.User.CurrentLocation, npc.CurrentLocation) : 0;
                    int total = score * 10000 + dist;
                    if (total < bestLiveScore)
                    {
                        bestLiveScore = total;
                        bestLive = npc;
                    }
                }
            }
            if (bestLive != null)
            {
                mapIndex = scene.MapControl.Index;
                location = bestLive.CurrentLocation;
                objectId = bestLive.ObjectID;
                displayName = bestLive.Name;
                return true;
            }

            // 3. Check WorldNavGraph NPCs across all maps (preferring current map & closer score)
            if (scene.WorldNavGraph?.Npcs != null)
            {
                int bestNodeScore = int.MaxValue;
                WorldNavNpcNode bestNode = null;
                foreach (var node in scene.WorldNavGraph.Npcs)
                {
                    if (!NameMatches(node.Name, normMention, out int score)) continue;
                    int sameMapPenalty = node.MapIndex == scene.MapControl.Index ? 0 : 1;
                    int dist = node.MapIndex == scene.MapControl.Index && MapObject.User != null
                        ? Functions.MaxDistance(MapObject.User.CurrentLocation, new Point(node.X, node.Y))
                        : 500;
                    int total = score * 100000 + sameMapPenalty * 10000 + dist;
                    if (total < bestNodeScore)
                    {
                        bestNodeScore = total;
                        bestNode = node;
                    }
                }

                if (bestNode != null)
                {
                    mapIndex = bestNode.MapIndex;
                    location = new Point(bestNode.X, bestNode.Y);
                    objectId = bestNode.ObjectID;
                    displayName = bestNode.Name;
                    return true;
                }
            }

            // 4. Fallback: if questContext has a valid FinishNPC / NPC and mention was explicitly tagged as an NPC
            return false;
        }

        public bool TryResolveMonsterTarget(string mentionText, out int monsterIndex, out string monsterName)
        {
            monsterIndex = 0;
            monsterName = string.Empty;
            var graph = GameScene.Scene?.WorldNavGraph;
            if (graph?.Spawns == null || string.IsNullOrWhiteSpace(mentionText))
                return false;

            string norm = NormalizeEntityName(mentionText);
            if (norm.Length == 0) return false;

            int bestScore = int.MaxValue;
            WorldNavMonsterSpawn best = null;
            int curMap = GameScene.Scene?.MapControl?.Index ?? -1;

            foreach (var spawn in graph.Spawns)
            {
                if (!NameMatches(spawn.MonsterName, norm, out int score)) continue;
                int mapPenalty = spawn.MapIndex == curMap ? 0 : 1;
                int total = score * 100 + mapPenalty;
                if (total < bestScore)
                {
                    bestScore = total;
                    best = spawn;
                }
            }

            if (best != null)
            {
                monsterIndex = best.MonsterIndex;
                monsterName = best.MonsterName;
                return true;
            }
            return false;
        }

        public bool TryGetQuestActionSummary(ClientQuestProgress quest, out string targetName)
        {
            targetName = string.Empty;
            if (quest?.QuestInfo == null) return false;

            var info = quest.QuestInfo;
            var graph = GameScene.Scene?.WorldNavGraph;

            if (!quest.Completed && graph != null && quest.TaskList != null)
            {
                foreach (string taskLine in quest.TaskList)
                {
                    if (string.IsNullOrWhiteSpace(taskLine)) continue;
                    if (taskLine.Contains("(Completed)", StringComparison.OrdinalIgnoreCase) ||
                        taskLine.Contains("已完成", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var matched = FindSpawnMentionedInTask(graph, taskLine);
                    if (matched != null)
                    {
                        targetName = matched.MonsterName;
                        return true;
                    }
                }
            }

            uint targetNpcId = quest.Completed ? info.FinishNPCIndex : (info.FinishNPCIndex != 0 ? info.FinishNPCIndex : info.NPCIndex);
            if (TryLocateNpcByObjectId(targetNpcId, out _, out _, out string npcName))
            {
                targetName = FormatNpcDisplayName(npcName);
                return true;
            }

            if (info.NPCIndex != 0 && info.NPCIndex != targetNpcId && TryLocateNpcByObjectId(info.NPCIndex, out _, out _, out string giverName))
            {
                targetName = FormatNpcDisplayName(giverName);
                return true;
            }

            return false;
        }

        internal bool TryLocateNpcByObjectId(uint npcObjectId, out int mapIndex, out Point location, out string name)
        {
            mapIndex = 0;
            location = Point.Empty;
            name = string.Empty;
            var scene = GameScene.Scene;
            if (scene?.MapControl == null || npcObjectId == 0)
                return false;

            if (MapControl.Objects.TryGetValue(npcObjectId, out MapObject liveObj) && liveObj is NPCObject liveNpc)
            {
                mapIndex = scene.MapControl.Index;
                location = liveNpc.CurrentLocation;
                name = liveNpc.Name ?? string.Empty;
                return true;
            }

            if (scene.WorldNavGraph?.Npcs != null)
            {
                foreach (var node in scene.WorldNavGraph.Npcs)
                {
                    if (node.ObjectID == npcObjectId || (node.ObjectID == 0 && (uint)node.NpcIndex == npcObjectId))
                    {
                        mapIndex = node.MapIndex;
                        location = new Point(node.X, node.Y);
                        name = node.Name ?? string.Empty;
                        return true;
                    }
                }
            }

            foreach (var record in GameScene.MapInfoList.Values)
            {
                var mapInfo = record?.MapInfo;
                if (mapInfo?.NPCs == null) continue;
                foreach (var npcInfo in mapInfo.NPCs)
                {
                    if (npcInfo.ObjectID != npcObjectId) continue;
                    mapIndex = record.Index;
                    location = npcInfo.Location;
                    name = npcInfo.Name ?? string.Empty;
                    return true;
                }
            }

            return false;
        }

        private static string FormatNpcDisplayName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return string.Empty;
            return rawName.Replace("_", string.Empty);
        }

        private static string NormalizeEntityName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;
            return name.Replace("_", string.Empty)
                       .Replace(" ", string.Empty)
                       .Replace("(", string.Empty)
                       .Replace(")", string.Empty)
                       .Replace("（", string.Empty)
                       .Replace("）", string.Empty)
                       .Replace("'s", string.Empty)
                       .Trim();
        }

        private static bool NameMatches(string candidateRaw, string normQuery)
        {
            return NameMatches(candidateRaw, normQuery, out _);
        }

        private static bool NameMatches(string candidateRaw, string normQuery, out int score)
        {
            score = int.MaxValue;
            if (string.IsNullOrWhiteSpace(candidateRaw) || string.IsNullOrEmpty(normQuery))
                return false;

            string normCand = NormalizeEntityName(candidateRaw);
            if (normCand.Length == 0) return false;

            // Exact normalized match (e.g., "女工匠裘德" == "女工匠_裘德")
            if (string.Equals(normCand, normQuery, StringComparison.OrdinalIgnoreCase))
            {
                score = 0;
                return true;
            }

            // Check individual parts split by '_' (e.g., "女工匠" or "裘德" or "简" or "彼得")
            if (candidateRaw.Contains('_'))
            {
                foreach (string part in candidateRaw.Split('_'))
                {
                    string normPart = NormalizeEntityName(part);
                    if (normPart.Length >= 1 && string.Equals(normPart, normQuery, StringComparison.OrdinalIgnoreCase))
                    {
                        score = 1;
                        return true;
                    }
                }
            }

            // Substring match (at least 2 chars to avoid spurious single-char hits)
            if (normQuery.Length >= 2 && normCand.IndexOf(normQuery, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                score = 2;
                return true;
            }

            if (normCand.Length >= 2 && normQuery.IndexOf(normCand, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                score = 3;
                return true;
            }

            // Check suffix match against the personal name after '_' (e.g., "屠夫约翰" ends with "约翰" -> "商人_约翰")
            if (candidateRaw.Contains('_'))
            {
                string[] parts = candidateRaw.Split('_');
                string given = NormalizeEntityName(parts[parts.Length - 1]);
                if (given.Length >= 2 && normQuery.EndsWith(given, StringComparison.OrdinalIgnoreCase))
                {
                    score = 4;
                    return true;
                }
            }

            return false;
        }

        private bool RouteToQuestNpc(uint npcObjectId, string questName, bool allowNpcTeleport = false)
        {
            var scene = GameScene.Scene;
            if (scene?.MapControl == null || npcObjectId == 0)
                return false;

            // Check live NPC on current map first.
            if (MapControl.Objects.TryGetValue(npcObjectId, out MapObject liveObj) && liveObj is NPCObject liveNpc)
            {
                string label = string.IsNullOrEmpty(questName) ? liveNpc.Name : $"{questName} ({liveNpc.Name})";
                return StartRouteToNpcAt(scene.MapControl.Index, liveNpc.CurrentLocation, liveNpc.ObjectID, label, allowNpcTeleport);
            }

            // Check WorldNavGraph by live ObjectID (or DB NpcIndex fallback) — covers ALL 463 maps even before opening BigMap!
            // Quest NPC bindings are live server ObjectIDs (recorded at script
            // load), so the ObjectID pass must run FIRST and the NpcIndex
            // fallback must only apply to nodes with no live ObjectID — a bare
            // NpcIndex match once sent us to the wrong NPC whose DB index
            // happened to equal another NPC's live ObjectID.
            if (scene.WorldNavGraph?.Npcs != null)
            {
                foreach (var node in scene.WorldNavGraph.Npcs)
                {
                    if (node.ObjectID != 0 && node.ObjectID == npcObjectId)
                    {
                        string label = string.IsNullOrEmpty(questName) ? node.Name : $"{questName} ({node.Name})";
                        return StartRouteToNpcAt(node.MapIndex, new Point(node.X, node.Y), node.ObjectID, label, allowNpcTeleport);
                    }
                }
                foreach (var node in scene.WorldNavGraph.Npcs)
                {
                    if (node.ObjectID == 0 && (uint)node.NpcIndex == npcObjectId)
                    {
                        string label = string.IsNullOrEmpty(questName) ? node.Name : $"{questName} ({node.Name})";
                        return StartRouteToNpcAt(node.MapIndex, new Point(node.X, node.Y), npcObjectId, label, allowNpcTeleport);
                    }
                }
            }

            // Check WorldMap ClientNPCInfo (has exact MapIndex + Location + ObjectID).
            foreach (var record in GameScene.MapInfoList.Values)
            {
                var mapInfo = record?.MapInfo;
                if (mapInfo?.NPCs == null) continue;
                foreach (var npcInfo in mapInfo.NPCs)
                {
                    if (npcInfo.ObjectID != npcObjectId) continue;
                    string label = string.IsNullOrEmpty(questName) ? npcInfo.Name : $"{questName} ({npcInfo.Name})";
                    return StartRouteToNpcAt(record.Index, npcInfo.Location, npcInfo.ObjectID, label, allowNpcTeleport);
                }
            }

            return false;
        }

        private static WorldNavMonsterSpawn FindSpawnMentionedInTask(WorldNavGraphData graph, string taskLine)
        {
            WorldNavMonsterSpawn best = null;
            int bestLen = 0;
            foreach (var spawn in graph.Spawns)
            {
                if (string.IsNullOrWhiteSpace(spawn.MonsterName) || spawn.MonsterName.Length < 1)
                    continue;
                if (taskLine.IndexOf(spawn.MonsterName, StringComparison.OrdinalIgnoreCase) >= 0 &&
                    spawn.MonsterName.Length > bestLen)
                {
                    best = spawn;
                    bestLen = spawn.MonsterName.Length;
                }
            }
            return best;
        }

        private void BeginRoute(WorldRoute route, AutoPilotGoalKind kind, string label)
        {
            if (!_chainRouting)
                FinishChain();
            GameScene.Scene?.TargetSelectorDialog?.StopAutoAttack();

            _route = route;
            _hopIndex = 0;
            _goalKind = kind;
            _goalLabel = label ?? string.Empty;
            _nextRepathTime = 0;
            _lastLocalGoal = Point.Empty;
            _trackedMonsterId = 0;
            _fightEngaged = false;
            GameScene.Scene?.AutoPathBanner?.Refresh();
        }

        private void ResetRoute()
        {
            _route = null;
            _hopIndex = 0;
            _goalKind = AutoPilotGoalKind.None;
            _goalLabel = string.Empty;
            _goalNpcObjectId = 0;
            _goalNpcIndex = 0;
            _goalMonsterName = string.Empty;
            _goalMonsterIndex = 0;
            _lastLocalGoal = Point.Empty;
            _trackedMonsterId = 0;
            _pendingMobQuery = null;
            _awaitingMobPositions = false;

            if (GameScene.Scene?.MapControl != null && GameScene.Scene.MapControl.AutoPath)
            {
                GameScene.Scene.MapControl.AutoPath = false;
                GameScene.Scene.MapControl.CurrentPath = null;
            }
        }

        public void Cancel(string reason = null)
        {
            bool wasActive = IsActive;
            if (wasActive || _chainActive)
                Console.WriteLine($"[AP] Cancel(reason={reason ?? "null"}, chain={_chainActive}):\n" + Environment.StackTrace);
            ResetRoute();
            FinishChain();

            // Full teardown including the loot/fight loop (FinishChain keeps
            // loot state so BeginRoute can't wipe it mid-setup).
            _lootQuest = null;
            _lootCollectMode = false;
            _fightEngaged = false;
            _collectDoneTime = 0;
            _harvestAttempts.Clear();
            _lootFailures.Clear();

            if (wasActive && !string.IsNullOrEmpty(reason))
                GameScene.Scene?.ChatDialog?.ReceiveChat(reason, ChatType.System);

            GameScene.Scene?.AutoPathBanner?.Refresh();
        }

        public void OnMapChanged(int newMapIndex)
        {
            if (!IsActive) return;

            // Advance past any map-transition hops that led into newMapIndex.
            while (_hopIndex < _route.Hops.Count)
            {
                var hop = _route.Hops[_hopIndex];
                if (hop.MapIndex == newMapIndex && (hop.Kind == RouteHopKind.WalkToCoord || hop.Kind == RouteHopKind.TakePortal))
                    break;
                _hopIndex++;
            }

            _nextRepathTime = CMain.Time + 250;
            _lastLocalGoal = Point.Empty;

            if (_hopIndex >= _route.Hops.Count)
                FinishGoal();
            else
                GameScene.Scene?.AutoPathBanner?.Refresh();
        }

        public void Tick()
        {
            // Live-position reply overdue → fall back to the static spawn route.
            if (_awaitingMobPositions && CMain.Time >= _nextMobQueryTime)
            {
                _awaitingMobPositions = false;
                if (_pendingMobQuery != null)
                {
                    var q = _pendingMobQuery.Value;
                    _pendingMobQuery = null;
                    bool chainOwned = _chainActive;
                    if (chainOwned) _chainRouting = true;
                    try { RouteToMonsterSpawn(q.MonsterIndex, q.Name, q.AllowTeleport); }
                    finally { if (chainOwned) _chainRouting = false; }
                    if (!IsActive) return;
                }
            }

            // Advanced quest mode keeps watching live quest progress even between
            // hops (e.g. while standing at a spawn fighting), advancing the moment
            // the routed task completes.
            if (_chainActive && CMain.Time >= _nextChainCheckTime)
            {
                _nextChainCheckTime = CMain.Time + 800;
                MonitorChain();
            }

            // Quest loot: harvest corpses / pick up needed drops. While a route
            // is still walking only items directly in the way are taken; after
            // arrival (fighting phase) it takes priority over re-engaging.
            if (TickLoot(IsActive))
                return;

            if (!IsActive)
            {
                if (CMain.Time >= _nextFightTraceTime)
                {
                    _nextFightTraceTime = CMain.Time + 2000;
                    var dbgUser = MapObject.User;
                    var dbgCur = MapObject.TargetObject;
                    MonsterObject dbgNear = null;
                    int dbgNearDist = int.MaxValue;
                    if (dbgUser != null)
                        foreach (var ob in MapControl.Objects.Values)
                        {
                            if (ob is MonsterObject m && !m.Dead && !m.Name.EndsWith(")") &&
                                Functions.MaxDistance(dbgUser.CurrentLocation, m.CurrentLocation) < dbgNearDist)
                            {
                                dbgNear = m;
                                dbgNearDist = Functions.MaxDistance(dbgUser.CurrentLocation, m.CurrentLocation);
                            }
                        }
                    Console.WriteLine($"[FIGHT] t={CMain.Time} fightLoop=({(_chainActive ? "chain" : "-")},{_lootQuest != null},{_lootCollectMode}) engaged={_fightEngaged} name='{_fightMonsterName}' " +
                        $"cur={(dbgCur == null ? "null" : $"{dbgCur.ObjectID}{(dbgCur.Dead ? " dead" : " alive")}@{dbgCur.CurrentLocation}")} " +
                        $"near={(dbgNear == null ? "null" : $"{dbgNear.ObjectID}@{dbgNear.CurrentLocation} d={dbgNearDist}")} loc={dbgUser?.CurrentLocation}");
                }
                // Fight phase: the route finished at the hunt's spawn and the pilot
                // is fighting. When the current target dies, immediately re-lock
                // the nearest matching mob instead of re-walking the route.
                // Non-chain collect-task autopilots get the same loop so a "收集
                // 鹿肉块 0/5" task keeps killing until the items are gathered.
                bool fightLoop = _fightEngaged && (_chainActive || (_lootQuest != null && _lootCollectMode));
                if (fightLoop && CMain.Time >= _nextChainLockTime)
                {
                    _nextChainLockTime = CMain.Time + 500;
                    var u = MapObject.User;
                    var cur = MapObject.TargetObject;
                    if (u != null && !u.Dead)
                    {
                        // Low-HP hysteresis: stop re-engaging below 30%, resume at 60%.
                        int hpPct = u.HP * 100 / Math.Max(1, u.Stats[Stat.HP]);
                        if (!_chainLowHP && hpPct < 30) _chainLowHP = true;
                        else if (_chainLowHP && hpPct >= 60) _chainLowHP = false;

                        if (_chainLowHP)
                        {
                            if (MapObject.TargetObjectID != 0)
                            {
                                MapObject.TargetObjectID = 0;
                                MapObject.MagicObjectID = 0;
                                GameScene.Scene?.TargetSelectorDialog?.ClearLock();
                            }

                            // Back away from the nearest matching mob while recovering.
                            var near = FindNearestMonster(_goalMonsterName);
                            if (near != null &&
                                Functions.MaxDistance(u.CurrentLocation, near.CurrentLocation) <= 4 &&
                                CMain.Time >= _nextChainFleeTime)
                            {
                                _nextChainFleeTime = CMain.Time + 1000;
                                var fleeMap = GameScene.Scene?.MapControl;
                                if (fleeMap != null)
                                {
                                    int dx = Math.Sign(u.CurrentLocation.X - near.CurrentLocation.X);
                                    int dy = Math.Sign(u.CurrentLocation.Y - near.CurrentLocation.Y);
                                    var flee = new Point(u.CurrentLocation.X + dx * 6, u.CurrentLocation.Y + dy * 6);
                                    var goal = FindBestWalkableGoal(fleeMap, flee, 4, fallbackToTarget: false);
                                    if (!goal.IsEmpty)
                                    {
                                        var path = fleeMap.PathFinder?.FindPath(u.CurrentLocation, goal, 0, 25000);
                                        if (path != null && path.Count > 1)
                                        {
                                            fleeMap.CurrentPath = path;
                                            fleeMap.AutoPath = true;
                                        }
                                    }
                                }
                            }
                        }
                        else if (cur is MonsterObject &&
                                 Functions.MaxDistance(u.CurrentLocation, cur.CurrentLocation) > 1 &&
                                 CMain.Time >= _nextRepathTime)
                        {
                            // Chase a fleeing/moving target: melee auto-attack only
                            // fires within 1 tile, so keep walking it down.
                            _nextRepathTime = CMain.Time + 450;
                            var chaseMap = GameScene.Scene?.MapControl;
                            var chaseGoal = FindBestWalkableGoal(chaseMap, cur.CurrentLocation, 2);
                            var chasePath = chaseMap?.PathFinder?.FindPath(u.CurrentLocation, chaseGoal, 0, 25000);
                            if (chasePath != null && chasePath.Count > 1)
                            {
                                chaseMap.CurrentPath = chasePath;
                                chaseMap.AutoPath = true;
                            }
                        }
                        else if (cur == null || cur.Dead || !(cur is MonsterObject))
                        {
                            // Non-chain collect mode: stop once every collect item
                            // has been gathered, and turn the quest in when nothing
                            // else on it is pending.
                            if (!_chainActive && _lootQuest != null && GetNeededQuestItemNames().Count == 0)
                            {
                                var doneQuest = _lootQuest;
                                var user1 = MapObject.User;

                                var fresh = user1?.CurrentQuests?.FirstOrDefault(q => q.Id == doneQuest.Id) ?? doneQuest;
                                bool allDone = fresh?.TaskList is { Count: > 0 } && fresh.TaskList.All(IsTaskLineComplete);

                                if (!allDone)
                                {
                                    // The task list lags the final item by a beat;
                                    // hold the loop briefly so the sync can land
                                    // before giving up on the turn-in.
                                    if (_collectDoneTime == 0) _collectDoneTime = CMain.Time;
                                    if (CMain.Time < _collectDoneTime + 5000)
                                        return;

                                    _lootQuest = null;
                                    _lootCollectMode = false;
                                    _fightEngaged = false;
                                    _collectDoneTime = 0;
                                    GameScene.Scene?.ChatDialog?.ReceiveChat(
                                        IsChinese() ? "[自动] 收集完成。" : "[Auto] Collection complete.",
                                        ChatType.System);
                                    return;
                                }

                                _lootQuest = null;
                                _lootCollectMode = false;
                                _fightEngaged = false;
                                _collectDoneTime = 0;
                                var info = doneQuest.QuestInfo;
                                GameScene.Scene?.ChatDialog?.ReceiveChat(
                                    IsChinese() ? $"[自动] {info?.Name} 收集完成，前往交付。" :
                                                  $"[Auto] {info?.Name} collection complete, heading to turn-in.",
                                    ChatType.System);
                                if (!RouteToQuestNpc(info.FinishNPCIndex, info.Name))
                                    RouteToQuestNpc(info.NPCIndex, info.Name);
                            }
                            else
                            {
                                var mob = FindNearestMonster(_fightMonsterName);
                                if (mob != null)
                                {
                                    MapObject.TargetObjectID = mob.ObjectID;
                                    MapObject.MagicObjectID = mob.ObjectID;
                                    GameScene.Scene?.TargetSelectorDialog?.EngageTarget(mob.ObjectID);
                                }
                            }
                        }
                    }
                }
                return;
            }

            var scene = GameScene.Scene;
            var map = scene?.MapControl;
            var user = MapObject.User;
            if (map == null || user == null)
            {
                Cancel();
                return;
            }

            // Monster hunt: while walking with no matching mob in view, periodically
            // ask the server for live positions so the goal tracks the closest mob
            // as we move (not just on the final approach).
            if (_goalKind == AutoPilotGoalKind.MonsterHunt && _goalMonsterIndex > 0 &&
                CMain.Time >= _nextMobQueryTime &&
                !MapControl.Objects.Values.OfType<MonsterObject>().Any(m =>
                    !m.Dead && !m.Name.EndsWith(")") &&
                    (string.IsNullOrEmpty(_goalMonsterName) ||
                     m.Name.IndexOf(_goalMonsterName, StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                _nextMobQueryTime = CMain.Time + 10000;
                Network.Enqueue(new C.QueryMonsterPositions
                {
                    MonsterIndex = _goalMonsterIndex,
                    MapIndex = map.Index,
                    X = user.CurrentLocation.X,
                    Y = user.CurrentLocation.Y,
                });
            }

            // Death with auto-revive (GameScene sends TownRevive): hold the goal,
            // wait for the revive, then re-plan from wherever we wake up.
            if (user.Dead)
            {
                _reviveWait = true;
                return;
            }

            if (_reviveWait)
            {
                _reviveWait = false;
                WorldRouteHop lastHop = _route != null && _route.Hops.Count > 0
                    ? _route.Hops[_route.Hops.Count - 1]
                    : null;
                string label = _goalLabel;
                ResetRoute();

                if (_chainActive)
                {
                    _nextChainRetryTime = 0; // MonitorChain re-plans on the next tick
                }
                else if (lastHop != null)
                {
                    bool routed = StartRouteToCoord(lastHop.MapIndex,
                        new Point(lastHop.Destination.X, lastHop.Destination.Y), label);

                    if (!routed)
                        GameScene.Scene?.ChatDialog?.ReceiveChat(
                            IsChinese() ? "复活后无法重新规划路线，自动寻路已停止。" : "Unable to re-plan the route after revive; auto-path stopped.",
                            ChatType.System);
                }
                return;
            }

            if (_hopIndex >= _route.Hops.Count)
            {
                FinishGoal();
                return;
            }

            WorldRouteHop hop = _route.Hops[_hopIndex];

            // Handle optional NPC teleport hop.
            if (hop.Kind == RouteHopKind.NpcTeleport)
            {
                if (CMain.Time < _lastTeleportTime + 2500)
                    return;

                uint objId = ResolveTeleportNpcObjectId(hop);
                if (objId != 0 && GameScene.Gold >= GameScene.TeleportToNPCCost)
                {
                    _lastTeleportTime = CMain.Time;
                    Network.Enqueue(new C.TeleportToNPC { ObjectID = objId });
                    return;
                }

                // Fallback: re-route without NPC teleports.
                var last = _route.Hops[_route.Hops.Count - 1];
                StartRouteToCoord(last.MapIndex, new Point(last.Destination.X, last.Destination.Y), _goalLabel, allowNpcTeleport: false);
                return;
            }

            // Waiting for server map transfer if we're not yet on hop.MapIndex.
            if (map.Index != hop.MapIndex)
            {
                // If we arrived at a later hop's map directly, sync up.
                for (int i = _hopIndex + 1; i < _route.Hops.Count; i++)
                {
                    if (_route.Hops[i].MapIndex == map.Index)
                    {
                        _hopIndex = i;
                        hop = _route.Hops[_hopIndex];
                        break;
                    }
                }
                if (map.Index != hop.MapIndex)
                    return;
            }

            Point target = new Point(hop.Destination.X, hop.Destination.Y);
            bool isFinalHop = _hopIndex == _route.Hops.Count - 1;

            // MonsterHunt final approach: steer at the nearest live monster's actual
            // position instead of the static nav-graph spawn point (mobs wander far
            // from their recorded spawn, so the recorded coordinate can be empty).
            bool trackMonster = isFinalHop && _goalKind == AutoPilotGoalKind.MonsterHunt;
            MonsterObject trackedMob = null;
            if (trackMonster)
            {
                trackedMob = FindNearestMonster(_goalMonsterName);
                if (trackedMob != null)
                    target = new Point(trackedMob.CurrentLocation.X, trackedMob.CurrentLocation.Y);
                else if (_goalMonsterIndex > 0 && CMain.Time >= _nextMobQueryTime)
                {
                    // No live mob of the species in view — ask the server where the
                    // nearest live ones actually are (refresh only; see OnMonsterPositions).
                    // Fires during the whole walk so the goal tracks the closest mob.
                    _nextMobQueryTime = CMain.Time + (isFinalHop ? 5000 : 10000);
                    Network.Enqueue(new C.QueryMonsterPositions
                    {
                        MonsterIndex = _goalMonsterIndex,
                        MapIndex = scene.MapControl.Index,
                        X = MapObject.User.CurrentLocation.X,
                        Y = MapObject.User.CurrentLocation.Y,
                    });
                }
            }

            if (CMain.Time >= _nextTraceTime)
            {
                _nextTraceTime = CMain.Time + 2000;
                var p0 = map.CurrentPath != null && map.CurrentPath.Count > 0 ? map.CurrentPath[0].Location : Point.Empty;
                Console.WriteLine($"[AP] t={CMain.Time} loc={user.CurrentLocation} hop={_hopIndex}/{_route.Hops.Count} " +
                    $"dst={target} final={isFinalHop} tracked={(trackedMob != null ? trackedMob.ObjectID.ToString() : "-")}@{trackedMob?.CurrentLocation} " +
                    $"autoPath={map.AutoPath} pathLen={map.CurrentPath?.Count ?? -1} path0={p0} lastGoal={_lastLocalGoal}");
            }

            int dist = Functions.MaxDistance(user.CurrentLocation, target);

            // Check arrival on final hop.
            if (hop.Kind == RouteHopKind.TakePortal)
            {
                if (dist == 0)
                {
                    // Standing on portal tile — wait briefly for server S.MapChanged.
                    return;
                }
            }
            else if (isFinalHop)
            {
                int arriveRadius = _goalKind == AutoPilotGoalKind.Npc ? 3
                    : _goalKind == AutoPilotGoalKind.MonsterHunt ? (trackedMob != null ? 1 : 6) : 1;

                if (dist <= arriveRadius)
                {
                    FinishGoal();
                    return;
                }
            }
            else if (dist <= 1)
            {
                _hopIndex++;
                _nextRepathTime = 0;
                _lastLocalGoal = Point.Empty;
                scene.AutoPathBanner?.Refresh();
                return;
            }

            // Issue or refresh the local A* path. While tracking a live monster,
            // re-issue from the player's CURRENT position on every gate expiry:
            // the built-in chase-walk (CheckInput) can pull the player off the
            // path, and a stale path whose head node lies behind the player then
            // drags it backward — the left-right ping-pong.
            bool pathIdle = !map.AutoPath || map.CurrentPath == null || map.CurrentPath.Count == 0;
            bool goalMoved = Functions.MaxDistance(_lastLocalGoal, target) > 2;
            if (pathIdle || trackedMob != null || goalMoved)
            {
                if (CMain.Time < _nextRepathTime)
                    return;

                _nextRepathTime = CMain.Time + 450;
                Point walkGoal = FindBestWalkableGoal(map, target, hop.Kind == RouteHopKind.TakePortal ? 0 : 4);
                // Generous cap: long cross-country hops legitimately explore tens of
                // thousands of nodes; the cap only stops pathological full-map scans.
                var path = map.PathFinder?.FindPath(user.CurrentLocation, walkGoal, 0, 150000);
                if (path != null && path.Count > 1)
                {
                    map.CurrentPath = path;
                    map.AutoPath = true;
                    _lastLocalGoal = walkGoal;
                }
                else if (dist <= 2 && isFinalHop)
                {
                    FinishGoal();
                }
                else if (_chainActive)
                {
                    // Keep the chain alive: drop the route (chain monitoring re-plans
                    // from the current position in a few seconds) instead of killing
                    // the whole quest chain over one failed path attempt.
                    ResetRoute();
                    _nextChainRetryTime = CMain.Time + 4000;
                    GameScene.Scene?.AutoPathBanner?.Refresh();
                }
                else
                {
                    Cancel(IsChinese() ? "目标点不可达，已停止自动寻路。" : "Destination unreachable; auto-path cancelled.");
                }
            }

            scene.AutoPathBanner?.Refresh();
        }

        private void FinishGoal()
        {
            var scene = GameScene.Scene;
            var map = scene?.MapControl;
            var user = MapObject.User;
            var kind = _goalKind;
            uint npcObjId = _goalNpcObjectId;
            string monsterName = _goalMonsterName;
            string label = _goalLabel;

            ResetRoute();
            GameScene.Scene?.AutoPathBanner?.Refresh();

            if (map == null || user == null)
                return;

            if (kind == AutoPilotGoalKind.Npc)
            {
                NPCObject npc = null;
                if (npcObjId != 0 && MapControl.Objects.TryGetValue(npcObjId, out MapObject direct) && direct is NPCObject dn)
                {
                    npc = dn;
                }
                else
                {
                    int bestDist = int.MaxValue;
                    foreach (var ob in MapControl.Objects.Values)
                    {
                        if (ob is NPCObject candidate)
                        {
                            int d = Functions.MaxDistance(user.CurrentLocation, candidate.CurrentLocation);
                            if (d < bestDist && d <= 8)
                            {
                                bestDist = d;
                                npc = candidate;
                            }
                        }
                    }
                }

                if (npc != null && CMain.Time >= _lastNpcCallTime + 400)
                {
                    _lastNpcCallTime = CMain.Time;
                    GameScene.NPCID = npc.ObjectID;
                    Network.Enqueue(new C.CallNPC { ObjectID = npc.ObjectID, Key = "[@Main]" });
                }

                // Chain turn-in arrival (quest delivered/gone): the chain is done.
                if (_chainActive)
                {
                    var refreshed = user.CurrentQuests?.FirstOrDefault(q => q.Id == _chainQuest.Id);
                    if (refreshed == null || refreshed.Completed)
                    {
                        FinishChain();
                        scene?.ChatDialog?.ReceiveChat(
                            IsChinese() ? "[进阶] 任务链完成。" : "[Advanced] Quest chain complete.",
                            ChatType.System);
                    }
                }
            }
            else if (kind == AutoPilotGoalKind.MonsterHunt)
            {
                MonsterObject bestMob = FindNearestMonster(monsterName);

                if (bestMob != null)
                {
                    MapObject.TargetObjectID = bestMob.ObjectID;
                    MapObject.MagicObjectID = bestMob.ObjectID;
                    scene?.TargetSelectorDialog?.EngageTarget(bestMob.ObjectID);

                    // Remember the hunt across ResetRoute (which cleared
                    // _goalKind): the fight/loot loop keys off this.
                    _fightEngaged = true;
                    _fightMonsterName = monsterName;
                }
            }
            else if (!string.IsNullOrEmpty(label))
            {
                scene?.ChatDialog?.ReceiveChat(
                    IsChinese() ? $"已到达目的地：{label}" : $"Arrived at destination: {label}",
                    ChatType.System);
            }
        }

        /// <summary>
        /// Nearest visible live monster on the current map. When a monster name is
        /// given only name-matching mobs are eligible (strict — the pilot must never
        /// engage the wrong species). Keeps the previously tracked mob unless it
        /// died, left view, or another matching mob is 4+ tiles closer, so the walk
        /// goal does not flip-flop between two equally near mobs while they move.
        /// Returns null when no eligible monster is visible.
        /// </summary>
        private MonsterObject FindNearestMonster(string monsterName)
        {
            var user = MapObject.User;
            if (user == null) return null;

            MonsterObject best = null;
            int bestDist = int.MaxValue;
            MonsterObject tracked = null;
            int trackedDist = int.MaxValue;

            foreach (var ob in MapControl.Objects.Values)
            {
                if (ob is MonsterObject mob && !mob.Dead && !mob.Name.EndsWith(")"))
                {
                    if (!string.IsNullOrEmpty(monsterName) &&
                        mob.Name.IndexOf(monsterName, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    int d = Functions.MaxDistance(user.CurrentLocation, mob.CurrentLocation);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = mob;
                    }
                    if (mob.ObjectID == _trackedMonsterId)
                    {
                        tracked = mob;
                        trackedDist = d;
                    }
                }
            }

            if (tracked != null && (best == tracked || trackedDist <= bestDist + 4))
                best = tracked;

            _trackedMonsterId = best?.ObjectID ?? 0;
            return best;
        }

        /// <summary>
        /// Item names still missing from the loot quest's collect tasks, parsed
        /// from its localized task lines ("收集 X: 0/1" / "Collect X: 0/1").
        /// </summary>
        private List<string> GetNeededQuestItemNames()
        {
            var names = new List<string>();
            var user = MapObject.User;
            if (_lootQuest == null || user == null) return names;

            var quest = user.CurrentQuests?.FirstOrDefault(q => q.Id == _lootQuest.Id) ?? _lootQuest;
            if (quest?.TaskList == null) return names;

            foreach (string line in quest.TaskList)
            {
                if (string.IsNullOrWhiteSpace(line) || IsTaskLineComplete(line)) continue;

                Match m = CollectTaskRegex.Match(line);
                if (!m.Success) continue;

                string name = m.Groups["name"].Value.Trim();
                if (name.Length > 0 && !names.Contains(name)) names.Add(name);
            }
            return names;
        }

        /// <summary>
        /// Quest loot: harvest adjacent unharvested corpses (尸体采集) and walk to /
        /// pick up ground drops matching the loot quest's incomplete collect tasks.
        /// Returns true when it took control of the character — the caller must not
        /// re-route or re-engage this frame. While a route is still walking only
        /// items directly in the way are taken; otherwise up to 8 tiles detour.
        /// </summary>
        private bool TickLoot(bool traveling)
        {
            if (!_chainActive && _goalKind != AutoPilotGoalKind.MonsterHunt && !_fightEngaged) return false;

            var user = MapObject.User;
            var map = GameScene.Scene?.MapControl;
            if (user == null || user.Dead || map == null) return false;

            // Combat keeps priority: never detour while a live target is engaged.
            var engaged = MapObject.TargetObject;
            if (engaged != null && !engaged.Dead) return false;

            List<string> needed = GetNeededQuestItemNames();
            if (needed.Count == 0) return false;

            bool trace = CMain.Time >= _nextLootTraceTime;
            if (trace) _nextLootTraceTime = CMain.Time + 2000;
            string TraceHead() => $"[LOOT] t={CMain.Time} loc=({user.CurrentLocation.X},{user.CurrentLocation.Y}) needed=[{string.Join(",", needed)}] traveling={traveling}";

            if (trace)
            {
                MonsterObject dbgCorpse = null;
                int dbgCorpseDist = int.MaxValue;
                ItemObject dbgItem = null;
                int dbgItemDist = int.MaxValue;
                foreach (var ob in MapControl.Objects.Values)
                {
                    if (ob is MonsterObject m && m.Dead && m.CurrentAction != MirAction.Skeleton &&
                        (m.AI == 1 || m.AI == 2 || m.AI == 9) &&
                        !(_harvestAttempts.TryGetValue(m.ObjectID, out int a) && a >= 8))
                    {
                        int d = Functions.MaxDistance(user.CurrentLocation, m.CurrentLocation);
                        if (d <= 4 && d < dbgCorpseDist) { dbgCorpseDist = d; dbgCorpse = m; }
                    }
                    else if (ob is ItemObject it && !string.IsNullOrEmpty(it.Name) &&
                             !(_lootFailures.TryGetValue(it.ObjectID, out int f) && f >= 3) &&
                             needed.Any(n => it.Name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        int d = Functions.MaxDistance(user.CurrentLocation, it.CurrentLocation);
                        if (d < dbgItemDist) { dbgItemDist = d; dbgItem = it; }
                    }
                }
                Console.WriteLine($"{TraceHead()} corpse={(dbgCorpse == null ? "-" : $"{dbgCorpse.ObjectID}@{dbgCorpse.CurrentLocation} d={dbgCorpseDist}")} " +
                    $"item={(dbgItem == null ? "-" : $"{dbgItem.ObjectID}@{dbgItem.CurrentLocation} d={dbgItemDist} name={dbgItem.Name}")} " +
                    $"engaged={(engaged == null ? "none" : $"{engaged.ObjectID}{(engaged.Dead ? " dead" : " alive")}")}");
            }

            // 1. 尸体采集 — harvest the nearest unharvested corpse, walking next to
            //    it first if needed. Harvestable species are the HarvestMonster
            //    family: deer and other passive mobs run AI 1/2, butchers AI 9;
            //    the server no-ops on everything else. Two harvest actions prime
            //    the corpse, the third yields the drops, and the server's action
            //    gate spaces harvests ~2.5s apart — so retry slowly, cap attempts.
            MonsterObject corpse = null;
            int corpseDist = int.MaxValue;
            foreach (var ob in MapControl.Objects.Values)
            {
                if (!(ob is MonsterObject mob) || !mob.Dead ||
                    mob.CurrentAction == MirAction.Skeleton)
                    continue;
                int ai = mob.AI;
                if (ai != 1 && ai != 2 && ai != 9) continue;
                if (_harvestAttempts.TryGetValue(mob.ObjectID, out int att) && att >= 8) continue;

                int d = Functions.MaxDistance(user.CurrentLocation, mob.CurrentLocation);
                if (d <= 4 && d < corpseDist)
                {
                    corpseDist = d;
                    corpse = mob;
                }
            }

            if (corpse != null)
            {
                    if (corpseDist <= 1)
                    {
                        if (CMain.Time >= _nextHarvestTime)
                        {
                            _harvestAttempts.TryGetValue(corpse.ObjectID, out int attempts);
                            _harvestAttempts[corpse.ObjectID] = attempts + 1;
                            _nextHarvestTime = CMain.Time + 2700;
                            user.QueuedAction = new QueuedAction
                            {
                                Action = MirAction.Harvest,
                                Direction = Functions.DirectionFromPoint(user.CurrentLocation, corpse.CurrentLocation),
                                Location = user.CurrentLocation,
                            };
                            if (trace)
                                Console.WriteLine($"{TraceHead()} harvest#{attempts + 1} corpse={corpse.ObjectID}@{corpse.CurrentLocation} ai={corpse.AI} act={corpse.CurrentAction}");
                        }
                        else if (trace)
                            Console.WriteLine($"{TraceHead()} hold corpse={corpse.ObjectID}@{corpse.CurrentLocation} dist={corpseDist} nextHarvest={_nextHarvestTime - CMain.Time}");
                        return true; // hold position while working the corpse
                    }

                    // Walk to a free tile beside the corpse — never onto it: the
                    // server harvests the tiles in front of the character.
                    if (CMain.Time >= _nextLootPathTime)
                    {
                        _nextLootPathTime = CMain.Time + 500;
                        Point adj = FindAdjacentWalkable(map, corpse.CurrentLocation, user.CurrentLocation);
                        var path = adj.IsEmpty ? null : map.PathFinder?.FindPath(user.CurrentLocation, adj, 0, 8000);
                        if (path != null && path.Count > 1)
                        {
                            map.CurrentPath = path;
                            map.AutoPath = true;
                            if (trace)
                                Console.WriteLine($"{TraceHead()} approach corpse={corpse.ObjectID}@{corpse.CurrentLocation} dist={corpseDist} adj={adj} pathLen={path.Count}");
                        }
                        else
                        {
                            _harvestAttempts[corpse.ObjectID] = 99; // unreachable — give up on it
                            if (trace)
                                Console.WriteLine($"{TraceHead()} corpse={corpse.ObjectID}@{corpse.CurrentLocation} UNREACHABLE, giving up");
                        }
                    }
                    return true;
            }

            // 2. Ground drops — nearest needed item; skip items that already
            //    failed to be picked up or reached too many times.
            ItemObject best = null;
            int bestDist = int.MaxValue;
            foreach (var ob in MapControl.Objects.Values)
            {
                if (!(ob is ItemObject item) || string.IsNullOrEmpty(item.Name)) continue;
                if (_lootFailures.TryGetValue(item.ObjectID, out int fails) && fails >= 3) continue;

                bool match = false;
                foreach (string n in needed)
                {
                    if (item.Name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        match = true;
                        break;
                    }
                }
                if (!match) continue;

                int d = Functions.MaxDistance(user.CurrentLocation, item.CurrentLocation);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = item;
                }
            }

            if (trace && best != null)
                Console.WriteLine($"{TraceHead()} item={best.ObjectID}@{best.CurrentLocation} dist={bestDist} traveling={traveling}");
            if (best == null || bestDist > (traveling ? 1 : 8)) return false;

            if (bestDist == 0)
            {
                if (CMain.Time >= GameScene.PickUpTime)
                {
                    GameScene.PickUpTime = CMain.Time + 200;
                    _lootFailures[best.ObjectID] = _lootFailures.TryGetValue(best.ObjectID, out int f) ? f + 1 : 1;
                    Network.Enqueue(new C.PickUp());
                }
                return true;
            }

            if (CMain.Time >= _nextLootPathTime)
            {
                _nextLootPathTime = CMain.Time + 500;
                var path = map.PathFinder?.FindPath(user.CurrentLocation, best.CurrentLocation, 0, 8000);
                if (path != null && path.Count > 1)
                {
                    map.CurrentPath = path;
                    map.AutoPath = true;
                }
                else
                {
                    // Unreachable tile — stop trying this item so the pilot can
                    // get back to fighting.
                    _lootFailures[best.ObjectID] = _lootFailures.TryGetValue(best.ObjectID, out int f) ? f + 1 : 1;
                    return false;
                }
            }
            return true;
        }

        /// <summary>Nearest of the 8 tiles around the corpse that is walkable,
        /// preferring the one closest to the character. Point.Empty when none.</summary>
        private static Point FindAdjacentWalkable(MapControl map, Point corpseLoc, Point userLoc)
        {
            Point best = Point.Empty;
            int bestDist = int.MaxValue;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var candidate = new Point(corpseLoc.X + dx, corpseLoc.Y + dy);
                    if (!map.EmptyCell(candidate)) continue;
                    int d = Functions.MaxDistance(userLoc, candidate);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = candidate;
                    }
                }
            }
            return best;
        }

        internal static Point FindBestWalkableGoal(MapControl map, Point target, int maxRadius, bool fallbackToTarget = true)
        {
            if (maxRadius <= 0)
                return target;

            if (map.EmptyCell(target))
                return target;

            Point userLoc = MapObject.User?.CurrentLocation ?? target;
            Point best = Point.Empty;
            int bestDist = int.MaxValue;

            for (int r = 1; r <= maxRadius; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                        var candidate = new Point(target.X + dx, target.Y + dy);
                        if (map.EmptyCell(candidate))
                        {
                            int d = Functions.MaxDistance(userLoc, candidate);
                            if (d < bestDist)
                            {
                                bestDist = d;
                                best = candidate;
                            }
                        }
                    }
                }
                if (bestDist < int.MaxValue)
                    return best;
            }

            if (fallbackToTarget)
                return target;

            // No walkable cell near the target (mob in a blocked pocket) — caller
            // must not attempt pathfinding onto an unreachable goal.
            return Point.Empty;
        }

        private static uint ResolveTeleportNpcObjectId(WorldRouteHop hop)
        {
            if (GameScene.MapInfoList.TryGetValue(hop.MapIndex, out var record) && record?.MapInfo?.NPCs != null)
            {
                foreach (var npc in record.MapInfo.NPCs)
                {
                    if (npc.CanTeleportTo && npc.Location.X == hop.Destination.X && npc.Location.Y == hop.Destination.Y)
                        return npc.ObjectID;
                }
            }
            return 0;
        }
    }

    /// <summary>
    /// Compact HUD status card displayed while <see cref="CrossMapAutoPilot"/> is actively navigating
    /// (<c>272x100</c> headerless <see cref="MirWindowFrame"/> matching <c>component-uikit-hud-chat</c> 1:1).
    /// </summary>
    public sealed class AutoPathBanner : MirWindowFrame
    {
        private readonly MirLabel _headerLabel;
        private readonly MirLabel _targetLabel;
        private readonly MirSkinButton _cancelButton;
        private readonly MirSkinProgressBar _progressBar;
        private bool _previewMode;
        private string _lastTarget = string.Empty;

        public AutoPathBanner()
        {
            FooterStyle = WindowFooterStyle.Slim;
            ShowHeader = false;
            ShowWatermark = false;
            ShowCloseButton = false;
            Movable = true;
            Size = new Size(272, 100);
            Location = new Point((Settings.ScreenWidth - 272) / 2, 144);
            Visible = false;

            var nc = ContentBounds;

            _headerLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(nc.X + 6, nc.Y + 2),
                Size = new Size(176, 18),
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 224, 134),
                OutLine = true,
                NotControl = true,
                Text = UiKit.L("跨图自动寻路中", "Auto-Pathing"),
            };

            _cancelButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Accent,
                Location = new Point(nc.Right - 58, nc.Y),
                Size = new Size(54, 18),
                Text = UiKit.L("取消", "Stop"),
            };
            _cancelButton.Click += (o, e) => GameScene.Scene?.AutoPilot?.Cancel();

            _targetLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(nc.X + 6, nc.Y + 24),
                Size = new Size(nc.Width - 12, 18),
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
                Font = new Font(Settings.FontName, 7.5F),
                ForeColour = Color.FromArgb(216, 220, 228),
                OutLine = true,
                NotControl = true,
            };

            _progressBar = new MirSkinProgressBar
            {
                Parent = this,
                Style = MirProgressStyle.Slim,
                Tone = MirProgressTone.Gold,
                Location = new Point(nc.X + 6, nc.Y + 46),
                Size = new Size(nc.Width - 12, 10),
                Ratio = 0.5f,
            };
        }

        public void ApplyPreviewData(int remainingHops, string targetText, float progressRatio)
        {
            _previewMode = true;
            _headerLabel.Text = UiKit.L($"跨图自动寻路中 · 剩余 {remainingHops} 跳", $"Auto-Path · {remainingHops} hops left");
            _targetLabel.Text = targetText;
            _progressBar.Ratio = progressRatio;
            _cancelButton.Text = UiKit.L("取消", "Stop");
            Visible = true;
        }

        public void Refresh()
        {
            if (_previewMode) return;
            var pilot = GameScene.Scene?.AutoPilot;
            bool active = pilot != null && pilot.IsActive;
            Visible = active;
            if (!active)
                return;

            int rem = Math.Max(0, pilot.TotalHops - pilot.CurrentHopIndex);
            _headerLabel.Text = UiKit.L($"跨图自动寻路中 · 剩余 {rem} 跳", $"Auto-Path · {rem} hops left");
            float ratio = pilot.TotalHops > 0
                ? Math.Clamp((pilot.CurrentHopIndex + 0.5f) / pilot.TotalHops, 0.08f, 1f)
                : 0.5f;
            _progressBar.Ratio = ratio;

            string text = pilot.CurrentStatusText;
            if (text != _lastTarget)
            {
                _lastTarget = text;
                _targetLabel.Text = text;
            }
            _cancelButton.Text = UiKit.L("取消", "Stop");
        }
    }
}
