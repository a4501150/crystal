// Translation pipeline for Crystal server data.
//
// extract : load Server.MirDB via the server's own serializer and dump all
//           translatable name fields to JSON. Each entry is {Key, Name} —
//           Key is the stable id (Index, or FileName/Name for maps/magics),
//           Name is the field the game displays. A translated file keeps the
//           Keys and replaces the Names.
// apply   : load Server.MirDB, replace names from a translated JSON, save the
//           DB to a new file (bilingual switch keeps the original untouched).
//
// Run with CWD = Run/ (needs ./Configs, ./Maps next to Server.MirDB).

using System.Text.Json;
using Server;
using Server.MirEnvir;

if (args.Length < 1)
{
    Console.WriteLine("usage: TranslationTool extract [out.json] | apply <in.json> [outDb]");
    return 1;
}

Settings.Load();

// optional override so the tool can read the English DB while Setup.ini says Chinese
var dbOverride = Environment.GetEnvironmentVariable("CRYSTAL_DB");
if (!string.IsNullOrEmpty(dbOverride)) Server.MirEnvir.Envir.DatabasePath = dbOverride;

var env = Envir.Edit;
if (!env.LoadDB())
{
    Console.WriteLine("DB load failed (run with CWD = Run/)");
    return 1;
}

Console.WriteLine($"DB loaded: {env.ItemInfoList.Count} items, {env.MonsterInfoList.Count} monsters, " +
                  $"{env.NPCInfoList.Count} npcs, {env.QuestInfoList.Count} quests, " +
                  $"{env.MagicInfoList.Count} magics, {env.MapInfoList.Count} maps");

switch (args[0])
{
    case "extract":
    {
        var path = args.Length > 1 ? args[1] : "strings.json";
        var doc = new
        {
            items = env.ItemInfoList.Select(i => new { Key = i.Index, i.Name, i.ToolTip }).ToArray(),
            monsters = env.MonsterInfoList.Select(m => new { Key = m.Index, m.Name, m.DropPath }).ToArray(),
            npcs = env.NPCInfoList.Select(n => new { Key = n.Index, n.Name, FileName = n.FileName }).ToArray(),
            quests = env.QuestInfoList.Select(q => new { Key = q.Index, q.Name, q.Group, FileName = q.FileName, q.GotoMessage, q.KillMessage, q.ItemMessage, q.FlagMessage, q.NpcIndex, q.FinishNpcIndex, q.RequiredMinLevel, q.RequiredMaxLevel, RequiredClass = q.RequiredClass.ToString(), Type = q.Type.ToString() }).ToArray(),
            magics = env.MagicInfoList.Select(m => new { Key = m.Name, Name = m.Name }).ToArray(),
            maps = env.MapInfoList.Select(m => new { Key = m.FileName, Name = m.Title }).ToArray(),
        };
        var json = JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
        Console.WriteLine($"wrote {path}");
        break;
    }

    case "apply":
    {
        if (args.Length < 2) { Console.WriteLine("apply needs <in.json>"); return 1; }
        var json = JsonDocument.Parse(File.ReadAllText(args[1])).RootElement;

        int applied = 0;

        var items = json.GetProperty("items").EnumerateArray()
            .GroupBy(x => x.GetProperty("Key").GetString()).ToDictionary(gp => gp.Key, gp => gp.Last().GetProperty("Name").GetString());
        foreach (var i in env.ItemInfoList)
            if (items.TryGetValue(i.Index.ToString(), out var name) && !string.IsNullOrEmpty(name) && name != i.Name)
            { i.Name = name; applied++; }

        var monsters = json.GetProperty("monsters").EnumerateArray()
            .GroupBy(x => x.GetProperty("Key").GetString()).ToDictionary(gp => gp.Key, gp => gp.Last().GetProperty("Name").GetString());
        foreach (var m in env.MonsterInfoList)
            if (monsters.TryGetValue(m.Index.ToString(), out var name) && !string.IsNullOrEmpty(name) && name != m.Name)
            { m.Name = name; applied++; }

        var npcs = json.GetProperty("npcs").EnumerateArray()
            .GroupBy(x => x.GetProperty("Key").GetString()).ToDictionary(gp => gp.Key, gp => gp.Last().GetProperty("Name").GetString());
        foreach (var n in env.NPCInfoList)
            if (npcs.TryGetValue(n.Index.ToString(), out var name) && !string.IsNullOrEmpty(name) && name != n.Name)
            { n.Name = name; applied++; }

        var quests = json.GetProperty("quests").EnumerateArray()
            .GroupBy(x => x.GetProperty("Key").GetString()).ToDictionary(gp => gp.Key, gp => gp.Last().GetProperty("Name").GetString());
        foreach (var q in env.QuestInfoList)
            if (quests.TryGetValue(q.Index.ToString(), out var name) && !string.IsNullOrEmpty(name) && name != q.Name)
            { q.Name = name; applied++; }

        var magics = json.GetProperty("magics").EnumerateArray()
            .GroupBy(x => x.GetProperty("Key").GetString()).ToDictionary(gp => gp.Key, gp => gp.Last().GetProperty("Name").GetString());
        foreach (var m in env.MagicInfoList)
            if (magics.TryGetValue(m.Name, out var name) && !string.IsNullOrEmpty(name) && name != m.Name)
            { m.Name = name; applied++; }

        var maps = json.GetProperty("maps").EnumerateArray()
            .GroupBy(x => x.GetProperty("Key").GetString()).ToDictionary(gp => gp.Key, gp => gp.Last().GetProperty("Name").GetString());
        foreach (var m in env.MapInfoList)
            if (maps.TryGetValue(m.FileName, out var title) && !string.IsNullOrEmpty(title) && title != m.Title)
            { m.Title = title; applied++; }

        Console.WriteLine($"applied {applied} name replacements");

        if (args.Length > 2)
        {
            Envir.DatabasePath = args[2];   // save to the Chinese DB copy
            env.SaveDB();
            Envir.DatabasePath = Path.Combine(".", "Server.MirDB");
            Console.WriteLine($"saved {args[2]}");
        }
        break;
    }

    case "dragon":
    {
        // dragon <zhMonsterName> <zhBodyName> [outDb] — repoint the dragon record
        // at the translated monster names so it resolves under Language=Chinese
        if (args.Length < 3) { Console.WriteLine("dragon <zhMonsterName> <zhBodyName> [outDb]"); return 1; }
        env.DragonInfo.MonsterName = args[1];
        env.DragonInfo.BodyName = args[2];
        if (args.Length > 3)
        {
            Envir.DatabasePath = args[3];
            env.SaveDB();
            Envir.DatabasePath = Path.Combine(".", "Server.MirDB");
            Console.WriteLine($"dragon record updated, saved {args[3]}");
        }
        else Console.WriteLine($"dragon record updated in memory only (no outDb given)");
        break;
    }

    case "patchmagics":
    {
        // patchmagics <map.json> [outDb] — map of currentName -> officialName
        if (args.Length < 2) { Console.WriteLine("patchmagics <map.json> [outDb]"); return 1; }
        var patch = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(args[1]));
        int fixedCount = 0;
        foreach (var m in env.MagicInfoList)
            if (patch.TryGetValue(m.Name, out var official) && m.Name != official)
            { m.Name = official; fixedCount++; }
        Console.WriteLine($"patched {fixedCount} magic names");
        if (args.Length > 2)
        {
            Envir.DatabasePath = args[2];
            env.SaveDB();
            Envir.DatabasePath = Path.Combine(".", "Server.MirDB");
            Console.WriteLine($"saved {args[2]}");
        }
        break;
    }

    case "dumpstats":
    {
        var path2 = args.Length > 1 ? args[1] : "stats.json";
        var doc2 = new
        {
            items = env.ItemInfoList.Select(i => new { i.Index, i.Name, i.Weight, i.Image, i.Durability, i.Price, i.StackSize, i.RequiredAmount }).ToArray(),
            monsters = env.MonsterInfoList.Select(m => new { m.Index, m.Name, m.Level, HP = m.Stats[Stat.HP], m.ViewRange, m.AI }).ToArray(),
            npcs = env.NPCInfoList.Select(n => new { n.Index, n.Name, n.MapIndex, n.Location, n.FileName }).ToArray(),
            quests = env.QuestInfoList.Select(q => new { q.Index, q.Name, q.FileName, q.GotoMessage, q.KillMessage, q.ItemMessage, q.FlagMessage }).ToArray(),
        };
        File.WriteAllText(path2, JsonSerializer.Serialize(doc2));
        Console.WriteLine($"wrote {path2}");
        break;
    }

    case "overlay":
    {
        // overlay <official.json> [outDb] — adopt authentic Chinese names by index
        // from an older official release DB; entries absent there keep current names.
        if (args.Length < 2) { Console.WriteLine("overlay <official.json> [outDb] [matches.json]"); return 1; }
        var off = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(args[1]));
        Dictionary<int, int> npcMatch = null, questMatch = null;
        if (args.Length > 3)
        {
            var m = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(args[3]));
            npcMatch = new Dictionary<int, int>();
            foreach (var p in m.GetProperty("npcs").EnumerateArray())
                npcMatch[p[0].GetInt32()] = p[1].GetInt32();
            questMatch = new Dictionary<int, int>();
            foreach (var p in m.GetProperty("quests").EnumerateArray())
                questMatch[p[0].GetInt32()] = p[1].GetInt32();
        }

        int items = 0, monsters = 0, npcs = 0, quests = 0, magics = 0, maps = 0;
        // the official release left many names untranslated (ASCII) — keep our
        // glossary name for those instead of regressing to English
        static bool IsChinese(string s) => !string.IsNullOrEmpty(s) && s.Any(c => c > 127);
        foreach (var e in off.GetProperty("items").EnumerateArray())
        {
            var idx = e.GetProperty("Key").GetInt32();
            var name = e.GetProperty("Name").GetString();
            var info = env.ItemInfoList.FirstOrDefault(i => i.Index == idx);
            if (info == null) continue;
            if (IsChinese(name) && name != info.Name) { info.Name = name; items++; }
            var tip = e.TryGetProperty("ToolTip", out var tt) ? tt.GetString() : null;
            if (IsChinese(tip) && tip != info.ToolTip) { info.ToolTip = tip; }
        }
        foreach (var e in off.GetProperty("monsters").EnumerateArray())
        {
            var idx = e.GetProperty("Key").GetInt32();
            var name = e.GetProperty("Name").GetString();
            if (!IsChinese(name)) continue;
            var info = env.MonsterInfoList.FirstOrDefault(m => m.Index == idx);
            if (info != null && name != info.Name) { info.Name = name; monsters++; }
        }
        // the official release kept NPC names in English — glossary names are
        // better; only quest names are adopted (those are translated there)
        if (npcMatch != null)
        {
            foreach (var (ourIdx, theirIdx) in npcMatch)
            {
                var e = off.GetProperty("npcs").EnumerateArray().FirstOrDefault(x => x.GetProperty("Key").GetInt32() == theirIdx);
                if (e.ValueKind == JsonValueKind.Undefined) continue;
                var name = e.GetProperty("Name").GetString();
                if (!IsChinese(name)) continue;
                var info = env.NPCInfoList.FirstOrDefault(n => n.Index == ourIdx);
                if (info != null && name != info.Name) { info.Name = name; npcs++; }
            }
        }
        if (questMatch != null)
        {
            foreach (var (ourIdx, theirIdx) in questMatch)
            {
                var e = off.GetProperty("quests").EnumerateArray().FirstOrDefault(x => x.GetProperty("Key").GetInt32() == theirIdx);
                if (e.ValueKind == JsonValueKind.Undefined) continue;
                var name = e.GetProperty("Name").GetString();
                var info = env.QuestInfoList.FirstOrDefault(q => q.Index == ourIdx);
                if (info == null) continue;
                if (!string.IsNullOrEmpty(name) && name != info.Name) { info.Name = name; quests++; }
                // quest tracking messages also live in the DB (composed from NPC
                // script quest lines); take the official Chinese ones
                if (!IsChinese(name)) continue;
                var go = e.TryGetProperty("GotoMessage", out var g1) ? g1.GetString() : null;
                var ki = e.TryGetProperty("KillMessage", out var k1) ? k1.GetString() : null;
                var it = e.TryGetProperty("ItemMessage", out var i1) ? i1.GetString() : null;
                var fl = e.TryGetProperty("FlagMessage", out var f1) ? f1.GetString() : null;
                var gr = e.TryGetProperty("Group", out var g0) ? g0.GetString() : null;
                if (IsChinese(gr)) info.Group = gr;
                if (IsChinese(go)) info.GotoMessage = go;
                if (IsChinese(ki)) info.KillMessage = ki;
                if (IsChinese(it)) info.ItemMessage = it;
                if (IsChinese(fl)) info.FlagMessage = fl;
            }
        }
        else foreach (var e in off.GetProperty("quests").EnumerateArray())
        {
            var idx = e.GetProperty("Key").GetInt32();
            var name = e.GetProperty("Name").GetString();
            var info = env.QuestInfoList.FirstOrDefault(q => q.Index == idx);
            if (info != null && !string.IsNullOrEmpty(name) && name != info.Name) { info.Name = name; quests++; }
        }
        // magics carry no stable index in the extract; both DBs share list order
        var offMagics = off.GetProperty("magics").EnumerateArray().Select(e => e.GetProperty("Name").GetString()).ToList();
        for (int i = 0; i < env.MagicInfoList.Count && i < offMagics.Count; i++)
        {
            var name = offMagics[i];
            if (!string.IsNullOrEmpty(name) && name != env.MagicInfoList[i].Name) { env.MagicInfoList[i].Name = name; magics++; }
        }
        foreach (var e in off.GetProperty("maps").EnumerateArray())
        {
            var key = e.GetProperty("Key").GetString();
            var title = e.GetProperty("Name").GetString();
            var info = env.MapInfoList.FirstOrDefault(m => m.FileName == key);
            if (info != null && !string.IsNullOrEmpty(title) && title != info.Title) { info.Title = title; maps++; }
        }
        Console.WriteLine($"overlaid items={items} monsters={monsters} npcs={npcs} quests={quests} magics={magics} maps={maps}");
        if (args.Length > 2)
        {
            Envir.DatabasePath = args[2];
            env.SaveDB();
            Envir.DatabasePath = Path.Combine(".", "Server.MirDB");
            Console.WriteLine($"saved {args[2]}");
        }
        break;
    }

    case "tooltips":
    {
        var path3 = args.Length > 1 ? args[1] : "tooltips.json";
        var doc3 = env.ItemInfoList
            .Where(i => !string.IsNullOrEmpty(i.ToolTip))
            .Select(i => new { i.Index, i.Name, i.ToolTip }).ToArray();
        File.WriteAllText(path3, JsonSerializer.Serialize(doc3, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"wrote {path3}: {doc3.Length} tooltips");
        break;
    }

    case "charquests":
    {
        // charquests <CharacterName> [out.json] — dump a character's quest
        // progress records (Index, EndDateTime raw ticks, task lists)
        if (args.Length < 2) { Console.WriteLine("charquests <CharacterName> [out.json]"); return 1; }
        // characters live in Server.MirADB, loaded by StartNetwork normally.
        // AccountInfo ranks against Envir.Main, so its ranking lists must exist;
        // character buffs need the BuffInfo catalog (populated at server Start).
        for (int i = 0; i < Server.MirEnvir.Envir.Main.RankClass.Length; i++)
            Server.MirEnvir.Envir.Main.RankClass[i] = new List<RankCharacterInfo>();
        // CharacterInfo/QuestProgressInfo resolve Info against Envir.Main —
        // share the Edit envir's loaded lists so saved records aren't orphans
        Server.MirEnvir.Envir.Main.QuestInfoList = env.QuestInfoList;
        foreach (var envir in new[] { env, Server.MirEnvir.Envir.Main })
            foreach (BuffType t in Enum.GetValues(typeof(BuffType)))
                if (envir.BuffInfoList.All(b => b.Type != t))
                    envir.BuffInfoList.Add(new Server.MirDatabase.BuffInfo { Type = t });
        env.LoadAccounts();
        var chr = env.GetCharacterInfo(args[1]);
        if (chr == null) { Console.WriteLine("character not found"); return 1; }
        var list = chr.CurrentQuests.Select(q => new
        {
            q.Index,
            Quest = env.QuestInfoList.FirstOrDefault(e => e.Index == q.Index)?.Name,
            q.StartDateTime,
            q.EndDateTime,
            Completed = q.EndDateTime < DateTime.MaxValue,
            Tasks = q.TaskList,
            Kills = q.KillTaskCount.Select(k => new { k.MonsterID, k.Count, Need = k.Info?.Count }).ToArray(),
            Items = q.ItemTaskCount.Select(i => new { i.ItemID, i.Count, Need = i.Info?.Count }).ToArray(),
        }).ToArray();
        var completedIds = chr.CompletedQuests;
        var json = JsonSerializer.Serialize(new { completedIds, quests = list }, new JsonSerializerOptions { WriteIndented = true });
        if (args.Length > 2) File.WriteAllText(args[2], json); else Console.WriteLine(json);
        Console.WriteLine($"dumped {list.Length} quest records for {args[1]}");
        break;
    }

    case "uncomplete":
    {
        // uncomplete <CharacterName> [outDb] — reset EndDateTime on all current
        // quest records (repairs vacuous auto-completions); run with server stopped
        if (args.Length < 2) { Console.WriteLine("uncomplete <CharacterName> [outDb]"); return 1; }
        foreach (var envir in new[] { env, Server.MirEnvir.Envir.Main })
            foreach (BuffType t in Enum.GetValues(typeof(BuffType)))
                if (envir.BuffInfoList.All(b => b.Type != t))
                    envir.BuffInfoList.Add(new Server.MirDatabase.BuffInfo { Type = t });
        for (int i = 0; i < Server.MirEnvir.Envir.Main.RankClass.Length; i++)
            Server.MirEnvir.Envir.Main.RankClass[i] = new List<RankCharacterInfo>();
        Server.MirEnvir.Envir.Main.QuestInfoList = env.QuestInfoList;
        env.LoadAccounts();
        var chr = env.GetCharacterInfo(args[1]);
        if (chr == null) { Console.WriteLine("character not found"); return 1; }
        int reset = 0;
        foreach (var q in chr.CurrentQuests)
        {
            if (q.EndDateTime < DateTime.MaxValue)
            {
                q.EndDateTime = DateTime.MaxValue;
                reset++;
            }
        }
        Console.WriteLine($"reset {reset} quest records for {args[1]}");
        if (args.Length > 2)
        {
            // characters live in Server.MirADB at runtime — save BOTH stores
            env.SaveAccounts();
            Envir.DatabasePath = args[2];
            env.SaveDB();
            Envir.DatabasePath = Path.Combine(".", "Server.MirDB");
            Console.WriteLine($"saved {args[2]} + Server.MirADB");
        }
        break;
    }

    case "dumpstrings":
    {
        // reflection dump of every string field/property of the main DB lists
        var path4 = args.Length > 1 ? args[1] : "strings_dump.json";
        var root4 = new Dictionary<string, object>();
        void DumpList<T>(string key, System.Collections.Generic.IList<T> list, Func<T, int> idx, Func<T, string> name)
        {
            var items = new List<object>();
            foreach (var e in list)
            {
                var dict = new Dictionary<string, string> { ["Index"] = idx(e).ToString(), ["Name"] = name(e) ?? "" };
                foreach (var f in typeof(T).GetFields())
                    if (f.FieldType == typeof(string))
                        dict["F:" + f.Name] = (string)f.GetValue(e) ?? "";
                foreach (var p in typeof(T).GetProperties())
                    if (p.CanRead && p.PropertyType == typeof(string) && p.GetIndexParameters().Length == 0)
                        dict["P:" + p.Name] = (string)p.GetValue(e) ?? "";
                items.Add(dict);
            }
            root4[key] = items;
        }
        DumpList("items", env.ItemInfoList, i => i.Index, i => i.Name);
        DumpList("monsters", env.MonsterInfoList, i => i.Index, i => i.Name);
        DumpList("npcs", env.NPCInfoList, i => i.Index, i => i.Name);
        DumpList("quests", env.QuestInfoList, i => i.Index, i => i.Name);
        DumpList("magics", env.MagicInfoList, i => 0, i => i.Name);
        var json4 = JsonSerializer.Serialize(root4, new JsonSerializerOptions { WriteIndented = false });
        File.WriteAllText(path4, json4);
        Console.WriteLine($"wrote {path4}");
        break;
    }

    default:
        Console.WriteLine("unknown mode");
        return 1;
}

return 0;
