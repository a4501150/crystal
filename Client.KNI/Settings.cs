using Client.MirSounds;

namespace Client
{
    class Settings
    {
        public const long CleanDelay = 600000;

        public static int ScreenWidth = 1024, ScreenHeight = 768;

        private static bool _useTestConfig;
        public static bool UseTestConfig
        {
            get
            {
                return _useTestConfig;
            }
            set
            {
                if (value == true)
                {
                    Reader = new InIReader(@".\Mir2Test.ini");
                }
                _useTestConfig = value;
            }
        }

// GameData root: the client binary lives in a thin launch dir (ClientRun/)
// while all shared data lives in GameData/ (Assets, Server templates, Text,
// Translations). Walk up from the executable dir until GameData is found.
public static readonly string GameDataPath = FindGameData();

private static string FindGameData()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
    {
        string candidate = Path.Combine(dir.FullName, "GameData");
        if (Directory.Exists(candidate)) return candidate + Path.DirectorySeparatorChar;
    }
    return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "GameData"))
        + Path.DirectorySeparatorChar;
}

public static readonly string DataPath = GameDataPath + "Assets/Data/",
                            MapPath = GameDataPath + "Assets/Map/",
                            SoundPath = GameDataPath + "Assets/Sound/",
                            ExtraDataPath = DataPath + "Extra/",
                            ShadersPath = DataPath + "Shaders/",
                            MonsterPath = DataPath + "Monster/",
                            GatePath = DataPath + "Gate/",
                            FlagPath = DataPath + "Flag/",
                            SiegePath = DataPath + "Siege/",
                            NPCPath = DataPath + "NPC/",
                            CArmourPath = DataPath + "CArmour/",
                            CWeaponPath = DataPath + "CWeapon/",
                            CWeaponEffectPath = DataPath + "CWeaponEffect/",
                            CHairPath = DataPath + "CHair/",
                            AArmourPath = DataPath + "AArmour/",
                            AWeaponPath = DataPath + "AWeapon/",
                            AHairPath = DataPath + "AHair/",
                            ARArmourPath = DataPath + "ARArmour/",
                            ARWeaponPath = DataPath + "ARWeapon/",
                            ARHairPath = DataPath + "ARHair/",
                            CHumEffectPath = DataPath + "CHumEffect/",
                            AHumEffectPath = DataPath + "AHumEffect/",
                            ARHumEffectPath = DataPath + "ARHumEffect/",
                            MountPath = DataPath + "Mount/",
                            FishingPath = DataPath + "Fishing/",
                            PetsPath = DataPath + "Pet/",
                            TransformPath = DataPath + "Transform/",
                            TransformMountsPath = DataPath + "TransformRide2/",
                            TransformEffectPath = DataPath + "TransformEffect/",
                            TransformWeaponEffectPath = DataPath + "TransformWeaponEffect/",
                            MouseCursorPath = DataPath + "Cursors/",
                            ResourcePath = GameDataPath + "DirectX/",
                            // runtime state stays in the launch dir, never in GameData
                            UserDataPath = "UserData/",
                            DbLanguageJsonPath = "DbLanguage.json";

        private static InIReader Reader = new InIReader(@".\Mir2Config.ini");
        private static InIReader QuestTrackingReader = new InIReader(Path.Combine(UserDataPath, "QuestTracking.ini"));
        //Logs
        public static bool LogErrors = true;
        public static bool LogChat = true;
        public static int RemainingErrorLogs = 100;

        //Graphics
        public static bool FullScreen = true, Borderless = true, TopMost = true, MouseClip = false;
        public static string FontName = "Arial"; //"MS Sans Serif"
        public static float FontSize = 8F;
        public static bool UseMouseCursors = true;

        public static bool FPSCap = true;
        public static int MaxFPS = 100;
        public static int Resolution = 1024;
        public static bool DebugMode = false;

        /// <summary>
        /// In-game desktop UI scale factor (0.50f..1.00f, default 0.60f).
        /// Applies strictly to <see cref="MirScenes.GameScene"/> HUD, tooltips, and dialogs;
        /// world rendering and Login/Select scenes remain at 1.0x.
        /// </summary>
        public const float DefaultUiScale = 0.60f;
        public const float MinUiScale = 0.50f;
        public const float MaxUiScale = 1.00f;
        private static float _uiScale = DefaultUiScale;
        public static float UiScale
        {
            get => _uiScale;
            set => _uiScale = Math.Clamp(value, MinUiScale, MaxUiScale);
        }

        public static float ActiveUiScale =>
            MirControls.MirScene.ActiveScene is MirScenes.GameScene ? _uiScale : 1.0f;

        public static int UiScreenWidth => Math.Max(ScreenWidth, (int)MathF.Round(ScreenWidth / ActiveUiScale));
        public static int UiScreenHeight => Math.Max(ScreenHeight, (int)MathF.Round(ScreenHeight / ActiveUiScale));

        //Network
        public static bool UseConfig = false;
        public static string IPAddress = "127.0.0.1";
        public static int Port = 7000;
        public const int TimeOut = 5000;

        //Sound
        public static int SoundOverLap = 3;
        private static byte _volume = 100;
        public static int SoundCleanMinutes = 5;

        public static byte Volume
        {
            get { return _volume; }
            set
            {
                switch (value)
                {
                    case > 100:
                        _volume = (byte)100;
                        break;
                    case <= 0:
                        _volume = (byte)0;
                        break;
                    default:
                        _volume = value;
                        break;
                }

                SoundManager.Vol = Convert.ToInt32(_volume);
            }
        }

        private static byte _musicVolume = 100;
        public static byte MusicVolume
        {
            get { return _musicVolume; }
            set
            {
                switch (value)
                {
                    case > 100:
                        _musicVolume = (byte)100;
                        break;
                    case <= 0:
                        _musicVolume = (byte)0;
                        break;
                    default:
                        _musicVolume = value;
                        break;
                }

                SoundManager.MusicVol = Convert.ToInt32(_musicVolume);
            }
        }

        //Game
        public static string AccountID = "",
                             Password = "";
        public static bool RememberAccount = true;
        public static bool AutoLogin = false;

        //Combat Assist (Client-side Auto-Potion, Auto-Cast & Skill Combo)
        public static bool AutoPotEnabled = false;
        public static int AutoPotHpPercent = 55;
        public static int AutoPotMpPercent = 35;
        public static bool AutoCastEnabled = false;
        public static bool AutoLoot = false;
        public static bool ComboEnabled = false;
        public static Spell[] ComboSpells = new Spell[4];

        public static bool
            SkillMode = false,
            SkillBar = false,
            //SkillSet = true,
            Effect = true,
            LevelEffect = true,
            DropView = true,
            NameView = true,
            HPView = true,
            TransparentChat = false,
            ModeView = false,
            DuraView = false,
            DisplayDamage = true,
            TargetDead = false,
            HighlightTarget = true,
            ExpandedBuffWindow = true,
            ExpandedHeroBuffWindow = true,
            DisplayBodyName = false,
            NewMove = false;

        public static string Language = "English";

        public static int[,] SkillbarLocation = new int[2, 2] { { 0, 0 }, { 216, 0 } };

        //Quests
        public static int[] TrackedQuests = new int[5];

        //Chat
        public static bool
            ShowNormalChat = true,
            ShowYellChat = true,
            ShowWhisperChat = true,
            ShowLoverChat = true,
            ShowMentorChat = true,
            ShowGroupChat = true,
            ShowGuildChat = true;

        //Filters
        public static bool
            FilterNormalChat = false,
            FilterWhisperChat = false,
            FilterShoutChat = false,
            FilterSystemChat = false,
            FilterLoverChat = false,
            FilterMentorChat = false,
            FilterGroupChat = false,
            FilterGuildChat = false;


        //AutoPatcher
        public static bool P_Patcher = true;
        public static string P_Host = @"http://mirfiles.com/mir2/cmir/patch/";
        public static string P_PatchFileName = @"PList.gz";
        public static bool P_NeedLogin = false;
        public static string P_Login = string.Empty;
        public static string P_Password = string.Empty;
        public static string P_ServerName = string.Empty;
        public static string P_BrowserAddress = "https://www.lomcn.org/mir2-patchsite/";
        public static string P_Client = Application.StartupPath + "\\";
        public static bool P_AutoStart = false;
        public static int P_Concurrency = 1;

        public static void Load()
        {


            if (!Directory.Exists(DataPath)) Directory.CreateDirectory(DataPath);
            if (!Directory.Exists(MapPath)) Directory.CreateDirectory(MapPath);
            if (!Directory.Exists(SoundPath)) Directory.CreateDirectory(SoundPath);

            //Graphics
            FullScreen = Reader.ReadBoolean("Graphics", "FullScreen", FullScreen);
            Borderless = Reader.ReadBoolean("Graphics", "Borderless", Borderless);
            MouseClip = Reader.ReadBoolean("Graphics", "MouseClip", MouseClip);
            TopMost = Reader.ReadBoolean("Graphics", "AlwaysOnTop", TopMost);
            FPSCap = Reader.ReadBoolean("Graphics", "FPSCap", FPSCap);
            Resolution = Reader.ReadInt32("Graphics", "Resolution", Resolution);
            UiScale = Reader.ReadSingle("Graphics", "UiScale", DefaultUiScale);
            DebugMode = Reader.ReadBoolean("Graphics", "DebugMode", DebugMode);
            UseMouseCursors = Reader.ReadBoolean("Graphics", "UseMouseCursors", UseMouseCursors);

            //Network
            UseConfig = Reader.ReadBoolean("Network", "UseConfig", UseConfig);
            if (UseConfig)
            {
                IPAddress = Reader.ReadString("Network", "IPAddress", IPAddress);
                Port = Reader.ReadInt32("Network", "Port", Port);
            }

            //Logs
            LogErrors = Reader.ReadBoolean("Logs", "LogErrors", LogErrors);
            LogChat = Reader.ReadBoolean("Logs", "LogChat", LogChat);

            //Sound
            Volume = Reader.ReadByte("Sound", "Volume", Volume);
            SoundOverLap = Reader.ReadInt32("Sound", "SoundOverLap", SoundOverLap);
            MusicVolume = Reader.ReadByte("Sound", "Music", MusicVolume);
            var n = Reader.ReadInt32("Sound", "CleanMinutes", SoundCleanMinutes);
            if (n < 1 || n > 60 * 3) n = SoundCleanMinutes;
            SoundCleanMinutes = n;


            //Game
            AccountID = Reader.ReadString("Game", "AccountID", AccountID);
            Password = Reader.ReadString("Game", "Password", Password);
            RememberAccount = Reader.ReadBoolean("Game", "RememberAccount", RememberAccount);
            AutoLogin = Reader.ReadBoolean("Game", "AutoLogin", AutoLogin);
            AutoPotEnabled = Reader.ReadBoolean("Game", "AutoPotEnabled", AutoPotEnabled);
            AutoPotHpPercent = Math.Clamp(Reader.ReadInt32("Game", "AutoPotHpPercent", AutoPotHpPercent), 10, 95);
            AutoPotMpPercent = Math.Clamp(Reader.ReadInt32("Game", "AutoPotMpPercent", AutoPotMpPercent), 10, 95);
            AutoCastEnabled = Reader.ReadBoolean("Game", "AutoCastEnabled", AutoCastEnabled);
            AutoLoot = Reader.ReadBoolean("Game", "AutoLoot", AutoLoot);
            ComboEnabled = Reader.ReadBoolean("Game", "ComboEnabled", ComboEnabled);
            for (int i = 0; i < ComboSpells.Length; i++)
                ComboSpells[i] = (Spell)Reader.ReadInt32("Game", "ComboSpell" + i, (int)ComboSpells[i]);

            SkillMode = Reader.ReadBoolean("Game", "SkillMode", SkillMode);
            SkillBar = Reader.ReadBoolean("Game", "SkillBar", SkillBar);
            //SkillSet = Reader.ReadBoolean("Game", "SkillSet", SkillSet);
            Effect = Reader.ReadBoolean("Game", "Effect", Effect);
            LevelEffect = Reader.ReadBoolean("Game", "LevelEffect", Effect);
            DropView = Reader.ReadBoolean("Game", "DropView", DropView);
            NameView = Reader.ReadBoolean("Game", "NameView", NameView);
            HPView = Reader.ReadBoolean("Game", "HPMPView", HPView);
            ModeView = Reader.ReadBoolean("Game", "ModeView", ModeView);
            FontName = Reader.ReadString("Game", "FontName", FontName);
            TransparentChat = Reader.ReadBoolean("Game", "TransparentChat", TransparentChat);
            DisplayDamage = Reader.ReadBoolean("Game", "DisplayDamage", DisplayDamage);
            TargetDead = Reader.ReadBoolean("Game", "TargetDead", TargetDead);
            HighlightTarget = Reader.ReadBoolean("Game", "HighlightTarget", HighlightTarget);
            ExpandedBuffWindow = Reader.ReadBoolean("Game", "ExpandedBuffWindow", ExpandedBuffWindow);
            ExpandedHeroBuffWindow = Reader.ReadBoolean("Game", "ExpandedHeroBuffWindow", ExpandedHeroBuffWindow);
            DuraView = Reader.ReadBoolean("Game", "DuraWindow", DuraView);
            DisplayBodyName = Reader.ReadBoolean("Game", "DisplayBodyName", DisplayBodyName);
            NewMove = Reader.ReadBoolean("Game", "NewMove", NewMove);
            Language = Reader.ReadString("Game", "Language", Language);

            for (int i = 0; i < SkillbarLocation.Length / 2; i++)
            {
                SkillbarLocation[i, 0] = Reader.ReadInt32("Game", "Skillbar" + i.ToString() + "X", SkillbarLocation[i, 0]);
                SkillbarLocation[i, 1] = Reader.ReadInt32("Game", "Skillbar" + i.ToString() + "Y", SkillbarLocation[i, 1]);
            }

            //Chat
            ShowNormalChat = Reader.ReadBoolean("Chat", "ShowNormalChat", ShowNormalChat);
            ShowYellChat = Reader.ReadBoolean("Chat", "ShowYellChat", ShowYellChat);
            ShowWhisperChat = Reader.ReadBoolean("Chat", "ShowWhisperChat", ShowWhisperChat);
            ShowLoverChat = Reader.ReadBoolean("Chat", "ShowLoverChat", ShowLoverChat);
            ShowMentorChat = Reader.ReadBoolean("Chat", "ShowMentorChat", ShowMentorChat);
            ShowGroupChat = Reader.ReadBoolean("Chat", "ShowGroupChat", ShowGroupChat);
            ShowGuildChat = Reader.ReadBoolean("Chat", "ShowGuildChat", ShowGuildChat);

            //Filters
            FilterNormalChat = Reader.ReadBoolean("Filter", "FilterNormalChat", FilterNormalChat);
            FilterWhisperChat = Reader.ReadBoolean("Filter", "FilterWhisperChat", FilterWhisperChat);
            FilterShoutChat = Reader.ReadBoolean("Filter", "FilterShoutChat", FilterShoutChat);
            FilterSystemChat = Reader.ReadBoolean("Filter", "FilterSystemChat", FilterSystemChat);
            FilterLoverChat = Reader.ReadBoolean("Filter", "FilterLoverChat", FilterLoverChat);
            FilterMentorChat = Reader.ReadBoolean("Filter", "FilterMentorChat", FilterMentorChat);
            FilterGroupChat = Reader.ReadBoolean("Filter", "FilterGroupChat", FilterGroupChat);
            FilterGuildChat = Reader.ReadBoolean("Filter", "FilterGuildChat", FilterGuildChat);

            //AutoPatcher
            P_Patcher = Reader.ReadBoolean("Launcher", "Enabled", P_Patcher);
            P_Host = Reader.ReadString("Launcher", "Host", P_Host);
            P_PatchFileName = Reader.ReadString("Launcher", "PatchFile", P_PatchFileName);
            P_NeedLogin = Reader.ReadBoolean("Launcher", "NeedLogin", P_NeedLogin);
            P_Login = Reader.ReadString("Launcher", "Login", P_Login);
            P_Password = Reader.ReadString("Launcher", "Password", P_Password);
            P_AutoStart = Reader.ReadBoolean("Launcher", "AutoStart", P_AutoStart);
            P_ServerName = Reader.ReadString("Launcher", "ServerName", P_ServerName);
            P_BrowserAddress = Reader.ReadString("Launcher", "Browser", P_BrowserAddress);
            P_Concurrency = Reader.ReadInt32("Launcher", "ConcurrentDownloads", P_Concurrency);


            if (!P_Host.EndsWith("/")) P_Host += "/";
            if (P_Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) P_Host = P_Host.Insert(0, "http://");
            if (P_BrowserAddress.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) P_BrowserAddress = P_BrowserAddress.Insert(0, "http://");

            //Temp check to update everyones address
            if (P_Host.ToLower() == "http://mirfiles.co.uk/mir2/cmir/patch/")
            {
                P_Host = "http://mirfiles.com/mir2/cmir/patch/";
            }

            if (P_Concurrency < 1) P_Concurrency = 1;
            if (P_Concurrency > 100) P_Concurrency = 100;

            try
            {
                // client text lives in GameData/Text/Client (shared data root)
                string languageDirectory = Path.Combine(Settings.GameDataPath, "Text", "Client");
                string settingLanguageFile = Path.Combine(languageDirectory, Language + ".json");
                GameLanguage.LoadClientLanguage(settingLanguageFile);
            }
            catch (Exception ex)
            {
                CMain.SaveError($"Load Client Language Error:{ex.Message}");
            }
            
        }

        public static void Save()
        {
            //Graphics
            Reader.Write("Graphics", "FullScreen", FullScreen);
            Reader.Write("Graphics", "Borderless", Borderless);
            Reader.Write("Graphics", "MouseClip", MouseClip);
            Reader.Write("Graphics", "AlwaysOnTop", TopMost);
            Reader.Write("Graphics", "FPSCap", FPSCap);
            Reader.Write("Graphics", "Resolution", Resolution);
            Reader.Write("Graphics", "UiScale", UiScale);
            Reader.Write("Graphics", "DebugMode", DebugMode);
            Reader.Write("Graphics", "UseMouseCursors", UseMouseCursors);

            //Sound
            Reader.Write("Sound", "Volume", Volume);
            Reader.Write("Sound", "SoundOverLap", SoundOverLap);
            Reader.Write("Sound", "Music", MusicVolume);
            Reader.Write("Sound", "CleanMinutes", SoundCleanMinutes);

            //Game
            Reader.Write("Game", "AccountID", RememberAccount ? AccountID : string.Empty);
            Reader.Write("Game", "Password", AutoLogin ? Password : string.Empty);
            Reader.Write("Game", "RememberAccount", RememberAccount);
            Reader.Write("Game", "AutoLogin", AutoLogin);
            Reader.Write("Game", "AutoPotEnabled", AutoPotEnabled);
            Reader.Write("Game", "AutoPotHpPercent", AutoPotHpPercent);
            Reader.Write("Game", "AutoPotMpPercent", AutoPotMpPercent);
            Reader.Write("Game", "AutoCastEnabled", AutoCastEnabled);
            Reader.Write("Game", "AutoLoot", AutoLoot);
            Reader.Write("Game", "ComboEnabled", ComboEnabled);
            for (int i = 0; i < ComboSpells.Length; i++)
                Reader.Write("Game", "ComboSpell" + i, (int)ComboSpells[i]);
            Reader.Write("Game", "SkillMode", SkillMode);
            Reader.Write("Game", "SkillBar", SkillBar);
            //Reader.Write("Game", "SkillSet", SkillSet);
            Reader.Write("Game", "Effect", Effect);
            Reader.Write("Game", "LevelEffect", LevelEffect);
            Reader.Write("Game", "DropView", DropView);
            Reader.Write("Game", "NameView", NameView);
            Reader.Write("Game", "HPMPView", HPView);
            Reader.Write("Game", "ModeView", ModeView);
            Reader.Write("Game", "FontName", FontName);
            Reader.Write("Game", "TransparentChat", TransparentChat);
            Reader.Write("Game", "DisplayDamage", DisplayDamage);
            Reader.Write("Game", "TargetDead", TargetDead);
            Reader.Write("Game", "HighlightTarget", HighlightTarget);
            Reader.Write("Game", "ExpandedBuffWindow", ExpandedBuffWindow);
            Reader.Write("Game", "ExpandedHeroBuffWindow", ExpandedBuffWindow);
            Reader.Write("Game", "DuraWindow", DuraView);
            Reader.Write("Game", "DisplayBodyName", DisplayBodyName);
            Reader.Write("Game", "NewMove", NewMove);
            Reader.Write("Game", "Language", Language);

            for (int i = 0; i < SkillbarLocation.Length / 2; i++)
            {

                Reader.Write("Game", "Skillbar" + i.ToString() + "X", SkillbarLocation[i, 0]);
                Reader.Write("Game", "Skillbar" + i.ToString() + "Y", SkillbarLocation[i, 1]);
            }

            //Chat
            Reader.Write("Chat", "ShowNormalChat", ShowNormalChat);
            Reader.Write("Chat", "ShowYellChat", ShowYellChat);
            Reader.Write("Chat", "ShowWhisperChat", ShowWhisperChat);
            Reader.Write("Chat", "ShowLoverChat", ShowLoverChat);
            Reader.Write("Chat", "ShowMentorChat", ShowMentorChat);
            Reader.Write("Chat", "ShowGroupChat", ShowGroupChat);
            Reader.Write("Chat", "ShowGuildChat", ShowGuildChat);

            //Filters
            Reader.Write("Filter", "FilterNormalChat", FilterNormalChat);
            Reader.Write("Filter", "FilterWhisperChat", FilterWhisperChat);
            Reader.Write("Filter", "FilterShoutChat", FilterShoutChat);
            Reader.Write("Filter", "FilterSystemChat", FilterSystemChat);
            Reader.Write("Filter", "FilterLoverChat", FilterLoverChat);
            Reader.Write("Filter", "FilterMentorChat", FilterMentorChat);
            Reader.Write("Filter", "FilterGroupChat", FilterGroupChat);
            Reader.Write("Filter", "FilterGuildChat", FilterGuildChat);

            //AutoPatcher
            Reader.Write("Launcher", "Enabled", P_Patcher);
            Reader.Write("Launcher", "Host", P_Host);
            Reader.Write("Launcher", "PatchFile", P_PatchFileName);
            Reader.Write("Launcher", "NeedLogin", P_NeedLogin);
            Reader.Write("Launcher", "Login", P_Login);
            Reader.Write("Launcher", "Password", P_Password);
            Reader.Write("Launcher", "ServerName", P_ServerName);
            Reader.Write("Launcher", "Browser", P_BrowserAddress);
            Reader.Write("Launcher", "AutoStart", P_AutoStart);
            Reader.Write("Launcher", "ConcurrentDownloads", P_Concurrency);
        }

        public static void LoadTrackedQuests(string charName)
        {
            //Quests
            for (int i = 0; i < TrackedQuests.Length; i++)
            {
                TrackedQuests[i] = QuestTrackingReader.ReadInt32(charName, "Quest-" + i.ToString(), -1);
            }
        }

        public static void SaveTrackedQuests(string charName)
        {
            //Quests
            for (int i = 0; i < TrackedQuests.Length; i++)
            {
                QuestTrackingReader.Write(charName, "Quest-" + i.ToString(), TrackedQuests[i]);
            }
        }
    }


}
