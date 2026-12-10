using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Server.MirDatabase;
using Server.MirEnvir;

namespace Server.MirLocalization
{
    public sealed class LocalizedQuestData
    {
        public string Name = string.Empty;
        public string Group = string.Empty;
        public string GotoMessage = string.Empty;
        public string KillMessage = string.Empty;
        public string ItemMessage = string.Empty;
        public string FlagMessage = string.Empty;
        public List<string> Description = new List<string>();
        public List<string> TaskDescription = new List<string>();
        public List<string> ReturnDescription = new List<string>();
        public List<string> CompletionDescription = new List<string>();
        public List<string> KillTaskMessages = new List<string>();
        public List<string> ItemTaskMessages = new List<string>();
        public List<string> FlagTaskMessages = new List<string>();
    }

    /// <summary>
    /// Loads per-language server resources (system text + database name/quest overlays)
    /// into isolated read-only tables so every connection can be served in its own
    /// language without mutating the global <see cref="GameLanguage.ServerTextMap"/>.
    /// </summary>
    public sealed class BilingualCatalog
    {
        public static BilingualCatalog Instance { get; } = new BilingualCatalog();

        public const string EnglishLanguage = "English";
        public const string ChineseLanguage = "Chinese";

        private static readonly string[] SupportedLanguages = { EnglishLanguage, ChineseLanguage };
        private static readonly Regex QuotedMessageRegex = new Regex("\"([^\"]*)\"", RegexOptions.Compiled);

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        private string _gameDataPath;
        private bool _initialized;

        // per-language copies of the server text JSON (Text + Enum tables)
        private readonly ConcurrentDictionary<string, Dictionary<string, string>> _textTables = new ConcurrentDictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, Dictionary<string, string>> _enumTables = new ConcurrentDictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        // per-language database name overlays, indexed by template Index
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<int, string>> _mapTitles = new ConcurrentDictionary<string, ConcurrentDictionary<int, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<int, string>> _itemNames = new ConcurrentDictionary<string, ConcurrentDictionary<int, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<int, string>> _itemRawNames = new ConcurrentDictionary<string, ConcurrentDictionary<int, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<int, string>> _monsterNames = new ConcurrentDictionary<string, ConcurrentDictionary<int, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<int, string>> _monsterGameNames = new ConcurrentDictionary<string, ConcurrentDictionary<int, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<int, string>> _npcNames = new ConcurrentDictionary<string, ConcurrentDictionary<int, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<int, string>> _questNames = new ConcurrentDictionary<string, ConcurrentDictionary<int, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<int, LocalizedQuestData>> _questData = new ConcurrentDictionary<string, ConcurrentDictionary<int, LocalizedQuestData>>(StringComparer.OrdinalIgnoreCase);

        // reverse name -> index maps across all loaded languages so alternate-language NPC scripts resolve items/monsters cleanly
        private readonly ConcurrentDictionary<string, int> _itemIndexByName = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, int> _monsterIndexByName = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private BilingualCatalog() { }

        /// <summary>
        /// Loads both supported languages once at server startup. A missing or
        /// unreadable resource for one language is logged and skipped so
        /// single-language setups never crash.
        /// </summary>
        public void Initialize(string gameDataPath)
        {
            if (_initialized) return;
            _initialized = true;
            _gameDataPath = gameDataPath;

            foreach (string language in SupportedLanguages)
            {
                try
                {
                    LoadServerText(language);
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue(new Exception($"BilingualCatalog: failed to load {language} server text ({ex.Message})", ex));
                }

                try
                {
                    LoadDatabaseOverlay(language);
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue(new Exception($"BilingualCatalog: failed to load {language} database overlay ({ex.Message})", ex));
                }
            }

            int Count(string language, ConcurrentDictionary<string, ConcurrentDictionary<int, string>> table) =>
                table.TryGetValue(language, out var entries) ? entries.Count : 0;

            MessageQueue.Instance.Enqueue(string.Format(
                "BilingualCatalog initialized: maps en/zh {0}/{1}, items {2}/{3}, monsters {4}/{5}, npcs {6}/{7}, quests {8}/{9}",
                Count(EnglishLanguage, _mapTitles), Count(ChineseLanguage, _mapTitles),
                Count(EnglishLanguage, _itemNames), Count(ChineseLanguage, _itemNames),
                Count(EnglishLanguage, _monsterNames), Count(ChineseLanguage, _monsterNames),
                Count(EnglishLanguage, _npcNames), Count(ChineseLanguage, _npcNames),
                Count(EnglishLanguage, _questNames), Count(ChineseLanguage, _questNames)));
        }

        public string NormalizeLanguage(string language)
        {
            return string.Equals(language, ChineseLanguage, StringComparison.OrdinalIgnoreCase) ? ChineseLanguage : EnglishLanguage;
        }

        #region Server text

        private void LoadServerText(string language)
        {
            string path = Path.Combine(_gameDataPath, "Text", "Server", language + ".json");
            if (!File.Exists(path)) return;

            TextMap map = JsonSerializer.Deserialize<TextMap>(File.ReadAllText(path), JsonOptions);
            if (map == null) return;

            if (map.Text != null)
                _textTables[language] = new Dictionary<string, string>(map.Text, StringComparer.OrdinalIgnoreCase);

            if (map.Enum != null)
                _enumTables[language] = new Dictionary<string, string>(map.Enum, StringComparer.OrdinalIgnoreCase);
        }

        public string FormatServerText(string language, ServerTextKeys key, params object[] args)
        {
            string template = GetServerTemplate(language, key.ToString());

            if (template == null)
                template = GameLanguage.ServerTextMap.GetLocalization(key); // active-language global fallback

            return args != null && args.Length > 0 ? string.Format(template, args) : template;
        }

        private string GetServerTemplate(string language, string key)
        {
            language = NormalizeLanguage(language);

            if (_textTables.TryGetValue(language, out Dictionary<string, string> table) && table.TryGetValue(key, out string value))
                return value;

            if (!string.Equals(language, EnglishLanguage, StringComparison.OrdinalIgnoreCase) &&
                _textTables.TryGetValue(EnglishLanguage, out Dictionary<string, string> englishTable) &&
                englishTable.TryGetValue(key, out string englishValue))
                return englishValue;

            return null;
        }

        #endregion

        #region Database name overlays

        /// <summary>
        /// Reads names/titles of MapInfo, ItemInfo, MonsterInfo, NPCInfo and
        /// QuestInfo from a language-specific Server.MirDB into read-only
        /// Index-keyed dictionaries. The stream is not fully consumed and no
        /// global Envir state is mutated (LoadVersion is saved/restored).
        /// </summary>
        private void LoadDatabaseOverlay(string language)
        {
            string dbPath = Path.Combine(_gameDataPath, "Server", language, "Server.MirDB");
            if (!File.Exists(dbPath)) return;

            var maps = new ConcurrentDictionary<int, string>();
            var items = new ConcurrentDictionary<int, string>();
            var itemRawNames = new ConcurrentDictionary<int, string>();
            var monsters = new ConcurrentDictionary<int, string>();
            var monsterGameNames = new ConcurrentDictionary<int, string>();
            var npcs = new ConcurrentDictionary<int, string>();
            var quests = new ConcurrentDictionary<int, string>();
            var questData = new ConcurrentDictionary<int, LocalizedQuestData>();

            string questRoot = Path.Combine(_gameDataPath, "Server", language, "Envir", "Quests");

            int savedVersion = Envir.LoadVersion;
            int savedCustomVersion = Envir.LoadCustomVersion;

            try
            {
                using FileStream stream = File.OpenRead(dbPath);
                using BinaryReader reader = new BinaryReader(stream);

                int version = reader.ReadInt32();
                int customVersion = reader.ReadInt32();

                if (version < Envir.MinVersion || version > Envir.Version) return;

                Envir.LoadVersion = version;
                Envir.LoadCustomVersion = customVersion;

                // index counters (not needed for the name overlay)
                reader.ReadInt32(); // MapIndex
                reader.ReadInt32(); // ItemIndex
                reader.ReadInt32(); // MonsterIndex
                reader.ReadInt32(); // NPCIndex
                reader.ReadInt32(); // QuestIndex
                if (version >= 63) reader.ReadInt32(); // GameshopIndex
                if (version >= 66) reader.ReadInt32(); // ConquestIndex
                if (version >= 68) reader.ReadInt32(); // RespawnIndex

                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    MapInfo info = new MapInfo(reader);
                    maps[info.Index] = info.Title ?? string.Empty;
                }

                count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    ItemInfo info = new ItemInfo(reader, version, customVersion);
                    string rawName = info.Name ?? string.Empty;
                    items[info.Index] = info.FriendlyName ?? rawName;
                    itemRawNames[info.Index] = rawName;
                    if (!string.IsNullOrWhiteSpace(rawName))
                        _itemIndexByName.TryAdd(rawName.Replace(" ", string.Empty), info.Index);
                }

                count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    MonsterInfo info = new MonsterInfo(reader);
                    string rawName = info.Name ?? string.Empty;
                    monsters[info.Index] = rawName;
                    monsterGameNames[info.Index] = info.GameName ?? rawName;
                    if (!string.IsNullOrWhiteSpace(rawName))
                    {
                        _monsterIndexByName.TryAdd(rawName, info.Index);
                        _monsterIndexByName.TryAdd(rawName.Replace(" ", string.Empty), info.Index);
                    }
                }

                count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    NPCInfo info = new NPCInfo(reader);
                    npcs[info.Index] = info.Name ?? string.Empty;
                }

                count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    // Read QuestInfo binary record directly so we never touch Settings.QuestPath
                    int qIndex = reader.ReadInt32();
                    string qName = reader.ReadString() ?? string.Empty;
                    string qGroup = reader.ReadString() ?? string.Empty;
                    string qFileName = reader.ReadString() ?? string.Empty;
                    reader.ReadInt32(); // RequiredMinLevel
                    reader.ReadInt32(); // RequiredMaxLevel
                    reader.ReadInt32(); // RequiredQuest
                    reader.ReadByte();  // RequiredClass
                    reader.ReadByte();  // Type
                    string qGotoMessage = reader.ReadString() ?? string.Empty;
                    string qKillMessage = reader.ReadString() ?? string.Empty;
                    string qItemMessage = reader.ReadString() ?? string.Empty;
                    string qFlagMessage = reader.ReadString() ?? string.Empty;
                    if (version > 90)
                        reader.ReadInt32(); // TimeLimitInSeconds

                    quests[qIndex] = qName;

                    var lqd = new LocalizedQuestData
                    {
                        Name = qName,
                        Group = qGroup,
                        GotoMessage = qGotoMessage,
                        KillMessage = qKillMessage,
                        ItemMessage = qItemMessage,
                        FlagMessage = qFlagMessage,
                    };

                    if (!string.IsNullOrWhiteSpace(qFileName) && Directory.Exists(questRoot))
                    {
                        string questPath = Path.Combine(questRoot, qFileName.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar) + ".txt");
                        if (File.Exists(questPath))
                            ParseLocalizedQuestFile(questPath, lqd);
                    }

                    questData[qIndex] = lqd;
                }

                // remaining sections (Dragon, Magics, GameShop, Conquests, ...) are not needed
            }
            finally
            {
                Envir.LoadVersion = savedVersion;
                Envir.LoadCustomVersion = savedCustomVersion;

                _mapTitles[language] = maps;
                _itemNames[language] = items;
                _itemRawNames[language] = itemRawNames;
                _monsterNames[language] = monsters;
                _monsterGameNames[language] = monsterGameNames;
                _npcNames[language] = npcs;
                _questNames[language] = quests;
                _questData[language] = questData;
            }
        }

        private static void ParseLocalizedQuestFile(string questPath, LocalizedQuestData target)
        {
            string[] lines = File.ReadAllLines(questPath);
            string currentSection = string.Empty;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrEmpty(line)) continue;

                string trimmedUpper = line.Trim().ToUpperInvariant();
                if (trimmedUpper.StartsWith("["))
                {
                    currentSection = trimmedUpper;
                    continue;
                }

                if (line.StartsWith("//"))
                {
                    currentSection = string.Empty;
                    continue;
                }

                switch (currentSection)
                {
                    case "[@DESCRIPTION]":
                        target.Description.Add(line);
                        break;
                    case "[@TASKDESCRIPTION]":
                        target.TaskDescription.Add(line);
                        break;
                    case "[@RETURNDESCRIPTION]":
                        target.ReturnDescription.Add(line);
                        break;
                    case "[@COMPLETION]":
                        target.CompletionDescription.Add(line);
                        break;
                    case "[@KILLTASKS]":
                        target.KillTaskMessages.Add(ExtractQuotedMessage(line));
                        break;
                    case "[@ITEMTASKS]":
                        target.ItemTaskMessages.Add(ExtractQuotedMessage(line));
                        break;
                    case "[@FLAGTASKS]":
                        target.FlagTaskMessages.Add(ExtractQuotedMessage(line));
                        break;
                }
            }
        }

        private static string ExtractQuotedMessage(string line)
        {
            var match = QuotedMessageRegex.Match(line);
            return match.Success && match.Groups[1].Captures.Count > 0 ? match.Groups[1].Captures[0].Value : string.Empty;
        }

        public string GetMapTitle(string language, int mapIndex, string fallback) => Lookup(_mapTitles, language, mapIndex, fallback);

        public string GetItemName(string language, int itemIndex, string fallback) => Lookup(_itemNames, language, itemIndex, fallback);

        public string GetItemRawName(string language, int itemIndex, string fallback) => Lookup(_itemRawNames, language, itemIndex, fallback);

        public string GetMonsterName(string language, int monsterIndex, string fallback) => Lookup(_monsterNames, language, monsterIndex, fallback);

        public string GetMonsterGameName(string language, int monsterIndex, string fallback) => Lookup(_monsterGameNames, language, monsterIndex, fallback);

        public string GetNpcName(string language, int npcIndex, string fallback) => Lookup(_npcNames, language, npcIndex, fallback);

        public string GetQuestName(string language, int questIndex, string fallback) => Lookup(_questNames, language, questIndex, fallback);

        public LocalizedQuestData GetQuestData(string language, int questIndex)
        {
            language = NormalizeLanguage(language);
            if (_questData.TryGetValue(language, out var table) && table.TryGetValue(questIndex, out var data))
                return data;
            return null;
        }

        public bool TryGetItemIndexByAnyName(string name, out int index)
        {
            index = 0;
            if (string.IsNullOrWhiteSpace(name)) return false;
            return _itemIndexByName.TryGetValue(name.Replace(" ", string.Empty), out index);
        }

        public bool TryGetMonsterIndexByAnyName(string name, out int index)
        {
            index = 0;
            if (string.IsNullOrWhiteSpace(name)) return false;
            return _monsterIndexByName.TryGetValue(name, out index) ||
                   _monsterIndexByName.TryGetValue(name.Replace(" ", string.Empty), out index);
        }

        private static string Lookup(ConcurrentDictionary<string, ConcurrentDictionary<int, string>> tables, string language, int index, string fallback)
        {
            language = BilingualCatalog.Instance.NormalizeLanguage(language);

            if (tables.TryGetValue(language, out ConcurrentDictionary<int, string> table) &&
                table.TryGetValue(index, out string value) &&
                !string.IsNullOrWhiteSpace(value))
                return value;

            return fallback ?? string.Empty;
        }

        #endregion

        #region Localized NPC scripts

        public string GetNpcRootPath(string language)
        {
            if (string.IsNullOrEmpty(_gameDataPath)) return null;
            return Path.Combine(_gameDataPath, "Server", NormalizeLanguage(language), "Envir", "NPCs");
        }

        public string GetEnvirRootPath(string language)
        {
            if (string.IsNullOrEmpty(_gameDataPath)) return null;
            return Path.Combine(_gameDataPath, "Server", NormalizeLanguage(language), "Envir");
        }

        /// <summary>
        /// Resolves the script file for <paramref name="language"/>: returns
        /// GameData/Server/&lt;language&gt;/Envir/NPCs/&lt;relativeScriptFile&gt; when that file
        /// exists, otherwise the caller-supplied default (active-language) path.
        /// </summary>
        public string ResolveNpcScriptPath(string language, string relativeScriptFile, string defaultEnvirPath)
        {
            if (string.IsNullOrWhiteSpace(relativeScriptFile)) return defaultEnvirPath;
            if (_gameDataPath == null) return defaultEnvirPath;

            language = NormalizeLanguage(language);

            string normalized = relativeScriptFile.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            string candidate = Path.Combine(_gameDataPath, "Server", language, "Envir", "NPCs", normalized);

            try
            {
                if (!File.Exists(candidate)) return defaultEnvirPath;

                if (!string.IsNullOrEmpty(defaultEnvirPath) &&
                    string.Equals(Path.GetFullPath(candidate), Path.GetFullPath(defaultEnvirPath), StringComparison.OrdinalIgnoreCase))
                    return defaultEnvirPath;

                return candidate;
            }
            catch (Exception)
            {
                return defaultEnvirPath;
            }
        }

        #endregion
    }
}
