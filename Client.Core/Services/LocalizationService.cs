using System.Text.Json;

namespace Client.Core.Services;

/// <summary>
/// Client-side localization: loads <c>&lt;Language&gt;.json</c> files (format
/// <c>{ "Text": { key: value }, "Enum": { key: value } }</c>) from a directory,
/// supports live language switching with a change event plus optional server
/// sync callback, and exposes safe, fallback-chained string lookups. Also ships
/// built-in English/Chinese dictionaries for UI-only keys that are not part of
/// the game data files.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    private const string EnglishLanguage = "English";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, Dictionary<string, string>> _languages = new(StringComparer.OrdinalIgnoreCase);
    private string _currentLanguage = EnglishLanguage;

    public string CurrentLanguage => _currentLanguage;

    public IReadOnlyList<string> AvailableLanguages => _languages.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();

    public event Action<string>? LanguageChanged;

    /// <summary>Optional callback fired on <c>SetLanguage(..., notifyServer: true)</c> so the session can tell the server.</summary>
    public Action<string>? OnServerSyncRequested { get; set; }

    public void LoadFromDirectory(string clientTextDirectory)
    {
        _languages.Clear();

        if (!string.IsNullOrWhiteSpace(clientTextDirectory) && Directory.Exists(clientTextDirectory))
        {
            foreach (string file in Directory.EnumerateFiles(clientTextDirectory, "*.json"))
            {
                try
                {
                    var data = JsonSerializer.Deserialize<LanguageFileData>(File.ReadAllText(file), JsonOptions);
                    if (data?.Text is not { Count: > 0 })
                        continue;

                    var map = new Dictionary<string, string>(data.Text, StringComparer.Ordinal);
                    if (data.Enum is not null)
                    {
                        foreach (var pair in data.Enum)
                            map.TryAdd(pair.Key, pair.Value);
                    }
                    _languages[Path.GetFileNameWithoutExtension(file)] = map;
                }
                catch (Exception)
                {
                    // Malformed or unreadable language file — skip it rather than break startup.
                }
            }
        }

        if (_languages.Count == 0)
            return;
        if (!_languages.ContainsKey(_currentLanguage))
            _currentLanguage = _languages.ContainsKey(EnglishLanguage) ? EnglishLanguage : _languages.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
    }

    public bool SetLanguage(string language, bool notifyServer = true)
    {
        if (string.IsNullOrWhiteSpace(language))
            return false;
        if (_languages.Count > 0 && !_languages.ContainsKey(language))
            return false;

        _currentLanguage = GetCanonicalName(language);
        LanguageChanged?.Invoke(_currentLanguage);
        if (notifyServer)
            OnServerSyncRequested?.Invoke(_currentLanguage);
        return true;
    }

    /// <summary>Looks up a game text key in the active language, then English, then falls back to the key name; formats safely.</summary>
    public string T(ClientTextKeys key, params object[] args)
    {
        string text = Lookup(key.ToString()) ?? key.ToString();
        if (args is { Length: > 0 })
        {
            try
            {
                text = string.Format(text, args);
            }
            catch (FormatException)
            {
                // Bad format string in data — never crash the UI over it.
            }
        }
        return text;
    }

    /// <summary>Looks up a UI-only key: loaded files first, then the built-in UI dictionaries, then the caller's fallback.</summary>
    public string T(string key, string? fallback = null)
    {
        if (string.IsNullOrEmpty(key))
            return fallback ?? string.Empty;

        string? loaded = Lookup(key);
        if (loaded is not null)
            return loaded;

        if (BuiltInUiStrings.TryGetValue(_currentLanguage, out var activeBuiltIn) && activeBuiltIn.TryGetValue(key, out var value))
            return value;
        if (BuiltInUiStrings.TryGetValue(EnglishLanguage, out var englishBuiltIn) && englishBuiltIn.TryGetValue(key, out value))
            return value;

        return fallback ?? key;
    }

    private string? Lookup(string key)
    {
        if (_languages.TryGetValue(_currentLanguage, out var active) && active.TryGetValue(key, out var value))
            return value;
        if (!string.Equals(_currentLanguage, EnglishLanguage, StringComparison.OrdinalIgnoreCase) &&
            _languages.TryGetValue(EnglishLanguage, out var english) && english.TryGetValue(key, out value))
            return value;
        return null;
    }

    private string GetCanonicalName(string language)
    {
        foreach (string name in _languages.Keys)
        {
            if (string.Equals(name, language, StringComparison.OrdinalIgnoreCase))
                return name;
        }
        return language;
    }

    private sealed class LanguageFileData
    {
        public Dictionary<string, string>? Text { get; set; }
        public Dictionary<string, string>? Enum { get; set; }
    }

    private static readonly Dictionary<string, Dictionary<string, string>> BuiltInUiStrings = new(StringComparer.OrdinalIgnoreCase)
    {
        [EnglishLanguage] = new Dictionary<string, string>
        {
            // ---- Shared chrome -------------------------------------------------
            ["Menu.Open"] = "Menu",
            ["Menu.Close"] = "Close",
            ["Menu.Map"] = "Map",
            ["Menu.Inventory"] = "Inventory",
            ["Menu.Skills"] = "Skills",
            ["Menu.Quests"] = "Quests",
            ["Menu.Mail"] = "Mail",
            ["Menu.Group"] = "Group",
            ["Menu.Guild"] = "Guild",
            ["Menu.Settings"] = "Settings",
            ["Menu.Exit"] = "Exit",
            ["Target.Tab.Monsters"] = "Monsters",
            ["Target.Tab.Players"] = "Players",
            ["Target.Lock"] = "Lock",
            ["Target.Unlock"] = "Unlock",
            ["Target.Locked"] = "Locked",
            ["Target.None"] = "No targets nearby",
            ["Target.Next"] = "Next Target",
            ["AutoPath.Start"] = "Auto Path",
            ["AutoPath.Stop"] = "Stop",
            ["AutoPath.Cancel"] = "Cancel",
            ["AutoPath.NoRoute"] = "No route available.",
            ["AutoPath.Navigating"] = "Navigating to {0}",
            ["AutoPath.Walking"] = "Walking…",
            ["AutoPath.Hunting"] = "Hunting {0}",
            ["AutoPath.Talking"] = "Talking to {0}",
            ["AutoPath.Completed"] = "Arrived.",
            ["AutoPath.Blocked"] = "Path blocked.",
            ["Language.Switch"] = "Language",
            ["Language.English"] = "English",
            ["Language.Chinese"] = "中文",
            ["Profile.Switch"] = "Display Mode",
            ["Profile.Desktop"] = "Desktop",
            ["Profile.Mobile"] = "Mobile",
            ["Profile.PreviewDesktop"] = "UI preview: Desktop",
            ["Profile.PreviewMobile"] = "UI preview: Mobile",

            // ---- Session stages -------------------------------------------------
            ["ui.stage.offline"] = "Offline",
            ["ui.stage.connecting"] = "Connecting",
            ["ui.stage.login"] = "Login",
            ["ui.stage.select"] = "Select",
            ["ui.stage.ingame"] = "In Game",
            ["ui.status.version_ok"] = "Ready to sign in.",
            ["ui.status.login_ok"] = "Login successful.",

            // ---- Common ----------------------------------------------------------
            ["ui.common.confirm"] = "Confirm",
            ["ui.common.cancel"] = "Cancel",

            // ---- Login -------------------------------------------------------------
            ["ui.login.title"] = "CRYSTAL · LEGEND OF MIR 2",
            ["ui.login.subtitle"] = "Forge your legend in the world of Mir",
            ["ui.login.tab_signin"] = "Sign In",
            ["ui.login.tab_register"] = "Register",
            ["ui.login.account"] = "Account",
            ["ui.login.password"] = "Password",
            ["ui.login.enter"] = "Enter World",
            ["ui.login.reg_account"] = "New account",
            ["ui.login.reg_password"] = "Password",
            ["ui.login.reg_email"] = "Email (optional)",
            ["ui.login.create_account"] = "Create Account",
            ["ui.login.missing"] = "Enter account and password",
            ["ui.login.reg_missing"] = "Account and password need 3+ characters",
            ["ui.login.preview_desktop"] = "Preview · Desktop",
            ["ui.login.preview_mobile"] = "Preview · Mobile",
            ["ui.login.lang_toggle"] = "Lang: EN",
            ["ui.login.connected"] = "Connected",
            ["ui.login.connecting"] = "Connecting...",

            // ---- Character select ---------------------------------------------------
            ["ui.select.title"] = "Select Hero",
            ["ui.select.enter_world"] = "Enter World",
            ["ui.select.create"] = "Create",
            ["ui.select.delete"] = "Delete",
            ["ui.select.disconnect"] = "Sign Out",
            ["ui.select.selected"] = "Selected",
            ["ui.select.none_selected"] = "Select a character first",
            ["ui.select.empty_slot"] = "Empty",
            ["ui.select.create_title"] = "Create Character",
            ["ui.select.name_placeholder"] = "Character name",
            ["ui.select.name_too_short"] = "Name needs 2+ characters",
            ["ui.select.delete_title"] = "Delete Character",
            ["ui.select.delete_message"] = "Delete '{0}'? This cannot be undone.",
            ["ui.select.delete_ok"] = "Delete",
            ["ui.select.showcase_hint"] = "Select a hero to view details",
            ["ui.select.lore"] = "The world of Mir awaits its hero.",

            // ---- Classes / genders ---------------------------------------------------
            ["ui.class.warrior"] = "Warrior",
            ["ui.class.wizard"] = "Wizard",
            ["ui.class.taoist"] = "Taoist",
            ["ui.class.assassin"] = "Assassin",
            ["ui.class.archer"] = "Archer",
            ["ui.gender.male"] = "Male",
            ["ui.gender.female"] = "Female",

            // ---- HUD: crest / buttons ----------------------------------------------
            ["ui.hud.cancel"] = "Cancel",
            ["ui.hud.stop"] = "Stop",
            ["ui.hud.autopilot"] = "Auto-pathing",
            ["ui.hud.quests"] = "Quests",
            ["ui.hud.tracking"] = "Tracking",
            ["ui.hud.no_quests"] = "No active quests",
            ["ui.hud.attack"] = "ATK",
            ["ui.hud.potion"] = "HP",
            ["ui.hud.hp"] = "HP",
            ["ui.hud.mp"] = "MP",
            ["ui.hud.chat_placeholder"] = "Say something…",
            ["ui.hud.send"] = "Send",
            ["ui.hud.chat"] = "Chat",
            ["ui.hud.no_potion"] = "No potion in belt",
            ["ui.hud.map"] = "Map",
            ["ui.hud.target"] = "Target",
            ["ui.hud.menu"] = "Menu",

            // ---- HUD: menu row --------------------------------------------------------
            ["ui.menu.bag"] = "Bag",
            ["ui.menu.char"] = "Hero",
            ["ui.menu.skills"] = "Skills",
            ["ui.menu.quests"] = "Quests",
            ["ui.menu.map"] = "Map",
            ["ui.menu.social"] = "Social",
            ["ui.menu.market"] = "Market",
            ["ui.menu.options"] = "Menu",
            ["ui.menu.lang"] = "Lang",

            // ---- Target selector --------------------------------------------------------
            ["ui.target.tab_monster"] = "Mobs",
            ["ui.target.tab_player"] = "Players",
            ["ui.target.lock"] = "Lock",
            ["ui.target.locked"] = "Locked",
            ["ui.target.none_to_lock"] = "No nearby target to lock",
            ["ui.target.empty"] = "No targets nearby",

            // ---- Chat channels ------------------------------------------------------------
            ["ui.chat.all"] = "All",
            ["ui.chat.say"] = "Say",
            ["ui.chat.shout"] = "Shout",
            ["ui.chat.group"] = "Grp",
            ["ui.chat.guild"] = "Guild",
            ["ui.chat.whisper"] = "Prv",
            ["ui.chat.system"] = "Sys",

            // ---- Attack modes ---------------------------------------------------------------
            ["ui.mode.peace"] = "Peace",
            ["ui.mode.group"] = "Group",
            ["ui.mode.guild"] = "Guild",
            ["ui.mode.enemy"] = "Enemy",
            ["ui.mode.karma"] = "Karma",
            ["ui.mode.all"] = "All",

            // ---- Dialogs ----------------------------------------------------------------------
            ["ui.dialog.inventory"] = "Inventory",
            ["ui.dialog.character"] = "Character",
            ["ui.dialog.skills"] = "Skills",
            ["ui.dialog.npc"] = "NPC",
            ["ui.dialog.quests"] = "Quests",
            ["ui.dialog.bigmap"] = "World Map",
            ["ui.dialog.social"] = "Social",
            ["ui.dialog.market"] = "Market & Trade",
            ["ui.dialog.options"] = "Options",

            // ---- Items ---------------------------------------------------------------------------
            ["ui.item.use"] = "Use",
            ["ui.item.equip"] = "Equip",
            ["ui.item.drop"] = "Drop",
            ["ui.item.none_selected"] = "No item",
            ["ui.item.gold"] = "Gold",
            ["ui.item.credit"] = "Credit",

            // ---- Stats -----------------------------------------------------------------------------
            ["ui.stat.level"] = "Level",
            ["ui.stat.hp"] = "HP",
            ["ui.stat.mp"] = "MP",
            ["ui.stat.dc"] = "DC",
            ["ui.stat.mc"] = "MC",
            ["ui.stat.sc"] = "SC",
            ["ui.stat.ac"] = "AC",
            ["ui.stat.mac"] = "MAC",
            ["ui.stat.exp"] = "Exp",
            ["ui.stat.attack_mode"] = "Attack Mode",

            // ---- NPC / big map -----------------------------------------------------------------------
            ["ui.npc.goods"] = "Goods",
            ["ui.npc.storage"] = "Storage",
            ["ui.npc.buy"] = "Buy",
            ["ui.bigmap.npcs"] = "NPCs — Auto-Walk",
            ["ui.bigmap.portals"] = "Portals — Auto-Walk",
            ["ui.bigmap.maps"] = "World Maps",
            ["ui.bigmap.go"] = "Go",
            ["ui.bigmap.route_started"] = "Auto-walk: {0}",
            ["ui.bigmap.route_failed"] = "No route found",

            // ---- Quests ---------------------------------------------------------------------------------
            ["ui.quest.auto_go"] = "Auto-Go",
            ["ui.quest.auto_started"] = "Auto-quest started",
            ["ui.quest.auto_failed"] = "Auto-quest unavailable",
            ["ui.quest.generic"] = "Quest",

            // ---- Social ------------------------------------------------------------------------------------
            ["ui.social.group"] = "Group",
            ["ui.social.guild"] = "Guild",
            ["ui.social.friends"] = "Friends",
            ["ui.social.mail"] = "Mail",
            ["ui.social.no_guild"] = "No guild",
            ["ui.social.guild_level"] = "Level",
            ["ui.social.members"] = "members",

            // ---- Market -------------------------------------------------------------------------------------
            ["ui.market.refresh"] = "Refresh",
            ["ui.market.hint"] = "TrustMerchant",
            ["ui.market.refreshed"] = "Market refresh requested",
            ["ui.market.buy_sent"] = "Purchase request sent",
            ["ui.market.trade_with"] = "Trade",
            ["ui.market.my_gold"] = "My gold",
            ["ui.market.partner_gold"] = "Partner gold",
            ["ui.market.locked"] = "Locked",

            // ---- Options / profile / theme ---------------------------------------------------------------------
            ["ui.options.language"] = "Language",
            ["ui.options.profile"] = "UI Profile",
            ["ui.options.zoom"] = "World Zoom",
            ["ui.options.reload_theme"] = "Reload Theme",
            ["ui.options.logout"] = "Log Out",
            ["ui.profile.desktop"] = "Desktop",
            ["ui.profile.mobile"] = "Mobile",
            ["ui.theme.reloaded"] = "Theme reloaded",

            // ---- Death / revive rescue overlay ------------------------------------------------------------------
            ["ui.death.title"] = "You Have Fallen",
            ["ui.death.subtitle"] = "Return to the nearest safe zone to restore your HP and MP.",
            ["ui.death.town_revive"] = "Revive in Town",
            ["ui.death.back_select"] = "Character Select",

            // ---- Polished screen & dialog copy ------------------------------------------------------------------
            ["ui.select.empty_cta"] = "+ Create New Hero",
            ["ui.select.lore_warrior"] = "Vanguard of steel and fury — unmatched blade power and iron resilience.",
            ["ui.select.lore_wizard"] = "Master of fire, frost, and lightning — commands devastating arcane storms.",
            ["ui.select.lore_taoist"] = "Keeper of spirit arts — heals allies, weakens foes, and summons guardians.",
            ["ui.select.lore_assassin"] = "Shadow striker — swift dual-blade bursts and lethal stealth ambushes.",
            ["ui.select.lore_archer"] = "Eagle-eyed marksman — rapid volleys and traps from afar.",
            ["ui.inventory.belt"] = "Quick Belt",
            ["ui.inventory.tap_hint"] = "Select an item to inspect, use, or equip.",
            ["ui.skills.empty"] = "No skills learned yet. Visit a trainer or read skill books.",
            ["ui.skills.cast"] = "Cast",
            ["ui.quests.empty"] = "No active quests. Speak with village elders and guards.",
            ["ui.social.empty_group"] = "You are not currently in a group.",
            ["ui.social.empty_friends"] = "Your friend list is empty.",
            ["ui.social.empty_mail"] = "No mail in your inbox.",
            ["ui.market.empty"] = "No market listings yet. Click Refresh to check TrustMerchant.",
            ["ui.bigmap.tab_npcs"] = "NPCs",
            ["ui.bigmap.tab_portals"] = "Portals",
            ["ui.bigmap.tab_maps"] = "Maps",
            ["ui.bigmap.empty"] = "No waypoints on this map.",
            ["ui.stat.accuracy"] = "Accuracy",
            ["ui.stat.agility"] = "Agility",
            ["ui.stat.weight"] = "Bag Wt",
            ["ui.equip.0"] = "Wpn",
            ["ui.equip.1"] = "Arm",
            ["ui.equip.2"] = "Helm",
            ["ui.equip.3"] = "Torch",
            ["ui.equip.4"] = "Neck",
            ["ui.equip.5"] = "Brac L",
            ["ui.equip.6"] = "Brac R",
            ["ui.equip.7"] = "Ring L",
            ["ui.equip.8"] = "Ring R",
            ["ui.equip.9"] = "Amulet",
            ["ui.equip.10"] = "Belt",
            ["ui.equip.11"] = "Boots",
            ["ui.equip.12"] = "Stone",
            ["ui.equip.13"] = "Mount",
        },
        ["Chinese"] = new Dictionary<string, string>
        {
            ["Menu.Open"] = "菜单",
            ["Menu.Close"] = "关闭",
            ["Menu.Map"] = "地图",
            ["Menu.Inventory"] = "背包",
            ["Menu.Skills"] = "技能",
            ["Menu.Quests"] = "任务",
            ["Menu.Mail"] = "邮件",
            ["Menu.Group"] = "组队",
            ["Menu.Guild"] = "行会",
            ["Menu.Settings"] = "设置",
            ["Menu.Exit"] = "退出",
            ["Target.Tab.Monsters"] = "怪物",
            ["Target.Tab.Players"] = "玩家",
            ["Target.Lock"] = "锁定",
            ["Target.Unlock"] = "解锁",
            ["Target.Locked"] = "已锁定",
            ["Target.None"] = "附近没有目标",
            ["Target.Next"] = "下一个目标",
            ["AutoPath.Start"] = "自动寻路",
            ["AutoPath.Stop"] = "停止",
            ["AutoPath.Cancel"] = "取消",
            ["AutoPath.NoRoute"] = "没有可用路线。",
            ["AutoPath.Navigating"] = "前往 {0}",
            ["AutoPath.Walking"] = "行走中…",
            ["AutoPath.Hunting"] = "正在猎杀 {0}",
            ["AutoPath.Talking"] = "正在与 {0} 对话",
            ["AutoPath.Completed"] = "已到达。",
            ["AutoPath.Blocked"] = "路线受阻。",
            ["Language.Switch"] = "语言",
            ["Language.English"] = "English",
            ["Language.Chinese"] = "中文",
            ["Profile.Switch"] = "显示模式",
            ["Profile.Desktop"] = "桌面",
            ["Profile.Mobile"] = "移动",
            ["Profile.PreviewDesktop"] = "界面预览: 桌面模式",
            ["Profile.PreviewMobile"] = "界面预览: 手机模式",

            // ---- Session stages -------------------------------------------------
            ["ui.stage.offline"] = "离线",
            ["ui.stage.connecting"] = "连接中",
            ["ui.stage.login"] = "登录",
            ["ui.stage.select"] = "选人",
            ["ui.stage.ingame"] = "游戏中",
            ["ui.status.version_ok"] = "已连接服务器，请登录",
            ["ui.status.login_ok"] = "登录成功",

            // ---- Common ----------------------------------------------------------
            ["ui.common.confirm"] = "确认",
            ["ui.common.cancel"] = "取消",

            // ---- Login -------------------------------------------------------------
            ["ui.login.title"] = "热血传奇 · Crystal",
            ["ui.login.subtitle"] = "在玛法大陆铸就你的传奇",
            ["ui.login.tab_signin"] = "登录",
            ["ui.login.tab_register"] = "注册",
            ["ui.login.account"] = "账号",
            ["ui.login.password"] = "密码",
            ["ui.login.enter"] = "进入游戏",
            ["ui.login.reg_account"] = "新账号",
            ["ui.login.reg_password"] = "密码",
            ["ui.login.reg_email"] = "邮箱（可选）",
            ["ui.login.create_account"] = "创建账号",
            ["ui.login.missing"] = "请输入账号和密码",
            ["ui.login.reg_missing"] = "账号和密码至少 3 个字符",
            ["ui.login.preview_desktop"] = "预览 · 桌面模式",
            ["ui.login.preview_mobile"] = "预览 · 手机模式",
            ["ui.login.lang_toggle"] = "语言: 中文",
            ["ui.login.connected"] = "已连接服务器",
            ["ui.login.connecting"] = "连接中...",

            // ---- Character select ---------------------------------------------------
            ["ui.select.title"] = "选择角色",
            ["ui.select.enter_world"] = "进入游戏",
            ["ui.select.create"] = "创建角色",
            ["ui.select.delete"] = "删除角色",
            ["ui.select.disconnect"] = "返回登录",
            ["ui.select.selected"] = "已选择",
            ["ui.select.none_selected"] = "请先选择一个角色",
            ["ui.select.empty_slot"] = "空位",
            ["ui.select.create_title"] = "创建角色",
            ["ui.select.name_placeholder"] = "角色名称",
            ["ui.select.name_too_short"] = "名称至少 2 个字符",
            ["ui.select.delete_title"] = "删除角色",
            ["ui.select.delete_message"] = "确定删除「{0}」吗？此操作无法撤销。",
            ["ui.select.delete_ok"] = "删除",
            ["ui.select.showcase_hint"] = "选择一位英雄查看详情",
            ["ui.select.lore"] = "玛法大陆，静待英雄降临。",

            // ---- Classes / genders ---------------------------------------------------
            ["ui.class.warrior"] = "战士",
            ["ui.class.wizard"] = "法师",
            ["ui.class.taoist"] = "道士",
            ["ui.class.assassin"] = "刺客",
            ["ui.class.archer"] = "弓箭手",
            ["ui.gender.male"] = "男",
            ["ui.gender.female"] = "女",

            // ---- HUD: crest / buttons ----------------------------------------------
            ["ui.hud.cancel"] = "取消",
            ["ui.hud.stop"] = "取消寻路",
            ["ui.hud.autopilot"] = "寻路中...",
            ["ui.hud.quests"] = "任务",
            ["ui.hud.tracking"] = "追踪任务",
            ["ui.hud.no_quests"] = "暂无任务",
            ["ui.hud.attack"] = "攻击",
            ["ui.hud.potion"] = "吃药",
            ["ui.hud.hp"] = "生命",
            ["ui.hud.mp"] = "魔法",
            ["ui.hud.chat_placeholder"] = "输入聊天…",
            ["ui.hud.send"] = "发送",
            ["ui.hud.chat"] = "聊天",
            ["ui.hud.no_potion"] = "腰带没有药水",
            ["ui.hud.map"] = "地图",
            ["ui.hud.target"] = "目标",
            ["ui.hud.menu"] = "菜单",

            // ---- HUD: menu row --------------------------------------------------------
            ["ui.menu.bag"] = "背包",
            ["ui.menu.char"] = "角色",
            ["ui.menu.skills"] = "技能",
            ["ui.menu.quests"] = "任务",
            ["ui.menu.map"] = "地图",
            ["ui.menu.social"] = "社交",
            ["ui.menu.market"] = "寄售",
            ["ui.menu.options"] = "设置",
            ["ui.menu.lang"] = "语言",

            // ---- Target selector --------------------------------------------------------
            ["ui.target.tab_monster"] = "怪物",
            ["ui.target.tab_player"] = "玩家",
            ["ui.target.lock"] = "锁定",
            ["ui.target.locked"] = "已锁",
            ["ui.target.none_to_lock"] = "附近没有可锁定的目标",
            ["ui.target.empty"] = "附近没有目标",

            // ---- Chat channels ------------------------------------------------------------
            ["ui.chat.all"] = "全部",
            ["ui.chat.say"] = "普通",
            ["ui.chat.shout"] = "喊话",
            ["ui.chat.group"] = "组队",
            ["ui.chat.guild"] = "行会",
            ["ui.chat.whisper"] = "私聊",
            ["ui.chat.system"] = "系统",

            // ---- Attack modes ---------------------------------------------------------------
            ["ui.mode.peace"] = "和平",
            ["ui.mode.group"] = "编组",
            ["ui.mode.guild"] = "行会",
            ["ui.mode.enemy"] = "敌对",
            ["ui.mode.karma"] = "善恶",
            ["ui.mode.all"] = "全体",

            // ---- Dialogs ----------------------------------------------------------------------
            ["ui.dialog.inventory"] = "背包",
            ["ui.dialog.character"] = "角色",
            ["ui.dialog.skills"] = "技能",
            ["ui.dialog.npc"] = "NPC",
            ["ui.dialog.quests"] = "任务",
            ["ui.dialog.bigmap"] = "世界地图",
            ["ui.dialog.social"] = "社交",
            ["ui.dialog.market"] = "寄售与交易",
            ["ui.dialog.options"] = "设置",

            // ---- Items ---------------------------------------------------------------------------
            ["ui.item.use"] = "使用",
            ["ui.item.equip"] = "装备",
            ["ui.item.drop"] = "丢弃",
            ["ui.item.none_selected"] = "未选择物品",
            ["ui.item.gold"] = "金币",
            ["ui.item.credit"] = "元宝",

            // ---- Stats -----------------------------------------------------------------------------
            ["ui.stat.level"] = "等级",
            ["ui.stat.hp"] = "生命",
            ["ui.stat.mp"] = "魔法",
            ["ui.stat.dc"] = "物攻",
            ["ui.stat.mc"] = "魔攻",
            ["ui.stat.sc"] = "道术",
            ["ui.stat.ac"] = "防御",
            ["ui.stat.mac"] = "魔御",
            ["ui.stat.exp"] = "经验",
            ["ui.stat.attack_mode"] = "攻击模式",

            // ---- NPC / big map -----------------------------------------------------------------------
            ["ui.npc.goods"] = "商品",
            ["ui.npc.storage"] = "仓库",
            ["ui.npc.buy"] = "购买",
            ["ui.bigmap.npcs"] = "NPC — 自动寻路",
            ["ui.bigmap.portals"] = "传送点 — 自动寻路",
            ["ui.bigmap.maps"] = "世界地图",
            ["ui.bigmap.go"] = "前往",
            ["ui.bigmap.route_started"] = "自动寻路: {0}",
            ["ui.bigmap.route_failed"] = "未找到路线",

            // ---- Quests ---------------------------------------------------------------------------------
            ["ui.quest.auto_go"] = "自动寻路",
            ["ui.quest.auto_started"] = "任务寻路已开始",
            ["ui.quest.auto_failed"] = "无法自动寻路",
            ["ui.quest.generic"] = "任务",

            // ---- Social ------------------------------------------------------------------------------------
            ["ui.social.group"] = "组队",
            ["ui.social.guild"] = "行会",
            ["ui.social.friends"] = "好友",
            ["ui.social.mail"] = "邮件",
            ["ui.social.no_guild"] = "没有行会",
            ["ui.social.guild_level"] = "等级",
            ["ui.social.members"] = "名成员",

            // ---- Market -------------------------------------------------------------------------------------
            ["ui.market.refresh"] = "刷新",
            ["ui.market.hint"] = "寄售商行",
            ["ui.market.refreshed"] = "已请求刷新寄售",
            ["ui.market.buy_sent"] = "购买请求已发送",
            ["ui.market.trade_with"] = "交易",
            ["ui.market.my_gold"] = "我的金币",
            ["ui.market.partner_gold"] = "对方金币",
            ["ui.market.locked"] = "已锁定",

            // ---- Options / profile / theme ---------------------------------------------------------------------
            ["ui.options.language"] = "语言",
            ["ui.options.profile"] = "界面模式",
            ["ui.options.zoom"] = "画面缩放",
            ["ui.options.reload_theme"] = "重载主题",
            ["ui.options.logout"] = "退出登录",
            ["ui.profile.desktop"] = "桌面模式",
            ["ui.profile.mobile"] = "手机模式",
            ["ui.theme.reloaded"] = "主题已重载",

            // ---- Death / revive rescue overlay ------------------------------------------------------------------
            ["ui.death.title"] = "您已阵亡",
            ["ui.death.subtitle"] = "返回最近的安全区复活，即可恢复生命值与魔法值。",
            ["ui.death.town_revive"] = "回城复活",
            ["ui.death.back_select"] = "返回选角",

            // ---- Polished screen & dialog copy ------------------------------------------------------------------
            ["ui.select.empty_cta"] = "+ 创建新角色",
            ["ui.select.lore_warrior"] = "铁血近战先锋，气血浑厚、剑术凌厉，冲锋陷阵无人能挡。",
            ["ui.select.lore_wizard"] = "元素秘法掌控者，雷电火墙交织，远程群攻毁天灭地。",
            ["ui.select.lore_taoist"] = "玄门道法传人，施毒治愈兼修，更能召唤神兽并肩作战。",
            ["ui.select.lore_assassin"] = "暗影双刃潜行者，身法迅捷爆发惊人，瞬息之间取敌首级。",
            ["ui.select.lore_archer"] = "穿云百步神射手，箭雨陷阱齐发，千里之外制敌先机。",
            ["ui.inventory.belt"] = "快捷腰带",
            ["ui.inventory.tap_hint"] = "点击物品查看详情、使用或穿戴。",
            ["ui.skills.empty"] = "尚未习得技能，可前往书店或使用技能书学习。",
            ["ui.skills.cast"] = "施放",
            ["ui.quests.empty"] = "当前暂无任务，请与比奇城长老或卫兵对话领取。",
            ["ui.social.empty_group"] = "当前未加入任何队伍。",
            ["ui.social.empty_friends"] = "好友列表为空。",
            ["ui.social.empty_mail"] = "收件箱暂无邮件。",
            ["ui.market.empty"] = "暂无寄售商品，点击刷新获取最新拍卖列表。",
            ["ui.bigmap.tab_npcs"] = "NPC",
            ["ui.bigmap.tab_portals"] = "传送点",
            ["ui.bigmap.tab_maps"] = "世界地图",
            ["ui.bigmap.empty"] = "当前地图暂无导航点。",
            ["ui.stat.accuracy"] = "准确",
            ["ui.stat.agility"] = "敏捷",
            ["ui.stat.weight"] = "负重",
            ["ui.equip.0"] = "武器",
            ["ui.equip.1"] = "衣服",
            ["ui.equip.2"] = "头盔",
            ["ui.equip.3"] = "火把",
            ["ui.equip.4"] = "项链",
            ["ui.equip.5"] = "左镯",
            ["ui.equip.6"] = "右镯",
            ["ui.equip.7"] = "左戒",
            ["ui.equip.8"] = "右戒",
            ["ui.equip.9"] = "符咒",
            ["ui.equip.10"] = "腰带",
            ["ui.equip.11"] = "靴子",
            ["ui.equip.12"] = "宝石",
            ["ui.equip.13"] = "坐骑",
        },
    };
}
