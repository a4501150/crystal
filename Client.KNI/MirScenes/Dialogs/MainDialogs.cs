using System.Text.RegularExpressions;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using Client.MirUi;
using SlimDX;
using Font = System.Drawing.Font;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class MainDialog : MirImageControl
    {
        public static UserObject User
        {
            get { return MapObject.User; }
            set { MapObject.User = value; }
        }

        public MirImageControl ExperienceBar, WeightBar, LeftCap, RightCap;
        public MirButton GameShopButton, MenuButton, InventoryButton, CharacterButton, SkillButton, QuestButton, OptionButton;
        public MirControl HealthOrb;
        public MirLabel HealthLabel, ManaLabel, TopLabel, BottomLabel, LevelLabel, CharacterName, ExperienceLabel, GoldLabel, WeightLabel, SpaceLabel, AModeLabel, PModeLabel, SModeLabel;
        public HeroInfoPanel HeroInfoPanel;
        public HeroBehaviourPanel HeroBehaviourPanel;

        public MirButton HeroMenuButton, HeroSummonButton;
        public MirButton AttackModeButton, PetModeButton, SoundModeButton, LangModeButton, AutoPotHudButton, AutoCastHudButton;
        public MirLabel MapCoordsLabel;

        private readonly MirVitalOrb _vitalOrb;
        private readonly MirSkinProgressBar _xpBar;
        private readonly MirStatBadge _weightBadge;
        private readonly MirStatBadge _goldBadge;
        private readonly int _centerX, _centerW, _rightX;
        private byte _savedVolume = 100;

        public bool HPOnly
        {
            get { return User != null && User.Class == MirClass.Warrior && User.Level < 26; }
        }

        public MainDialog()
        {
            int w = Math.Min(Settings.ScreenWidth, 1024);
            const int h = 160;
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, Settings.ScreenHeight - h);
            PixelDetect = false;

            _rightX = w - 162;
            _centerX = 130;
            _centerW = Math.Max(320, _rightX - 12 - _centerX);

            BeforeDraw += MainDialog_BeforeDraw;

            LeftCap = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            RightCap = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };

            // Left Vital Wing: Dragon-Crest Vital Orb (104x124) + Level & Name pills directly underneath (1:1 blueprint)
            _vitalOrb = new MirVitalOrb
            {
                Parent = this,
                Location = new Point(12, 4),
                Size = new Size(104, 124),
                ShowValues = true,
                ShowPrefix = Settings.HPView,
            };

            HealthOrb = new MirControl
            {
                Parent = this,
                Location = new Point(12, 4),
                Size = new Size(104, 124),
                NotControl = true,
                Visible = false,
            };
            HealthLabel = new MirLabel { Parent = HealthOrb, Visible = false, NotControl = true };
            ManaLabel = new MirLabel { Parent = HealthOrb, Visible = false, NotControl = true };
            TopLabel = new MirLabel { Parent = HealthOrb, Visible = false, NotControl = true };
            BottomLabel = new MirLabel { Parent = HealthOrb, Visible = false, NotControl = true };

            var lvBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(10, 130),
                Size = new Size(36, 22),
                NotControl = true,
            };
            LevelLabel = new MirLabel
            {
                Parent = lvBox,
                AutoSize = false,
                Location = new Point(1, 1),
                Size = new Size(34, 20),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                NotControl = true,
            };

            var nameBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(48, 130),
                Size = new Size(70, 22),
                NotControl = true,
            };
            CharacterName = new MirLabel
            {
                Parent = nameBox,
                AutoSize = false,
                Location = new Point(2, 1),
                Size = new Size(66, 20),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.8F),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                NotControl = true,
            };

            // Center Mode & Status Strip (Y = 58..82) — clickable Attack Mode, Pet Mode, Sound, Language, Auto-Pot & Auto-Cast
            bool wideHud = _centerW >= 680;
            int bx = _centerX + 6;
            MapCoordsLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(bx, 60),
                Size = new Size(wideHud ? 176 : 0, 20),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.8F, FontStyle.Bold),
                ForeColour = Color.FromArgb(234, 222, 186),
                OutLine = true,
                NotControl = true,
                Visible = wideHud,
            };
            if (wideHud) bx += 180;

            int atkW = wideHud ? 90 : 78;
            int petW = wideHud ? 90 : 78;
            int sndW = wideHud ? 78 : 66;
            int lngW = wideHud ? 66 : 56;
            int potW = wideHud ? 90 : 76;
            int cstW = Math.Max(68, (_centerX + _centerW - 6) - (bx + atkW + petW + sndW + lngW + potW + 20));

            AttackModeButton = UiKitSkin.CreateButton(this, new Point(bx, 60), new Size(atkW, 20),
                UiKitSkin.L("攻击: 和平", "ATK: Peace"), MirButtonVariant.Slim, () => GameScene.Scene.ChangeAttackMode());
            AttackModeButton.Hint = UiKitSkin.L("点击切换攻击模式 (Ctrl+H)", "Click to cycle Attack Mode (Ctrl+H)");
            bx += atkW + 4;

            PetModeButton = UiKitSkin.CreateButton(this, new Point(bx, 60), new Size(petW, 20),
                UiKitSkin.L("宝宝: 攻守", "Pet: Both"), MirButtonVariant.Slim, () => GameScene.Scene.ChangePetMode());
            PetModeButton.Hint = UiKitSkin.L("点击切换宠物攻击模式 (Ctrl+A)", "Click to cycle Pet Mode (Ctrl+A)");
            bx += petW + 4;

            SoundModeButton = UiKitSkin.CreateButton(this, new Point(bx, 60), new Size(sndW, 20),
                UiKitSkin.L("声音: 开启", "Sound: On"), MirButtonVariant.Slim, ToggleMuteSound);
            SoundModeButton.Hint = UiKitSkin.L("点击开关游戏音效", "Click to mute/unmute audio");
            bx += sndW + 4;

            LangModeButton = UiKitSkin.CreateButton(this, new Point(bx, 60), new Size(lngW, 20),
                UiKitSkin.IsChinese() ? "中文/EN" : "EN/中文", MirButtonVariant.Slim, () =>
                {
                    string next = UiKitSkin.IsChinese() ? "English" : "Chinese";
                    GameScene.Scene?.SwitchLanguage(next);
                });
            LangModeButton.Hint = UiKitSkin.L("实时切换中文 / English", "Switch language live (Chinese / English)");
            bx += lngW + 4;

            AutoPotHudButton = UiKitSkin.CreateButton(this, new Point(bx, 60), new Size(potW, 20),
                UiKitSkin.L("自动喝药", "Auto-Pot"), MirButtonVariant.Slim, () =>
                {
                    Settings.AutoPotEnabled = !Settings.AutoPotEnabled;
                    Settings.Save();
                });
            AutoPotHudButton.Hint = UiKitSkin.L("开关自动喝药（可在系统设置中调整阈值）", "Toggle Auto-Potion (configure thresholds in Options)");
            bx += potW + 4;

            AutoCastHudButton = UiKitSkin.CreateButton(this, new Point(bx, 60), new Size(cstW, 20),
                UiKitSkin.L("自动施法", "Auto-Buff"), MirButtonVariant.Slim, () =>
                {
                    Settings.AutoCastEnabled = !Settings.AutoCastEnabled;
                    Settings.Save();
                });
            AutoCastHudButton.Hint = UiKitSkin.L("开关自动蓄力/护盾辅助", "Toggle Auto-Buff / Auto-Cast assist");

            // Right HUD Wing: circular Shop & Menu medallions + 5 sapphire buttons + Weight/Gold badges (1:1 blueprint)
            int rightX = _rightX;

            GameShopButton = new MirButton
            {
                UiKitHudIcon = MirHudIconKind.ShopMedallion,
                Parent = this,
                Location = new Point(rightX + 20, 8),
                Size = new Size(44, 42),
                Sound = SoundList.ButtonC,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GameShopKey, CMain.InputKeys.GetKey(KeybindOptions.GameShop))
            };
            GameShopButton.Click += (o, e) =>
            {
                if (!GameScene.Scene.GameShopDialog.Visible) GameScene.Scene.GameShopDialog.Show();
                else GameScene.Scene.GameShopDialog.Hide();
            };

            MenuButton = new MirButton
            {
                UiKitHudIcon = MirHudIconKind.MenuMedallion,
                Parent = this,
                Location = new Point(rightX + 86, 7),
                Size = new Size(44, 44),
                Sound = SoundList.ButtonC,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Menu)
            };
            MenuButton.Click += (o, e) =>
            {
                if (!GameScene.Scene.MenuDialog.Visible) GameScene.Scene.MenuDialog.Show();
                else GameScene.Scene.MenuDialog.Hide();
            };

            CharacterButton = new MirButton
            {
                UiKitHudIcon = MirHudIconKind.Character,
                Parent = this,
                Location = new Point(rightX + 6, 58),
                Size = new Size(26, 26),
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CharacterKey, CMain.InputKeys.GetKey(KeybindOptions.Equipment))
            };
            CharacterButton.Click += (o, e) =>
            {
                if (GameScene.Scene.CharacterDialog.Visible && GameScene.Scene.CharacterDialog.CharacterPage.Visible)
                    GameScene.Scene.CharacterDialog.Hide();
                else
                {
                    GameScene.Scene.CharacterDialog.Show();
                    GameScene.Scene.CharacterDialog.ShowCharacterPage();
                }
            };

            InventoryButton = new MirButton
            {
                UiKitHudIcon = MirHudIconKind.Inventory,
                Parent = this,
                Location = new Point(rightX + 34, 58),
                Size = new Size(26, 26),
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InventoryKey, CMain.InputKeys.GetKey(KeybindOptions.Inventory))
            };
            InventoryButton.Click += (o, e) =>
            {
                if (GameScene.Scene.InventoryDialog.Visible)
                    GameScene.Scene.InventoryDialog.Hide();
                else
                    GameScene.Scene.InventoryDialog.Show();
            };

            SkillButton = new MirButton
            {
                UiKitHudIcon = MirHudIconKind.Skills,
                Parent = this,
                Location = new Point(rightX + 62, 58),
                Size = new Size(26, 26),
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SkillsKey, CMain.InputKeys.GetKey(KeybindOptions.Skills))
            };
            SkillButton.Click += (o, e) =>
            {
                if (GameScene.Scene.CharacterDialog.Visible && GameScene.Scene.CharacterDialog.SkillPage.Visible)
                    GameScene.Scene.CharacterDialog.Hide();
                else
                {
                    GameScene.Scene.CharacterDialog.Show();
                    GameScene.Scene.CharacterDialog.ShowSkillPage();
                }
            };

            QuestButton = new MirButton
            {
                UiKitHudIcon = MirHudIconKind.Quests,
                Parent = this,
                Location = new Point(rightX + 90, 58),
                Size = new Size(26, 26),
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.QuestsKey, CMain.InputKeys.GetKey(KeybindOptions.Quests))
            };
            QuestButton.Click += (o, e) =>
            {
                if (!GameScene.Scene.QuestLogDialog.Visible)
                    GameScene.Scene.QuestLogDialog.Show();
                else GameScene.Scene.QuestLogDialog.Hide();
            };

            OptionButton = new MirButton
            {
                UiKitHudIcon = MirHudIconKind.Options,
                Parent = this,
                Location = new Point(rightX + 118, 58),
                Size = new Size(26, 26),
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.OptionsKey, CMain.InputKeys.GetKey(KeybindOptions.Options))
            };
            OptionButton.Click += (o, e) =>
            {
                if (!GameScene.Scene.OptionDialog.Visible)
                    GameScene.Scene.OptionDialog.Show();
                else GameScene.Scene.OptionDialog.Hide();
            };

            _weightBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Weight,
                Location = new Point(rightX + 4, 94),
                Size = new Size(144, 22),
                Text = "0",
                SecondaryText = "0",
            };

            _goldBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(rightX + 4, 124),
                Size = new Size(144, 22),
                PrimaryColour = UiKitSkin.GoldValueColour,
                Bold = true,
                Text = "0",
            };

            // Hidden/transparent proxies preserving legacy public field contracts
            WeightBar = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            WeightLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            SpaceLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };

            GoldLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = _goldBadge.Location,
                Size = _goldBadge.Size,
                BackColour = Color.Transparent,
                ForeColour = Color.Transparent,
                OutLine = false,
                Sound = SoundList.Gold,
                Hint = UiKitSkin.L("点击拾取/放下金币", "Click to pick up gold"),
            };
            GoldLabel.Click += (o, e) =>
            {
                if (GameScene.SelectedCell == null)
                    GameScene.PickedUpGold = !GameScene.PickedUpGold && GameScene.Gold > 0;
            };

            // Center Bottom Experience Bar (aligned cleanly with Spell Bar + Belt)
            _xpBar = new MirSkinProgressBar
            {
                Parent = this,
                Style = MirProgressStyle.Standard,
                Tone = MirProgressTone.Xp,
                Location = new Point(_centerX, 136),
                Size = new Size(_centerW, 20),
            };
            ExperienceBar = new MirImageControl
            {
                Parent = this,
                Location = _xpBar.Location,
                Size = _xpBar.Size,
                DrawImage = false,
                Visible = false,
                NotControl = true,
            };
            ExperienceLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(_centerX, 136),
                Size = new Size(_centerW, 20),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.6F, FontStyle.Bold),
                ForeColour = Color.FromArgb(248, 244, 232),
                OutLine = true,
                NotControl = true,
            };

            // Hero control buttons (shown cleanly above the right wing only when player owns a Hero)
            HeroMenuButton = UiKitSkin.CreateButton(this, new Point(rightX + 4, -24), new Size(34, 22),
                UiKitSkin.L("英雄", "Hero"), MirButtonVariant.Slim, () => GameScene.Scene.HeroMenuPanel.Toggle());
            HeroMenuButton.Visible = false;

            HeroSummonButton = UiKitSkin.CreateButton(this, new Point(rightX + 42, -24), new Size(34, 22),
                UiKitSkin.L("召唤", "Sum"), MirButtonVariant.Accent, () => Network.Enqueue(new C.Chat { Message = "@SUMMONHERO" }));
            HeroSummonButton.Visible = false;

            HeroInfoPanel = new HeroInfoPanel { Parent = this, Visible = false };

            AModeLabel = new MirLabel
            {
                AutoSize = true,
                ForeColour = UiKitSkin.GoldValueColour,
                OutLine = true,
                OutLineColour = Color.Black,
                Parent = this,
                Location = new Point(w - 130, -448),
                Visible = false,
                NotControl = true,
            };

            PModeLabel = new MirLabel
            {
                AutoSize = true,
                ForeColour = Color.FromArgb(255, 190, 96),
                OutLine = true,
                OutLineColour = Color.Black,
                Parent = this,
                Location = new Point(w - 130, -433),
                Visible = false,
                NotControl = true,
            };

            SModeLabel = new MirLabel
            {
                AutoSize = true,
                ForeColour = UiKitSkin.PositiveColour,
                OutLine = true,
                OutLineColour = Color.Black,
                Parent = this,
                Location = new Point(w - 130, -463),
                Visible = false,
                NotControl = true,
            };
        }

        private void ToggleMuteSound()
        {
            if (Settings.Volume > 0)
            {
                _savedVolume = Settings.Volume;
                Settings.Volume = 0;
            }
            else
            {
                Settings.Volume = _savedVolume > 0 ? _savedVolume : (byte)100;
            }
            Settings.Save();
        }

        public override bool IsMouseOver(Point p)
        {
            if (!Visible) return false;
            int lx = p.X - DisplayLocation.X;
            int ly = p.Y - DisplayLocation.Y;
            if (lx < 0 || ly < -26 || lx >= Size.Width || ly >= Size.Height) return false;

            // Left Vital Island
            if (lx >= 4 && lx <= 124 && ly >= 2 && ly <= 156) return true;
            // Right Action Wing (+ optional Hero buttons above)
            if (lx >= _rightX - 6 && lx <= Size.Width - 4 && ly >= (HeroMenuButton.Visible ? -26 : 2) && ly <= 156) return true;
            // Center Mode Strip
            if (lx >= _centerX && lx <= _centerX + _centerW && ly >= 58 && ly <= 82) return true;
            // Center Bottom EXP Bar
            if (lx >= _centerX && lx <= _centerX + _centerW && ly >= 134 && ly <= 158) return true;
            return false;
        }

        private void MainDialog_BeforeDraw(object sender, EventArgs e)
        {
            if (!Visible) return;
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            // Compact Left Vital Island (Vital Orb + Level/Name pills only — no full-width backdrop behind Chat)
            UiKit.DrawNineSlice(UiKit.DefaultTheme, "tooltip", x + 4, y + 2, 120, 154, opacity: 0.94f);
            // Compact Center Mode & Status Strip (above docked Spell Bar + Belt)
            UiKit.DrawNineSlice(UiKit.DefaultTheme, "tooltip", x + _centerX, y + 58, _centerW, 24, opacity: 0.92f);
            // Compact Right Action Wing (Medallions + 5 Sapphire buttons + Weight/Gold badges)
            UiKit.DrawNineSlice(UiKit.DefaultTheme, "tooltip", x + _rightX - 6, y + 2, 164, 154, opacity: 0.94f);
        }

        public void Process()
        {
            string atkShort;
            switch (GameScene.Scene.AMode)
            {
                case AttackMode.Peace:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_Peace);
                    atkShort = UiKitSkin.L("和平", "Peace");
                    break;
                case AttackMode.Group:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_Group);
                    atkShort = UiKitSkin.L("编组", "Group");
                    break;
                case AttackMode.Guild:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_Guild);
                    atkShort = UiKitSkin.L("行会", "Guild");
                    break;
                case AttackMode.EnemyGuild:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_EnemyGuild);
                    atkShort = UiKitSkin.L("敌对", "Enemy");
                    break;
                case AttackMode.RedBrown:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_RedBrown);
                    atkShort = UiKitSkin.L("善恶", "PK");
                    break;
                case AttackMode.All:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_All);
                    atkShort = UiKitSkin.L("全体", "All");
                    break;
                default:
                    atkShort = UiKitSkin.L("和平", "Peace");
                    break;
            }
            AttackModeButton.Text = UiKitSkin.L($"攻击: {atkShort}", $"ATK: {atkShort}");
            AttackModeButton.UiKitActive = GameScene.Scene.AMode == AttackMode.All || GameScene.Scene.AMode == AttackMode.RedBrown;

            string petShort;
            switch (GameScene.Scene.PMode)
            {
                case PetMode.Both:
                    PModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PetMode_Both);
                    petShort = UiKitSkin.L("攻守", "Both");
                    break;
                case PetMode.MoveOnly:
                    PModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PetMode_MoveOnly);
                    petShort = UiKitSkin.L("跟随", "Move");
                    break;
                case PetMode.AttackOnly:
                    PModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PetMode_AttackOnly);
                    petShort = UiKitSkin.L("攻击", "Atk");
                    break;
                case PetMode.None:
                    PModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PetMode_None);
                    petShort = UiKitSkin.L("休息", "Rest");
                    break;
                case PetMode.FocusMasterTarget:
                    PModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PetMode_FocusMasterTarget);
                    petShort = UiKitSkin.L("集火", "Focus");
                    break;
                default:
                    petShort = UiKitSkin.L("攻守", "Both");
                    break;
            }
            PetModeButton.Text = UiKitSkin.L($"宝宝: {petShort}", $"Pet: {petShort}");
            PetModeButton.UiKitSelected = GameScene.Scene.PMode == PetMode.AttackOnly || GameScene.Scene.PMode == PetMode.FocusMasterTarget;

            SoundModeButton.Text = Settings.Volume > 0
                ? UiKitSkin.L("声音: 开启", "Sound: On")
                : UiKitSkin.L("声音: 静音", "Sound: Off");
            SoundModeButton.UiKitSelected = Settings.Volume == 0;

            LangModeButton.Text = UiKitSkin.IsChinese() ? "中文/EN" : "EN/中文";

            AutoPotHudButton.Text = UiKitSkin.L("自动喝药", "Auto-Pot");
            AutoPotHudButton.UiKitSelected = Settings.AutoPotEnabled;

            AutoCastHudButton.Text = UiKitSkin.L("自动施法", "Auto-Buff");
            AutoCastHudButton.UiKitSelected = Settings.AutoCastEnabled;

            SModeLabel.Text = Settings.SkillMode
                ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SkillModeTilde)
                : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SkillModeCtrl);

            if (User == null) return;

            var map = GameScene.Scene?.MapControl;
            if (map != null && MapCoordsLabel.Visible)
                MapCoordsLabel.Text = $"{map.Title} ({User.CurrentLocation.X}, {User.CurrentLocation.Y})";

            int maxHp = Math.Max(1, User.Stats[Stat.HP]);
            int maxMp = Math.Max(1, User.Stats[Stat.MP]);
            _vitalOrb.ShowPrefix = Settings.HPView;
            _vitalOrb.SetVitals(User.HP, maxHp, User.MP, maxMp, HPOnly);

            HealthLabel.Text = $"HP {User.HP}/{maxHp}";
            ManaLabel.Text = HPOnly ? string.Empty : $"MP {User.MP}/{maxMp}";

            LevelLabel.Text = User.Level.ToString();
            CharacterName.Text = User.Name;

            double expPct = User.MaxExperience > 0 ? Math.Clamp(User.Experience / (double)User.MaxExperience, 0, 1) : 0;
            _xpBar.Ratio = (float)expPct;
            ExperienceLabel.Text = $"EXP  {expPct * 100:0.##}%   ({User.Experience:N0} / {User.MaxExperience:N0})";

            int freeSlots = User.Inventory.Count(t => t == null);
            int remWeight = MapObject.User.Stats[Stat.BagWeight] - MapObject.User.CurrentBagWeight;
            _weightBadge.Text = remWeight.ToString();
            _weightBadge.SecondaryText = freeSlots.ToString();
            WeightLabel.Text = remWeight.ToString();
            SpaceLabel.Text = freeSlots.ToString();

            _goldBadge.Text = GameScene.Gold.ToString("###,###,##0");
            GoldLabel.Text = string.Empty;
        }
    }
    public sealed class ChatDialog : MirImageControl
    {
        public List<ChatHistory> FullHistory = new List<ChatHistory>();
        public List<ChatHistory> History = new List<ChatHistory>();
        public List<MirRichTextLine> ChatLines = new List<MirRichTextLine>();

        public List<ChatItem> LinkedItems = new List<ChatItem>();

        public MirButton HomeButton, UpButton, EndButton, DownButton, PositionBar;
        public MirImageControl CountBar;
        public MirTextBox ChatTextBox;
        public Font ChatFont = new Font(Settings.FontName, 8F);
        public string LastPM = string.Empty;

        public int StartIndex, LineCount = 4, WindowSize;
        public string ChatPrefix = "";

        public bool Transparent;

        public ChatDialog()
        {
            int cw = Settings.Resolution != 800 ? 480 : 380;
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Size = new Size(cw, 74);
            Location = new Point(GameScene.Scene.MainDialog.Location.X + 130, Settings.ScreenHeight - 180);
            PixelDetect = false;

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiKit.DefaultTheme, "inset", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height,
                    opacity: Transparent ? 0.48f : 0.82f);
                if (ChatTextBox != null && ChatTextBox.Visible)
                {
                    UiKit.DrawNineSlice(UiKit.DefaultTheme, "input_focus",
                        DisplayLocation.X + 2, DisplayLocation.Y + Size.Height - 20, Size.Width - 4, 19);
                }
            };

            KeyPress += ChatPanel_KeyPress;
            KeyDown += ChatPanel_KeyDown;
            MouseWheel += ChatPanel_MouseWheel;

            ChatTextBox = new MirTextBox
            {
                BackColour = Color.Transparent,
                ForeColour = Color.FromArgb(248, 242, 224),
                Parent = this,
                Size = new Size(cw - 14, 15),
                Location = new Point(7, 56),
                MaxLength = Globals.MaxChatLength,
                Visible = false,
                Font = ChatFont,
            };
            ChatTextBox.TextBox.KeyPress += ChatTextBox_KeyPress;
            ChatTextBox.TextBox.KeyDown += ChatTextBox_KeyDown;
            ChatTextBox.TextBox.KeyUp += ChatTextBox_KeyUp;

            int sx = cw - 17;
            HomeButton = UiKitSkin.CreateButton(this, new Point(sx, 2), new Size(15, 14), "⤒", MirButtonVariant.Slim, () =>
            {
                if (StartIndex == 0) return;
                StartIndex = 0;
                Update();
            });
            HomeButton.Visible = false;

            UpButton = UiKitSkin.CreateButton(this, new Point(sx, 3), new Size(15, 15), "▲", MirButtonVariant.Slim, () =>
            {
                if (StartIndex == 0) return;
                StartIndex--;
                Update();
            });
            DownButton = UiKitSkin.CreateButton(this, new Point(sx, 56), new Size(15, 15), "▼", MirButtonVariant.Slim, () =>
            {
                if (StartIndex == History.Count - 1) return;
                StartIndex++;
                Update();
            });
            EndButton = UiKitSkin.CreateButton(this, new Point(sx, 56), new Size(15, 14), "⤓", MirButtonVariant.Slim, () =>
            {
                if (StartIndex == History.Count - 1) return;
                StartIndex = History.Count - 1;
                Update();
            });
            EndButton.Visible = false;

            CountBar = new MirImageControl
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                Location = new Point(sx + 3, 20),
                Size = new Size(9, 14),
                NotControl = true,
            };

            PositionBar = UiKitSkin.CreateButton(this, new Point(sx, 20), new Size(15, 16), "", MirButtonVariant.Slim);
            PositionBar.Movable = true;
            PositionBar.Sound = SoundList.None;
            PositionBar.OnMoving += PositionBar_OnMoving;
        }

        public void SetChatText(string newText)
        {
            string newMsg = ChatTextBox.Text += newText;

            if (newMsg.Length > Globals.MaxChatLength) return;

            ChatTextBox.Text = newMsg;
            ChatTextBox.SetFocus();
            ChatTextBox.Visible = true;
            ChatTextBox.TextBox.SelectionLength = 0;
            ChatTextBox.TextBox.SelectionStart = ChatTextBox.Text.Length;
        }

        // debug bridge: send a chat/command line without keyboard input
        public void SendChat(string text)
        {
            ChatTextBox.Text = text;
            ChatTextBox_KeyPress(this, new KeyPressEventArgs((char)Keys.Enter));
        }

        private void ChatTextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            switch (e.KeyChar)
            {
                case (char)Keys.Enter:
                    e.Handled = true;
                    if (!string.IsNullOrEmpty(ChatTextBox.Text))
                    {
                        string msg = ChatTextBox.Text;

                        if (msg.ToUpper() == "@LEVELEFFECT")
                        {
                            Settings.LevelEffect = !Settings.LevelEffect;
                        }

                        if (msg.ToUpper() == "@TARGETDEAD")
                        {
                            Settings.TargetDead = !Settings.TargetDead;
                        }

                        Network.Enqueue(new C.Chat
                        {
                            Message = msg,
                            LinkedItems = new List<ChatItem>(LinkedItems)
                        });

                        if (ChatTextBox.Text[0] == '/')
                        {
                            string[] parts = ChatTextBox.Text.Split(' ');
                            if (parts.Length > 0)
                                LastPM = parts[0];
                        }
                    }
                    ChatTextBox.Visible = false;
                    ChatTextBox.Text = string.Empty;
                    LinkedItems.Clear();
                    break;
                case (char)Keys.Escape:
                    e.Handled = true;
                    ChatTextBox.Visible = false;
                    ChatTextBox.Text = string.Empty;
                    LinkedItems.Clear();
                    break;
            }
        }

        void PositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            int x = Size.Width - 17;
            int minY = 20;
            int maxY = Math.Max(minY, DownButton.Location.Y - PositionBar.Size.Height - 2);
            int y = Math.Clamp(PositionBar.Location.Y, minY, maxY);

            int range = Math.Max(1, maxY - minY);
            if (History.Count > 1)
            {
                int h = (int)((y - minY) / (range / (float)(History.Count - 1)));
                if (h != StartIndex)
                {
                    StartIndex = Math.Clamp(h, 0, History.Count - 1);
                    Update();
                }
            }

            PositionBar.Location = new Point(x, y);
        }

        public void ReceiveChat(string text, ChatType type)
        {
            Color foreColour, backColour = Color.Transparent;

            switch (type)
            {
                case ChatType.Hint:
                    foreColour = Color.FromArgb(132, 236, 152);
                    break;
                case ChatType.Announcement:
                    foreColour = Color.FromArgb(255, 228, 128);
                    GameScene.Scene.ChatNoticeDialog.ShowNotice(RegexFunctions.CleanChatString(text));
                    break;
                case ChatType.LineMessage:
                    foreColour = Color.FromArgb(148, 212, 255);
                    break;
                case ChatType.Shout:
                    foreColour = Color.FromArgb(255, 224, 96);
                    break;
                case ChatType.Shout2:
                    foreColour = Color.FromArgb(132, 240, 148);
                    break;
                case ChatType.Shout3:
                    foreColour = Color.FromArgb(218, 168, 255);
                    break;
                case ChatType.System:
                    foreColour = Color.FromArgb(255, 118, 108);
                    break;
                case ChatType.System2:
                    foreColour = Color.FromArgb(255, 148, 134);
                    break;
                case ChatType.Group:
                    foreColour = Color.FromArgb(255, 196, 118);
                    break;
                case ChatType.WhisperOut:
                    foreColour = Color.FromArgb(146, 206, 255);
                    break;
                case ChatType.WhisperIn:
                    foreColour = Color.FromArgb(108, 186, 255);
                    break;
                case ChatType.Guild:
                    foreColour = Color.FromArgb(124, 234, 142);
                    break;
                case ChatType.LevelUp:
                    foreColour = Color.FromArgb(255, 232, 118);
                    break;
                case ChatType.Relationship:
                    foreColour = Color.FromArgb(255, 142, 196);
                    break;
                case ChatType.Mentor:
                    foreColour = Color.FromArgb(204, 156, 255);
                    break;
                default:
                    foreColour = Color.FromArgb(238, 234, 224);
                    break;
            }

            List<string> chat = new List<string>();

            int chatWidth = Math.Max(140, Size.Width - 26);
            int index = 0;

            for (int i = 1; i < text.Length; i++)
            {
                if (i - index < 0) continue;

                if (TextRenderer.MeasureText(CMain.Graphics, text.Substring(index, i - index), ChatFont).Width > chatWidth)
                {
                    int offset = i - index;
                    int newIndex = i - 1;

                    var itemLinkMatches = RegexFunctions.ChatItemLinks.Matches(text.Substring(index)).Cast<Match>();

                    if (itemLinkMatches.Any())
                    {
                        var match = itemLinkMatches.SingleOrDefault(x => (x.Index < (i - index)) && (x.Index + x.Length > offset - 1));

                        if (match != null)
                        {
                            offset = match.Index;
                            newIndex = match.Index;
                        }
                    }

                    chat.Add(text.Substring(index, offset - 1));
                    index = newIndex;
                }
            }

            chat.Add(text.Substring(index, text.Length - index));

            if (StartIndex == History.Count - LineCount)
                StartIndex += chat.Count;

            for (int i = 0; i < chat.Count; i++)
                FullHistory.Add(new ChatHistory { Text = chat[i], BackColour = backColour, ForeColour = foreColour, Type = type });

            Update();
        }

        public void Update()
        {
            History = new List<ChatHistory>();

            for (int i = 0; i < FullHistory.Count; i++)
            {
                switch (FullHistory[i].Type)
                {
                    case ChatType.Normal:
                    case ChatType.LineMessage:
                        if (Settings.FilterNormalChat) continue;
                        break;
                    case ChatType.WhisperIn:
                    case ChatType.WhisperOut:
                        if (Settings.FilterWhisperChat) continue;
                        break;
                    case ChatType.Shout:
                    case ChatType.Shout2:
                    case ChatType.Shout3:
                        if (Settings.FilterShoutChat) continue;
                        break;
                    case ChatType.System:
                    case ChatType.System2:
                        if (Settings.FilterSystemChat) continue;
                        break;
                    case ChatType.Group:
                        if (Settings.FilterGroupChat) continue;
                        break;
                    case ChatType.Guild:
                        if (Settings.FilterGuildChat) continue;
                        break;
                }

                History.Add(FullHistory[i]);
            }

            for (int i = 0; i < ChatLines.Count; i++)
                ChatLines[i].Dispose();

            ChatLines.Clear();

            if (StartIndex >= History.Count) StartIndex = History.Count - 1;
            if (StartIndex < 0) StartIndex = 0;

            if (History.Count > 1)
            {
                int minY = 20;
                int maxY = Math.Max(minY, DownButton.Location.Y - PositionBar.Size.Height - 2);
                int h = (int)(((maxY - minY) / (float)(History.Count - 1)) * StartIndex);
                PositionBar.Location = new Point(Size.Width - 17, minY + h);
            }

            int y = 4;
            int chatLineWidth = Math.Max(100, Size.Width - 26);

            for (int i = StartIndex; i < History.Count; i++)
            {
                string currentLine = History[i].Text ?? string.Empty;
                Color baseColor = History[i].ForeColour;

                var spans = new List<RichTextSpan>();
                int cursor = 0;

                foreach (Match match in RegexFunctions.ChatItemLinks.Matches(currentLine).Cast<Match>().OrderBy(o => o.Index))
                {
                    if (match.Index < cursor)
                        continue;

                    if (match.Index > cursor)
                        spans.Add(new RichTextSpan { Text = currentLine.Substring(cursor, match.Index - cursor), Color = baseColor });

                    string[] values = match.Groups[1].Captures[0].Value.Split('/');
                    string itemName = values[0];
                    UserItem linkedItem = values.Length > 1 && ulong.TryParse(values[1], out ulong uniqueId)
                        ? GameScene.ChatItemList.FirstOrDefault(x => x.UniqueID == uniqueId)
                        : null;

                    if (linkedItem != null)
                    {
                        UserItem capturedItem = linkedItem;
                        spans.Add(new RichTextSpan
                        {
                            Text = itemName,
                            Color = Color.Blue,
                            HoverColor = Color.Red,
                            PressedColor = Color.Blue,
                            Sound = SoundList.ButtonC,
                            LinkTag = $"ITEM:{capturedItem.UniqueID}",
                            OnMouseLeave = () => GameScene.Scene.DisposeItemLabel(),
                            OnClick = () => GameScene.Scene.CreateItemLabel(capturedItem),
                        });
                    }
                    else
                    {
                        spans.Add(new RichTextSpan { Text = itemName, Color = baseColor });
                    }

                    cursor = match.Index + match.Length;
                }

                if (cursor < currentLine.Length)
                    spans.Add(new RichTextSpan { Text = currentLine.Substring(cursor), Color = baseColor });

                var lineControl = new MirRichTextLine
                {
                    BackColour = Color.Transparent,
                    Location = new Point(6, y),
                    Size = new Size(chatLineWidth, 14),
                    OutLine = true,
                    Parent = this,
                    Font = ChatFont,
                    CatchLineClick = true,
                };
                lineControl.MouseWheel += ChatPanel_MouseWheel;
                lineControl.OnLineClick = plain =>
                {
                    string[] parts = plain.Split(':', ' ');
                    if (parts.Length == 0) return;

                    string name = Regex.Replace(parts[0], "[^A-Za-z0-9]", "");
                    ChatTextBox.SetFocus();
                    ChatTextBox.Text = string.Format("/{0} ", name);
                    ChatTextBox.Visible = true;
                    ChatTextBox.TextBox.SelectionLength = 0;
                    ChatTextBox.TextBox.SelectionStart = ChatTextBox.Text.Length;
                };
                lineControl.SetSpans(spans);
                ChatLines.Add(lineControl);

                y += 13;
                if (i - StartIndex == LineCount - 1) break;
            }

        }


        private void ChatPanel_KeyDown(object sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Up:
                    if (StartIndex == 0) return;
                    StartIndex--;
                    break;
                case Keys.Home:
                    if (StartIndex == 0) return;
                    StartIndex = 0;
                    break;
                case Keys.Down:
                    if (StartIndex == History.Count - 1) return;
                    StartIndex++;
                    break;
                case Keys.End:
                    if (StartIndex == History.Count - 1) return;
                    StartIndex = History.Count - 1;
                    break;
                case Keys.PageUp:
                    if (StartIndex == 0) return;
                    StartIndex -= LineCount;
                    break;
                case Keys.PageDown:
                    if (StartIndex == History.Count - 1) return;
                    StartIndex += LineCount;
                    break;
                default:
                    return;
            }
            Update();
            e.Handled = true;
        }
        private void ChatPanel_KeyPress(object sender, KeyPressEventArgs e)
        {
            switch (e.KeyChar)
            {
                case '@':
                case '!':
                case ' ':
                case (char)Keys.Enter:
                    ChatTextBox.SetFocus();
                    if (e.KeyChar == '!') ChatTextBox.Text = "!";
                    if (e.KeyChar == '@') ChatTextBox.Text = "@";
                    if (ChatPrefix != "") ChatTextBox.Text = ChatPrefix;

                    ChatTextBox.Visible = true;
                    ChatTextBox.TextBox.SelectionLength = 0;
                    ChatTextBox.TextBox.SelectionStart = ChatTextBox.Text.Length;
                    e.Handled = true;
                    break;
                case '/':
                    ChatTextBox.SetFocus();
                    ChatTextBox.Text = LastPM + " ";
                    ChatTextBox.Visible = true;
                    ChatTextBox.TextBox.SelectionLength = 0;
                    ChatTextBox.TextBox.SelectionStart = ChatTextBox.Text.Length;
                    e.Handled = true;
                    break;
            }
        }
        private void ChatPanel_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (StartIndex == 0 && count >= 0) return;
            if (StartIndex == History.Count - 1 && count <= 0) return;

            StartIndex -= count;
            Update();
        }
        private void ChatTextBox_KeyUp(object sender, KeyEventArgs e)
        {
            CMain.Shift = e.Shift;
            CMain.Alt = e.Alt;
            CMain.Ctrl = e.Control;

            switch (e.KeyCode)
            {
                case Keys.F1:
                case Keys.F2:
                case Keys.F3:
                case Keys.F4:
                case Keys.F5:
                case Keys.F6:
                case Keys.F7:
                case Keys.F8:
                case Keys.F9:
                case Keys.F10:
                case Keys.F11:
                case Keys.F12:
                case Keys.Tab:
                    CMain.CMain_KeyUp(sender, e);
                    break;

            }
        }
        private void ChatTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            CMain.Shift = e.Shift;
            CMain.Alt = e.Alt;
            CMain.Ctrl = e.Control;

            switch (e.KeyCode)
            {
                case Keys.F1:
                case Keys.F2:
                case Keys.F3:
                case Keys.F4:
                case Keys.F5:
                case Keys.F6:
                case Keys.F7:
                case Keys.F8:
                case Keys.F9:
                case Keys.F10:
                case Keys.F11:
                case Keys.F12:
                case Keys.Tab:
                    CMain.CMain_KeyDown(sender, e);
                    break;

            }
        }


        public void ChangeSize()
        {
            if (++WindowSize >= 3) WindowSize = 0;

            int y = DisplayRectangle.Bottom;
            int cw = Size.Width;
            int sx = cw - 17;
            switch (WindowSize)
            {
                case 0:
                    LineCount = 4;
                    Size = new Size(cw, 74);
                    break;
                case 1:
                    LineCount = 7;
                    Size = new Size(cw, 114);
                    break;
                case 2:
                    LineCount = 11;
                    Size = new Size(cw, 168);
                    break;
            }

            DownButton.Location = new Point(sx, Size.Height - 18);
            EndButton.Location = new Point(sx, Size.Height - 18);
            ChatTextBox.Location = new Point(7, Size.Height - 18);
            Location = new Point(Location.X, y - Size.Height);

            UpdateBackground();
            Update();
        }

        public void UpdateBackground()
        {
            Redraw();
        }

        public class ChatHistory
        {
            public string Text;
            public Color ForeColour, BackColour;
            public ChatType Type;
        }
    }
    public sealed class ChatControlBar : MirImageControl
    {
        public MirButton SizeButton, SettingsButton, NormalButton, ShoutButton, WhisperButton, LoverButton, MentorButton, GroupButton, GuildButton, ReportButton, TradeButton;

        public ChatControlBar()
        {
            int cw = Settings.Resolution != 800 ? 480 : 380;
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Size = new Size(cw, 22);
            Location = new Point(GameScene.Scene.MainDialog.Location.X + 130, GameScene.Scene.ChatDialog.Location.Y - 22);

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiKit.DefaultTheme, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, opacity: 0.88f);
            };

            int bx = 4;
            int bw = Settings.Resolution != 800 ? 40 : 34;
            const int bh = 18;

            NormalButton = UiKitSkin.CreateButton(this, new Point(bx, 2), new Size(bw, bh), UiKitSkin.L("综合", "All"), MirButtonVariant.Slim, () => ToggleChatFilter("All"));
            NormalButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_All);
            bx += bw + 2;

            ShoutButton = UiKitSkin.CreateButton(this, new Point(bx, 2), new Size(bw, bh), UiKitSkin.L("喊话", "Sht"), MirButtonVariant.Slim, () => ToggleChatFilter("Shout"));
            ShoutButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Short);
            bx += bw + 2;

            WhisperButton = UiKitSkin.CreateButton(this, new Point(bx, 2), new Size(bw, bh), UiKitSkin.L("私聊", "PM"), MirButtonVariant.Slim, () => ToggleChatFilter("Whisper"));
            WhisperButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Whisper);
            bx += bw + 2;

            GroupButton = UiKitSkin.CreateButton(this, new Point(bx, 2), new Size(bw, bh), UiKitSkin.L("组队", "Grp"), MirButtonVariant.Slim, () => ToggleChatFilter("Group"));
            GroupButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Group);
            bx += bw + 2;

            GuildButton = UiKitSkin.CreateButton(this, new Point(bx, 2), new Size(bw, bh), UiKitSkin.L("行会", "Gld"), MirButtonVariant.Slim, () =>
            {
                Settings.ShowGuildChat = !Settings.ShowGuildChat;
                ToggleChatFilter("Guild");
            });
            GuildButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Guild);
            bx += bw + 2;

            LoverButton = UiKitSkin.CreateButton(this, new Point(bx, 2), new Size(bw, bh), UiKitSkin.L("伴侣", "Lov"), MirButtonVariant.Slim, () => ToggleChatFilter("Lover"));
            LoverButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Lover);
            bx += bw + 2;

            MentorButton = UiKitSkin.CreateButton(this, new Point(bx, 2), new Size(bw, bh), UiKitSkin.L("师徒", "Mnt"), MirButtonVariant.Slim, () => ToggleChatFilter("Mentor"));
            MentorButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Mentor);
            bx += bw + 2;

            TradeButton = UiKitSkin.CreateButton(this, new Point(bx, 2), new Size(bw, bh), UiKitSkin.L("交易", "Trd"), MirButtonVariant.Slim, () => Network.Enqueue(new C.TradeRequest()));
            TradeButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.TradeKey, CMain.InputKeys.GetKey(KeybindOptions.Trade));

            ReportButton = UiKitSkin.CreateButton(this, new Point(cw - 134, 2), new Size(40, bh), UiKitSkin.L("举报", "Rpt"), MirButtonVariant.Slim, () =>
            {
                GameScene.Scene.ReportDialog.Visible = !GameScene.Scene.ReportDialog.Visible;
            });
            ReportButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Report);
            ReportButton.Visible = false;

            SizeButton = UiKitSkin.CreateButton(this, new Point(cw - 92, 2), new Size(42, bh), UiKitSkin.L("尺寸", "Size"), MirButtonVariant.Slim, () =>
            {
                GameScene.Scene.ChatDialog.ChangeSize();
                Location = new Point(Location.X, GameScene.Scene.ChatDialog.DisplayRectangle.Top - Size.Height);
            });
            SizeButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Size);

            SettingsButton = UiKitSkin.CreateButton(this, new Point(cw - 46, 2), new Size(42, bh), UiKitSkin.L("过滤", "Opt"), MirButtonVariant.Slim, () =>
            {
                if (GameScene.Scene.ChatOptionDialog.Visible)
                    GameScene.Scene.ChatOptionDialog.Hide();
                else
                    GameScene.Scene.ChatOptionDialog.Show();
            });
            SettingsButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ChatSettings);

            ToggleChatFilter("All");
        }

        public void ToggleChatFilter(string chatFilter)
        {
            NormalButton.UiKitSelected = false;
            ShoutButton.UiKitSelected = false;
            WhisperButton.UiKitSelected = false;
            LoverButton.UiKitSelected = false;
            MentorButton.UiKitSelected = false;
            GroupButton.UiKitSelected = false;
            GuildButton.UiKitSelected = false;

            GameScene.Scene.ChatDialog.ChatPrefix = "";

            switch (chatFilter)
            {
                case "All":
                    NormalButton.UiKitSelected = true;
                    GameScene.Scene.ChatDialog.ChatPrefix = "";
                    break;
                case "Shout":
                    ShoutButton.UiKitSelected = true;
                    GameScene.Scene.ChatDialog.ChatPrefix = "!";
                    break;
                case "Whisper":
                    WhisperButton.UiKitSelected = true;
                    GameScene.Scene.ChatDialog.ChatPrefix = "/";
                    break;
                case "Group":
                    GroupButton.UiKitSelected = true;
                    GameScene.Scene.ChatDialog.ChatPrefix = "!!";
                    break;
                case "Guild":
                    GuildButton.UiKitSelected = true;
                    GameScene.Scene.ChatDialog.ChatPrefix = "!~";
                    break;
                case "Lover":
                    LoverButton.UiKitSelected = true;
                    GameScene.Scene.ChatDialog.ChatPrefix = ":)";
                    break;
                case "Mentor":
                    MentorButton.UiKitSelected = true;
                    GameScene.Scene.ChatDialog.ChatPrefix = "!#";
                    break;
            }
        }
    }

    public sealed class SkillBarDialog : MirImageControl
    {
        private readonly MirButton _switchBindsButton;
        private int _displayPage;

        public bool AltBind;
        public bool HasSkill = false;
        public byte BarIndex;

        public MirImageControl[] Cells = new MirImageControl[8];
        public MirLabel[] KeyNameLabels = new MirLabel[8];
        public MirLabel BindNumberLabel = new MirLabel();

        public MirImageControl[] CoolDowns = new MirImageControl[8];

        private int ActivePageIndex => BarIndex == 0 ? _displayPage : BarIndex;

        public SkillBarDialog()
        {
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Size = new Size(404, 46);
            Movable = true;
            Sort = true;
            Location = GetDockedLocation();
            Visible = true;

            BeforeDraw += MagicKeyDialog_BeforeDraw;

            _switchBindsButton = UiKitSkin.CreateButton(this, new Point(8, 5), new Size(28, 36), "1", MirButtonVariant.Slim, () =>
            {
                if (BarIndex == 0)
                    _displayPage = _displayPage == 0 ? 1 : 0;
                Update();
            });
            _switchBindsButton.Hint = UiKitSkin.L("点击切换技能栏第 1/2 页 (F1-F8 / Ctrl+F1-F8)", "Click to toggle Skill Bar Page 1/2 (F1-F8 / Ctrl+F1-F8)");

            for (var i = 0; i < Cells.Length; i++)
            {
                int slotX = 44 + i * 45;
                Cells[i] = new MirImageControl
                {
                    Index = -1,
                    Library = Libraries.MagIcon,
                    DrawImage = false,
                    DrawControlTexture = false,
                    BackColour = Color.Transparent,
                    Parent = this,
                    Size = new Size(38, 36),
                    Location = new Point(slotX, 5),
                };
                int j = i + 1;
                Cells[i].Click += (o, e) =>
                {
                    GameScene.Scene.UseSpell(j + (8 * ActivePageIndex));
                };

                CoolDowns[i] = new MirImageControl
                {
                    Library = Libraries.Prguse2,
                    Parent = this,
                    Location = new Point(slotX + 3, 7),
                    NotControl = true,
                    UseOffSet = true,
                    Opacity = 0.6F
                };
            }

            BindNumberLabel = new MirLabel
            {
                Text = "1",
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                Parent = this,
                Location = new Point(8, 5),
                Size = new Size(28, 36),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Visible = false,
                NotControl = true
            };

            for (var i = 0; i < KeyNameLabels.Length; i++)
            {
                int slotX = 44 + i * 45;
                KeyNameLabels[i] = new MirLabel
                {
                    Text = "F" + (i + 1),
                    Font = new Font(Settings.FontName, 7F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(255, 228, 134),
                    OutLine = true,
                    Parent = this,
                    Location = new Point(slotX + 3, 6),
                    Size = new Size(34, 13),
                    NotControl = true
                };
            }
            OnMoving += SkillBar_OnMoving;
        }

        public Point GetDockedLocation()
        {
            int mainX = GameScene.Scene?.MainDialog?.Location.X ?? 0;
            if (BarIndex == 0)
                return new Point(mainX + 130, Settings.ScreenHeight - 74);
            return new Point(mainX + 130, Settings.ScreenHeight - 124);
        }

        private void SkillBar_OnMoving(object sender, MouseEventArgs e)
        {
            if (BarIndex * 2 >= Settings.SkillbarLocation.Length) return;
            Settings.SkillbarLocation[BarIndex, 0] = this.Location.X;
            Settings.SkillbarLocation[BarIndex, 1] = this.Location.Y;
        }

        private string GetKey(int barindex, int i)
        {
            //KeybindOptions Type = KeybindOptions.Bar1Skill1;
            if ((barindex == 0) && (i == 1))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill1);
            if ((barindex == 0) && (i == 2))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill2);
            if ((barindex == 0) && (i == 3))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill3);
            if ((barindex == 0) && (i == 4))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill4);
            if ((barindex == 0) && (i == 5))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill5);
            if ((barindex == 0) && (i == 6))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill6);
            if ((barindex == 0) && (i == 7))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill7);
            if ((barindex == 0) && (i == 8))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill8);
            if ((barindex == 1) && (i == 1))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill1);
            if ((barindex == 1) && (i == 2))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill2);
            if ((barindex == 1) && (i == 3))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill3);
            if ((barindex == 1) && (i == 4))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill4);
            if ((barindex == 1) && (i == 5))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill5);
            if ((barindex == 1) && (i == 6))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill6);
            if ((barindex == 1) && (i == 7))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill7);
            if ((barindex == 1) && (i == 8))
                return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill8);
            return "";
        }


        void MagicKeyDialog_BeforeDraw(object sender, EventArgs e)
        {
            if (!Visible) return;
            UiKit.DrawNineSlice(UiKit.DefaultTheme, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, opacity: 0.94f);
            for (int i = 0; i < Cells.Length; i++)
            {
                int sx = DisplayLocation.X + 44 + i * 45;
                int sy = DisplayLocation.Y + 5;
                bool hovered = Cells[i] != null && MouseControl == Cells[i];
                bool filled = Cells[i] != null && Cells[i].Index >= 0;
                string slotPart = hovered ? "slot_hover" : (filled && i == 0 ? "slot_selected" : "slot_bg");
                UiKit.DrawNineSlice(UiKit.DefaultTheme, slotPart, sx, sy, 38, 36);

                if (filled && Libraries.MagIcon != null)
                {
                    int idx = Cells[i].Index;
                    if (Libraries.MagIcon.TryGetAtlasFrameRegion(idx, out var tex, out var fr, out float _))
                    {
                        DXManager.DrawAtlas(tex, fr, new Microsoft.Xna.Framework.Rectangle(sx + 3, sy + 3, 32, 30), Color.White, 1f, useLinear: true);
                    }
                    else
                    {
                        var sz = Libraries.MagIcon.GetSize(idx);
                        Libraries.MagIcon.Draw(idx, new Point(sx + (38 - sz.Width) / 2, sy + (36 - sz.Height) / 2), Color.White, false);
                    }
                }
            }
        }

        public void Update()
        {
            HasSkill = false;
            if (GameScene.User != null)
            {
                foreach (var m in GameScene.User.Magics)
                {
                    if ((m.Key < (ActivePageIndex * 8) + 1) || (m.Key > ((ActivePageIndex + 1) * 8))) continue;
                    HasSkill = true;
                }
            }

            if (!Visible) return;
            _switchBindsButton.Text = (ActivePageIndex + 1).ToString();
            BindNumberLabel.Text = (ActivePageIndex + 1).ToString();

            int offset = ActivePageIndex * 8;
            for (var i = 1; i <= 8; i++)
            {
                Cells[i - 1].Index = -1;
                string key = GetKey(ActivePageIndex, i);
                string shortKey = ActivePageIndex == 0 ? $"F{i}" : $"C{i}";
                KeyNameLabels[i - 1].Text = shortKey;
                Cells[i - 1].Hint = UiKitSkin.L($"快捷技能位 {key}（打开技能界面 F11 绑定技能）", $"Quick Skill Slot {key} (press F11 to bind a skill)");

                if (GameScene.User == null) continue;
                foreach (var m in GameScene.User.Magics)
                {
                    if (m.Key != i + offset) continue;
                    HasSkill = true;
                    ClientMagic magic = MapObject.User?.GetMagic(m.Spell);
                    if (magic == null) continue;

                    Cells[i - 1].Index = magic.Icon * 2;
                    Cells[i - 1].Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SkillMpCooldownKey), magic.Name,
                        (magic.BaseCost + (magic.LevelCost * magic.Level)), Functions.PrintTimeSpanFromMilliSeconds(magic.Delay), key);
                }
            }
        }


        public void Process()
        {
            ProcessSkillDelay();
        }

        private void ProcessSkillDelay()
        {
            if (!Visible || GameScene.User == null) return;

            int offset = ActivePageIndex * 8;

            for (int i = 0; i < Cells.Length; i++)
            {
                bool activeCd = false;
                foreach (var magic in GameScene.User.Magics)
                {
                    if (magic.Key != i + offset + 1) continue;

                    int totalFrames = 22;
                    long timeLeft = magic.CastTime + magic.Delay - CMain.Time;

                    if (timeLeft < 100 || magic.Delay <= 0)
                        continue;

                    int delayPerFrame = Math.Max(1, (int)(magic.Delay / totalFrames));
                    int startFrame = Math.Clamp(totalFrames - (int)(timeLeft / delayPerFrame), 0, totalFrames - 1);

                    if (CMain.Time <= magic.CastTime + magic.Delay)
                    {
                        CoolDowns[i].Visible = true;
                        CoolDowns[i].Index = 1260 + startFrame;
                        activeCd = true;
                    }
                }
                if (!activeCd && CoolDowns[i] != null)
                    CoolDowns[i].Visible = false;
            }
        }

        public override void Show()
        {
            // Bar 0 is the primary docked HUD spell bar and stays visible whenever Settings.SkillBar is enabled.
            // Bar 1 is redundant while Bar 0 toggles between Page 1 & Page 2 cleanly in place.
            if (BarIndex > 0)
            {
                Visible = false;
                return;
            }
            if (Visible) return;
            Settings.SkillBar = true;
            Visible = true;
            Update();
        }

        public override void Hide()
        {
            if (!Visible) return;
            Settings.SkillBar = false;
            Visible = false;
        }
    }

    public sealed class MiniMapDialog : MirImageControl
    {
        public MirImageControl LightSetting, NewMail;
        public MirButton ToggleButton, BigMapButton, MailButton;
        public MirLabel LocationLabel, MapNameLabel;
        private float _fade = 1F;
        private bool _bigMode = true;

        public MirLabel AModeLabel, PModeLabel;

        public List<MirLabel> QuestIcons = new List<MirLabel>();

        public MiniMapDialog()
        {
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Size = new Size(146, 166);
            Location = new Point(Settings.ScreenWidth - 150, 4);
            PixelDetect = false;

            BeforeDraw += MiniMap_BeforeDraw;
            AfterDraw += MiniMapDialog_AfterDraw;

            MapNameLabel = new MirLabel
            {
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Parent = this,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                Size = new Size(116, 20),
                Location = new Point(6, 4),
                NotControl = true,
            };

            ToggleButton = UiKitSkin.CreateButton(this, new Point(122, 4), new Size(19, 19), "−", MirButtonVariant.Slim, Toggle);
            ToggleButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MiniMapKey, CMain.InputKeys.GetKey(KeybindOptions.Minimap));

            MailButton = UiKitSkin.CreateButton(this, new Point(6, 141), new Size(28, 19), UiKitSkin.L("信", "M"), MirButtonVariant.Slim, () => GameScene.Scene.MailListDialog.Toggle());
            MailButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Mail);

            NewMail = new MirImageControl
            {
                Index = 544,
                Location = new Point(22, 139),
                Parent = this,
                Library = Libraries.Prguse,
                Visible = false,
                NotControl = true
            };

            BigMapButton = UiKitSkin.CreateButton(this, new Point(36, 141), new Size(32, 19), UiKitSkin.L("图", "Map"), MirButtonVariant.Slim, () => GameScene.Scene.BigMapDialog.Toggle());
            BigMapButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BigMapKey, CMain.InputKeys.GetKey(KeybindOptions.Bigmap));

            LocationLabel = new MirLabel
            {
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Parent = this,
                Font = new Font(Settings.FontName, 7.8F),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                Size = new Size(56, 19),
                Location = new Point(69, 141),
                NotControl = true,
            };

            LightSetting = new MirImageControl
            {
                Index = 2093,
                Library = Libraries.Prguse,
                Parent = this,
                Location = new Point(124, 141),
            };

            AModeLabel = new MirLabel
            {
                AutoSize = true,
                ForeColour = Color.Yellow,
                OutLineColour = Color.Black,
                Parent = this,
                Location = new Point(115, 125),
                Visible = false,
                NotControl = true,
            };

            PModeLabel = new MirLabel
            {
                AutoSize = true,
                ForeColour = Color.Yellow,
                OutLineColour = Color.Black,
                Parent = this,
                Location = new Point(230, 125),
                Visible = false,
                NotControl = true,
            };
        }

        private void MiniMapDialog_AfterDraw(object sender, EventArgs e)
        {

        }

        private void MiniMap_BeforeDraw(object sender, EventArgs e)
        {
            if (Visible)
            {
                UiKit.DrawNineSlice(UiKit.DefaultTheme, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, opacity: 0.94f);
                if (_bigMode && Size.Height > 60)
                    UiKit.DrawNineSlice(UiKit.DefaultTheme, "inset", DisplayLocation.X + 6, DisplayLocation.Y + 25, 134, 112);
            }

            // quest icons are pooled (see below) — disposing and recreating
            // their render targets every frame flashed on macOS
            int iconCount = 0;

            MapControl map = GameScene.Scene.MapControl;
            if (map == null) return;

            if (map.MiniMap == 0 && Size.Height > 60)
            {
                SetSmallMode();
            }
            else if (map.MiniMap > 0 && _bigMode && Size.Height <= 60)
            {
                SetBigMode();
            }

            if (map.MiniMap <= 0 || !_bigMode || Size.Height <= 60 || Libraries.MiniMap == null)
            {
                for (int i = 0; i < QuestIcons.Count; i++)
                    QuestIcons[i].Visible = false;
                return;
            }

            Rectangle viewRect = new Rectangle(0, 0, 128, 106);
            Point drawLocation = DisplayLocation;
            drawLocation.Offset(9, 28);

            Size miniMapSize = Libraries.MiniMap.GetSize(map.MiniMap);
            float scaleX = miniMapSize.Width / (float)map.Width;
            float scaleY = miniMapSize.Height / (float)map.Height;

            viewRect.Location = new Point(
                (int)(scaleX * MapObject.User.CurrentLocation.X) - viewRect.Width / 2,
                (int)(scaleY * MapObject.User.CurrentLocation.Y) - viewRect.Height / 2);

            //   viewRect.Location = viewRect.Location.Subtract(1, 1);
            if (viewRect.Right >= miniMapSize.Width)
                viewRect.X = miniMapSize.Width - viewRect.Width;
            if (viewRect.Bottom >= miniMapSize.Height)
                viewRect.Y = miniMapSize.Height - viewRect.Height;

            if (viewRect.X < 0) viewRect.X = 0;
            if (viewRect.Y < 0) viewRect.Y = 0;

            Libraries.MiniMap.Draw(map.MiniMap, viewRect, drawLocation, Color.FromArgb(255, 255, 255), _fade);


            int startPointX = (int)(viewRect.X / scaleX);
            int startPointY = (int)(viewRect.Y / scaleY);

            foreach (var ob in MapControl.Objects.Values)
            {
                if (ob.Race == ObjectType.Item || ob.Dead || ob.Race == ObjectType.Spell || ob.Sneaking) continue;
                float x = ((ob.CurrentLocation.X - startPointX) * scaleX) + drawLocation.X;
                float y = ((ob.CurrentLocation.Y - startPointY) * scaleY) + drawLocation.Y;

                Color colour;

                if ((GroupDialog.GroupList.Contains(ob.Name) && MapObject.User != ob) || ob.Name.EndsWith(string.Format("({0})", MapObject.User.Name)))
                    colour = Color.FromArgb(0, 0, 255);
                else
                    if (ob is PlayerObject)
                {
                    colour = Color.FromArgb(255, 255, 255);
                }
                else if (ob is NPCObject || ob.AI == 6)
                {
                    colour = Color.FromArgb(0, 255, 50);
                }
                else
                    colour = Color.FromArgb(255, 0, 0);

                DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 2, 2), new Vector3((float)(x - 0.5), (float)(y - 0.5), 0.0F), colour);

                #region NPC Quest Icons

                if (ob is NPCObject npc && npc.GetAvailableQuests(true).Any())
                {
                    string text = "";
                    Color color = Color.Empty;

                    switch (npc.QuestIcon)
                    {
                        case QuestIcon.ExclamationBlue:
                            color = Color.DodgerBlue;
                            text = "!";
                            break;
                        case QuestIcon.ExclamationYellow:
                            color = Color.Yellow;
                            text = "!";
                            break;
                        case QuestIcon.ExclamationGreen:
                            color = Color.Green;
                            text = "!";
                            break;
                        case QuestIcon.QuestionBlue:
                            color = Color.DodgerBlue;
                            text = "?";
                            break;
                        case QuestIcon.QuestionWhite:
                            color = Color.White;
                            text = "?";
                            break;
                        case QuestIcon.QuestionYellow:
                            color = Color.Yellow;
                            text = "?";
                            break;
                        case QuestIcon.QuestionGreen:
                            color = Color.Green;
                            text = "?";
                            break;
                    }

                    // reuse pooled icons — creating fresh render targets every
                    // frame churned GL resources and flashed on macOS
                    MirLabel icon;
                    if (QuestIcons.Count > iconCount)
                    {
                        icon = QuestIcons[iconCount];
                        icon.Text = text;
                        icon.ForeColour = color;
                        icon.Location = new Point((int)(x - Settings.ScreenWidth + GameScene.Scene.MiniMapDialog.Size.Width) - 6, (int)(y) - 10);
                        icon.Visible = true;
                    }
                    else
                    {
                        icon = new MirLabel
                        {
                            AutoSize = true,
                            Parent = GameScene.Scene.MiniMapDialog,
                            Font = new Font(Settings.FontName, 9f, FontStyle.Bold),
                            DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                            Text = text,
                            ForeColour = color,
                            Location = new Point((int)(x - Settings.ScreenWidth + GameScene.Scene.MiniMapDialog.Size.Width) - 6, (int)(y) - 10),
                            NotControl = true,
                            Visible = true,
                            Modal = true
                        };
                        QuestIcons.Add(icon);
                    }
                    iconCount++;
                }

                #endregion

            }

            // hide pooled icons that no longer correspond to a quest NPC
            for (int i = iconCount; i < QuestIcons.Count; i++)
                QuestIcons[i].Visible = false;
        }

        public void Toggle()
        {
            if (_fade == 0F)
            {
                _bigMode = true;
                SetBigMode();
                _fade = 1F;
            }
            //else if(_fade == 1F)
            //{
            //    _bigMode = true;
            //    SetBigMode();
            //    _fade = 0.8F;
            //}
            else
            {
                _bigMode = false;
                SetSmallMode();
                _fade = 0;
            }

            Redraw();
        }

        private void SetSmallMode()
        {
            Size = new Size(146, 52);
            ToggleButton.Text = "+";
            int y = Size.Height - 24;
            MailButton.Location = new Point(6, y);
            NewMail.Location = new Point(22, y - 2);
            BigMapButton.Location = new Point(36, y);
            LocationLabel.Location = new Point(69, y);
            LightSetting.Location = new Point(124, y);

            if (GameScene.Scene?.DuraStatusPanel != null)
                GameScene.Scene.DuraStatusPanel.Location = new Point(Location.X + Size.Width - 46, Location.Y + Size.Height + 2);
        }

        private void SetBigMode()
        {
            Size = new Size(146, 166);
            ToggleButton.Text = "−";
            int y = Size.Height - 25;
            MailButton.Location = new Point(6, y);
            NewMail.Location = new Point(22, y - 2);
            BigMapButton.Location = new Point(36, y);
            LocationLabel.Location = new Point(69, y);
            LightSetting.Location = new Point(124, y);

            if (GameScene.Scene?.DuraStatusPanel != null)
                GameScene.Scene.DuraStatusPanel.Location = new Point(Location.X + Size.Width - 46, Location.Y + Size.Height + 2);
        }

        public void Process()
        {
            MapControl map = GameScene.Scene.MapControl;
            if (map == null) return;

            MapNameLabel.Text = map.Title;
            LocationLabel.Text = Functions.PointToString(MapObject.User.CurrentLocation);

            GameScene.Scene.MainDialog.SModeLabel.Location = new Point((GameScene.Scene.MiniMapDialog.Location.X - 3) - GameScene.Scene.MainDialog.Location.X,
            (GameScene.Scene.MiniMapDialog.Size.Height + 150) - Settings.ScreenHeight);
            GameScene.Scene.MainDialog.AModeLabel.Location = new Point((GameScene.Scene.MiniMapDialog.Location.X - 3) - GameScene.Scene.MainDialog.Location.X,
            (GameScene.Scene.MiniMapDialog.Size.Height + 165) - Settings.ScreenHeight);
            GameScene.Scene.MainDialog.PModeLabel.Location = new Point((GameScene.Scene.MiniMapDialog.Location.X - 3) - GameScene.Scene.MainDialog.Location.X,
            (GameScene.Scene.MiniMapDialog.Size.Height + 180) - Settings.ScreenHeight);

            if (GameScene.Scene.NewMail)
            {
                double time = (CMain.Time) / 100D;

                if (Math.Round(time) % 10 < 5 || GameScene.Scene.NewMailCounter >= 10)
                {
                    NewMail.Visible = true;
                }
                else
                {
                    if (NewMail.Visible)
                    {
                        GameScene.Scene.NewMailCounter++;
                    }

                    NewMail.Visible = false;
                }
            }
            else
            {
                NewMail.Visible = false;
            }
        }
    }
    public sealed class InspectDialog : MirImageControl
    {
        public static UserItem[] Items = new UserItem[14];
        public static uint InspectID;

        public string Name;
        public string GuildName;
        public string GuildRank;
        public MirClass Class;
        public MirGender Gender;
        public byte Hair;
        public ushort Level;
        public string LoverName;
        public bool AllowObserve;

        public MirButton CloseButton, GroupButton, FriendButton, MailButton, TradeButton, LoverButton, ObserveButton;
        public MirImageControl CharacterPage, ClassImage;
        public MirLabel NameLabel;
        public MirLabel GuildLabel, LoverLabel;



        public MirItemCell
            WeaponCell,
            ArmorCell,
            HelmetCell,
            TorchCell,
            NecklaceCell,
            BraceletLCell,
            BraceletRCell,
            RingLCell,
            RingRCell,
            AmuletCell,
            BeltCell,
            BootsCell,
            StoneCell,
            MountCell;

        public InspectDialog()
        {
            const int w = 308, h = 468;
            Movable = true;
            Sort = true;
            Visible = false;
            Location = new Point(536, 36);

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("观察角色", "Inspect"), out NameLabel, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            var c = layout.Content;
            var f = layout.Footer;

            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            NameLabel.NotControl = false;
            NameLabel.Click += (o, e) =>
            {
                if (string.IsNullOrEmpty(Name)) return;
                GameScene.Scene.ChatDialog.ChatTextBox.SetFocus();
                GameScene.Scene.ChatDialog.ChatTextBox.Text = string.Format("/{0} ", Name);
                GameScene.Scene.ChatDialog.ChatTextBox.Visible = true;
                GameScene.Scene.ChatDialog.ChatTextBox.TextBox.SelectionLength = 0;
                GameScene.Scene.ChatDialog.ChatTextBox.TextBox.SelectionStart = Name.Length + 2;
            };

            _ = new MirSectionHeader { Parent = this, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, 22), Text = "" };
            GuildLabel = new MirLabel
            {
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Parent = this,
                Location = new Point(c.X + 10, c.Y + 5),
                Size = new Size(c.Width - 20, 20),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                NotControl = true,
            };

            ClassImage = new MirImageControl { Index = 100, Library = Libraries.Prguse, Parent = this, Visible = false, NotControl = true };
            LoverButton = new MirButton { Index = 604, Location = new Point(c.X + 10, c.Y + 6), Library = Libraries.Prguse, Parent = this, Sound = SoundList.None, Visible = false };

            int stageH = c.Height - 36;
            var inspectStage = new MirPaperdollStage
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 30),
                Size = new Size(c.Width - 8, stageH),
            };
            CharacterPage = new MirImageControl
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Location = inspectStage.Location,
                Size = inspectStage.Size,
            };
            CharacterPage.BeforeDraw += (o, e) =>
            {
                if (!CharacterPage.Visible) return;
                inspectStage.Female = Gender == MirGender.Female;
                inspectStage.CharacterClass = Class;
                inspectStage.HairIndex = Hair;
                inspectStage.HideHelmet = false;
                if (ArmorCell.Item != null)
                {
                    var realArmour = Functions.GetRealItem(ArmorCell.Item.Info, Level, Class, GameScene.ItemInfoList);
                    inspectStage.ArmourImage = realArmour.Image;
                    inspectStage.ArmourEffect = realArmour.Effect;
                }
                else
                {
                    inspectStage.ArmourImage = -1;
                    inspectStage.ArmourEffect = 0;
                }
                if (WeaponCell.Item != null)
                {
                    var realWeapon = Functions.GetRealItem(WeaponCell.Item.Info, Level, Class, GameScene.ItemInfoList);
                    inspectStage.WeaponImage = realWeapon.Image;
                }
                else
                {
                    inspectStage.WeaponImage = -1;
                }
                inspectStage.HelmetImage = HelmetCell.Item != null ? HelmetCell.Item.Info.Image : -1;
            };

            MirItemCell MakeInspectCell(EquipmentSlot slot, int x, int y) => new MirItemCell
            {
                ItemSlot = (int)slot,
                GridType = MirGridType.Inspect,
                Parent = CharacterPage,
                Size = new Size(38, 34),
                Location = new Point(x, y),
            };

            int rightColX = CharacterPage.Size.Width - 48;
            WeaponCell = MakeInspectCell(EquipmentSlot.Weapon, 10, 18);
            HelmetCell = MakeInspectCell(EquipmentSlot.Helmet, 10, 66);
            NecklaceCell = MakeInspectCell(EquipmentSlot.Necklace, 10, 114);
            BraceletLCell = MakeInspectCell(EquipmentSlot.BraceletL, 10, 162);
            RingLCell = MakeInspectCell(EquipmentSlot.RingL, 10, 210);

            ArmorCell = MakeInspectCell(EquipmentSlot.Armour, rightColX, 18);
            MountCell = MakeInspectCell(EquipmentSlot.Mount, rightColX, 66);
            AmuletCell = MakeInspectCell(EquipmentSlot.Amulet, rightColX, 114);
            BraceletRCell = MakeInspectCell(EquipmentSlot.BraceletR, rightColX, 162);
            RingRCell = MakeInspectCell(EquipmentSlot.RingR, rightColX, 210);

            int botY = stageH - 46;
            int botGap = (CharacterPage.Size.Width - 4 * 38) / 5;
            BeltCell = MakeInspectCell(EquipmentSlot.Belt, botGap, botY);
            BootsCell = MakeInspectCell(EquipmentSlot.Boots, botGap * 2 + 38, botY);
            StoneCell = MakeInspectCell(EquipmentSlot.Stone, botGap * 3 + 76, botY);
            TorchCell = MakeInspectCell(EquipmentSlot.Torch, botGap * 4 + 114, botY);

            int bw = (f.Width - 20) / 5;
            GroupButton = UiKitSkin.CreateButton(this, new Point(f.X + 2, f.Y + 1), new Size(bw, 22), UiKitSkin.L("组队", "Grp"), MirButtonVariant.Slim, () =>
            {
                if (GroupDialog.GroupList.Count >= Globals.MaxGroup)
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupHasMaxMembers), ChatType.System);
                    return;
                }
                if (GroupDialog.GroupList.Count > 0 && GroupDialog.GroupList[0] != MapObject.User.Name)
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouNotGroupLeader), ChatType.System);
                Network.Enqueue(new C.AddMember { Name = Name });
            });
            GroupButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InviteToGroup);

            FriendButton = UiKitSkin.CreateButton(this, new Point(f.X + 2 + (bw + 4) * 1, f.Y + 1), new Size(bw, 22), UiKitSkin.L("好友", "Frd"), MirButtonVariant.Slim,
                () => Network.Enqueue(new C.AddFriend { Name = Name, Blocked = false }));
            FriendButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AddToFriendsList);

            MailButton = UiKitSkin.CreateButton(this, new Point(f.X + 2 + (bw + 4) * 2, f.Y + 1), new Size(bw, 22), UiKitSkin.L("邮件", "Mail"), MirButtonVariant.Slim,
                () => GameScene.Scene.MailComposeLetterDialog.ComposeMail(Name));
            MailButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SendMail);

            TradeButton = UiKitSkin.CreateButton(this, new Point(f.X + 2 + (bw + 4) * 3, f.Y + 1), new Size(bw, 22), UiKitSkin.L("交易", "Trd"), MirButtonVariant.Slim,
                () => Network.Enqueue(new C.TradeRequest()));
            TradeButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Trade);

            ObserveButton = UiKitSkin.CreateButton(this, new Point(f.X + 2 + (bw + 4) * 4, f.Y + 1), new Size(f.Width - 4 - (bw + 4) * 4, 22), UiKitSkin.L("观战", "Obs"), MirButtonVariant.Slim, () =>
            {
                if (AllowObserve)
                    Network.Enqueue(new C.Observe { Name = Name });
                else
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PlayerDisabledObservation), ChatType.System);
            });
            ObserveButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Observe);
        }

        public void RefreshInferface(bool IsHero)
        {
            int offSet = Gender == MirGender.Male ? 0 : 1;

            CharacterPage.Index = 340 + offSet;

            switch (Class)
            {
                case MirClass.Warrior:
                    ClassImage.Index = 100;// + offSet * 5;
                    break;
                case MirClass.Wizard:
                    ClassImage.Index = 101;// + offSet * 5;
                    break;
                case MirClass.Taoist:
                    ClassImage.Index = 102;// + offSet * 5;
                    break;
                case MirClass.Assassin:
                    ClassImage.Index = 103;// + offSet * 5;
                    break;
                case MirClass.Archer:
                    ClassImage.Index = 104;// + offSet * 5;
                    break;
            }

            NameLabel.Text = Name;
            GuildLabel.Text = GuildName + " " + GuildRank;
            if (LoverName != "")
            {
                LoverButton.Visible = true;
                LoverButton.Hint = LoverName;
            }
            else
                LoverButton.Visible = false;


            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i] == null) continue;
                GameScene.Bind(Items[i]);
            }

            //ObserveButton.Visible = AllowObserve; //Use this to allow observe button to be shown only if the player has Observe Enabled, pressing this wont bypass Observe being false.

            ObserveButton.Visible = !IsHero;

            TradeButton.Visible = !IsHero;
            MailButton.Visible = !IsHero;
            FriendButton.Visible = !IsHero;
            GroupButton.Visible = !IsHero;

        }


    }
    public sealed class OptionDialog : MirImageControl
    {
        public MirButton SkillModeOn, SkillModeOff;
        public MirButton SkillBarOn, SkillBarOff;
        public MirButton EffectOn, EffectOff;
        public MirButton DropViewOn, DropViewOff;
        public MirButton NameViewOn, NameViewOff;
        public MirButton HPViewOn, HPViewOff;
        public MirButton NewMoveOn, NewMoveOff;
        public MirButton ObserveOn, ObserveOff;
        public MirImageControl SoundBar, MusicSoundBar;
        public MirImageControl VolumeBar, MusicVolumeBar;
        public MirButton CloseButton;

        public MirCheckBox AutoPotCheckBox, AutoCastCheckBox, ComboCheckBox;
        public MirButton LangZhButton, LangEnButton;
        private MirLabel _hpPctLabel, _mpPctLabel;
        private MirSkinProgressBar _sfxBar, _bgmBar;
        private MirSkinTabBar _tabBar;
        private MirControl[] _tabPages = new MirControl[4];
        private int _activeTab = 0;

        public OptionDialog()
        {
            const int w = 486, h = 384;
            Movable = true;
            Sort = true;
            Visible = false;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("系统设置 · 画面 / 音效 / 辅助", "System Options"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;

            BeforeDraw += OptionPanel_BeforeDraw;
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            // 4 blueprint tabs via shared MirSkinTabBar
            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            _tabBar.SetTabs(
                UiKitSkin.L("画面与操作", "Display"),
                UiKitSkin.L("音频设置", "Audio"),
                UiKitSkin.L("战斗辅助", "Combat Assist"),
                UiKitSkin.L("语言与账号", "Language"));
            _tabBar.SelectedChanged += (o, idx) => SwitchTab(idx);

            for (int i = 0; i < 4; i++)
            {
                _tabPages[i] = new MirControl
                {
                    Parent = this,
                    Location = new Point(c.X + 4, c.Y + 33),
                    Size = new Size(c.Width - 8, c.Height - 38),
                    BackColour = Color.Transparent,
                    Visible = i == 0,
                };
            }

            // === TAB 0: Display & Controls ===
            var p0 = _tabPages[0];
            _ = new MirSectionHeader { Parent = p0, Location = new Point(0, 2), Size = new Size(p0.Size.Width, 22), Text = UiKitSkin.L("画面表现与操控偏好", "Display & Gameplay Controls") };
            var baseBox = new MirInsetBox { Parent = p0, Location = new Point(0, 28), Size = new Size(p0.Size.Width, p0.Size.Height - 32), NotControl = true };

            (MirButton On, MirButton Off) AddTogglePair(int col, int row, string caption, string onText, string offText, Action onAct, Action offAct)
            {
                int bx = 12 + col * 216;
                int by = 18 + row * 44;
                _ = new MirLabel
                {
                    Parent = baseBox, AutoSize = false, Location = new Point(bx, by), Size = new Size(106, 24),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 8.5F), ForeColour = UiKitSkin.WarmBodyColour, OutLine = true, NotControl = true,
                    Text = caption,
                };
                var bOn = UiKitSkin.CreateButton(baseBox, new Point(bx + 108, by + 1), new Size(46, 22), onText, MirButtonVariant.Slim, onAct);
                var bOff = UiKitSkin.CreateButton(baseBox, new Point(bx + 158, by + 1), new Size(46, 22), offText, MirButtonVariant.Slim, offAct);
                return (bOn, bOff);
            }

            (SkillModeOn, SkillModeOff) = AddTogglePair(0, 0, UiKitSkin.L("技能切换键", "Skill Mode"), "~", "Ctrl",
                () => GameScene.Scene.ChangeSkillMode(false), () => GameScene.Scene.ChangeSkillMode(true));
            (SkillBarOn, SkillBarOff) = AddTogglePair(1, 0, UiKitSkin.L("快捷技能栏", "Skill Bar"), UiKitSkin.L("开", "On"), UiKitSkin.L("关", "Off"),
                () => Settings.SkillBar = true, () => Settings.SkillBar = false);
            (EffectOn, EffectOff) = AddTogglePair(0, 1, UiKitSkin.L("技能特效", "Effects"), UiKitSkin.L("开", "On"), UiKitSkin.L("关", "Off"),
                () => Settings.Effect = true, () => Settings.Effect = false);
            (DropViewOn, DropViewOff) = AddTogglePair(1, 1, UiKitSkin.L("地面物品名", "Drop Names"), UiKitSkin.L("开", "On"), UiKitSkin.L("关", "Off"),
                () => Settings.DropView = true, () => Settings.DropView = false);
            (NameViewOn, NameViewOff) = AddTogglePair(0, 2, UiKitSkin.L("显示角色名", "Char Names"), UiKitSkin.L("开", "On"), UiKitSkin.L("关", "Off"),
                () => Settings.NameView = true, () => Settings.NameView = false);
            (HPViewOn, HPViewOff) = AddTogglePair(1, 2, UiKitSkin.L("血量显示", "HP View"), UiKitSkin.L("模式1", "M1"), UiKitSkin.L("模式2", "M2"),
                () => { Settings.HPView = true; GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.HpMpMode1), ChatType.Hint); },
                () => { Settings.HPView = false; GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.HpMpMode2), ChatType.Hint); });
            (ObserveOn, ObserveOff) = AddTogglePair(0, 3, UiKitSkin.L("允许观战", "Observe"), UiKitSkin.L("开", "On"), UiKitSkin.L("关", "Off"),
                () => ToggleObserve(true), () => ToggleObserve(false));
            (NewMoveOn, NewMoveOff) = AddTogglePair(1, 3, UiKitSkin.L("移动方式", "Movement"), UiKitSkin.L("新版", "New"), UiKitSkin.L("经典", "Old"),
                () => { Settings.NewMove = true; GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NewMovementStyle), ChatType.Hint); },
                () => { Settings.NewMove = false; GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.OldMovementStyle), ChatType.Hint); });

            // === TAB 1: Audio ===
            var p1 = _tabPages[1];
            _ = new MirSectionHeader { Parent = p1, Location = new Point(0, 2), Size = new Size(p1.Size.Width, 22), Text = UiKitSkin.L("音量调节 (拖动滑条实时生效)", "Audio Volume Controls") };
            var audioBox = new MirInsetBox { Parent = p1, Location = new Point(0, 28), Size = new Size(p1.Size.Width, p1.Size.Height - 32), NotControl = true };

            _ = new MirLabel { Parent = audioBox, AutoSize = false, Location = new Point(16, 26), Size = new Size(88, 22), ForeColour = UiKitSkin.WarmBodyColour, Font = new Font(Settings.FontName, 8.5F), OutLine = true, NotControl = true, Text = UiKitSkin.L("游戏音效", "SFX Volume") };
            _sfxBar = new MirSkinProgressBar { Parent = audioBox, Style = MirProgressStyle.Standard, Tone = MirProgressTone.Gold, Location = new Point(110, 26), Size = new Size(audioBox.Size.Width - 130, 22) };
            SoundBar = new MirImageControl { Parent = audioBox, Location = _sfxBar.Location, Size = _sfxBar.Size, DrawImage = false, DrawControlTexture = false };
            SoundBar.MouseDown += SoundBar_MouseMove;
            SoundBar.MouseMove += SoundBar_MouseMove;
            VolumeBar = new MirImageControl { Parent = audioBox, DrawImage = false, Visible = false, NotControl = true };

            _ = new MirLabel { Parent = audioBox, AutoSize = false, Location = new Point(16, 72), Size = new Size(88, 22), ForeColour = UiKitSkin.WarmBodyColour, Font = new Font(Settings.FontName, 8.5F), OutLine = true, NotControl = true, Text = UiKitSkin.L("背景音乐", "BGM Volume") };
            _bgmBar = new MirSkinProgressBar { Parent = audioBox, Style = MirProgressStyle.Standard, Tone = MirProgressTone.Xp, Location = new Point(110, 72), Size = new Size(audioBox.Size.Width - 130, 22) };
            MusicSoundBar = new MirImageControl { Parent = audioBox, Location = _bgmBar.Location, Size = _bgmBar.Size, DrawImage = false, DrawControlTexture = false };
            MusicSoundBar.MouseDown += MusicSoundBar_MouseMove;
            MusicSoundBar.MouseMove += MusicSoundBar_MouseMove;
            MusicVolumeBar = new MirImageControl { Parent = audioBox, DrawImage = false, Visible = false, NotControl = true };

            _ = new MirLabel
            {
                Parent = audioBox, AutoSize = false, Location = new Point(16, 126), Size = new Size(audioBox.Size.Width - 32, 48),
                DrawFormat = TextFormatFlags.WordBreak, Font = new Font(Settings.FontName, 8F), ForeColour = UiKitSkin.MutedLabelColour, OutLine = true, NotControl = true,
                Text = UiKitSkin.L("提示：点击或拖动上方音量条可即时调整音效与背景音乐音量，支持 Opus 原生音频解码。", "Click or drag the bars above to adjust SFX and BGM volumes in real time."),
            };

            // === TAB 2: Combat Assist ===
            var p2 = _tabPages[2];
            _ = new MirSectionHeader { Parent = p2, Location = new Point(0, 2), Size = new Size(p2.Size.Width, 22), Text = UiKitSkin.L("客户端战斗辅助 (自动喝药 / 自动蓄力 / 连击)", "Combat Assist (Auto-Potion / Auto-Buff / Combo)") };
            var assistBox = new MirInsetBox { Parent = p2, Location = new Point(0, 28), Size = new Size(p2.Size.Width, p2.Size.Height - 32), NotControl = true };

            AutoPotCheckBox = UiKitSkin.CreateCheckBox(assistBox, new Point(16, 18), new Size(140, 20), UiKitSkin.L("启用自动喝药", "Auto-Potion"), Settings.AutoPotEnabled);
            AutoPotCheckBox.Click += (o, e) => { Settings.AutoPotEnabled = AutoPotCheckBox.Checked; Settings.Save(); };

            AutoCastCheckBox = UiKitSkin.CreateCheckBox(assistBox, new Point(168, 18), new Size(140, 20), UiKitSkin.L("自动蓄力/护盾", "Auto-Buff"), Settings.AutoCastEnabled);
            AutoCastCheckBox.Click += (o, e) => { Settings.AutoCastEnabled = AutoCastCheckBox.Checked; Settings.Save(); };

            ComboCheckBox = UiKitSkin.CreateCheckBox(assistBox, new Point(316, 18), new Size(120, 20), UiKitSkin.L("自动连击", "Auto-Combo"), Settings.ComboEnabled);
            ComboCheckBox.Click += (o, e) => { Settings.ComboEnabled = ComboCheckBox.Checked; Settings.Save(); };

            _ = new MirDivider { Parent = assistBox, Location = new Point(12, 48), Size = new Size(assistBox.Size.Width - 24, 6), NotControl = true };

            _ = new MirLabel { Parent = assistBox, AutoSize = false, Location = new Point(16, 64), Size = new Size(116, 22), ForeColour = Color.FromArgb(255, 176, 166), Font = new Font(Settings.FontName, 8.5F), OutLine = true, NotControl = true, Text = UiKitSkin.L("自动喝红阈值", "HP Threshold") };
            _ = UiKitSkin.CreateButton(assistBox, new Point(138, 63), new Size(28, 22), "−", MirButtonVariant.Slim, () => { Settings.AutoPotHpPercent = Math.Clamp(Settings.AutoPotHpPercent - 5, 10, 90); Settings.Save(); });
            _hpPctLabel = new MirLabel { Parent = assistBox, AutoSize = false, Location = new Point(170, 64), Size = new Size(52, 22), DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, Font = new Font(Settings.FontName, 9F, FontStyle.Bold), ForeColour = UiKitSkin.GoldValueColour, OutLine = true, NotControl = true };
            _ = UiKitSkin.CreateButton(assistBox, new Point(226, 63), new Size(28, 22), "+", MirButtonVariant.Slim, () => { Settings.AutoPotHpPercent = Math.Clamp(Settings.AutoPotHpPercent + 5, 10, 90); Settings.Save(); });

            _ = new MirLabel { Parent = assistBox, AutoSize = false, Location = new Point(16, 100), Size = new Size(116, 22), ForeColour = Color.FromArgb(156, 204, 255), Font = new Font(Settings.FontName, 8.5F), OutLine = true, NotControl = true, Text = UiKitSkin.L("自动喝蓝阈值", "MP Threshold") };
            _ = UiKitSkin.CreateButton(assistBox, new Point(138, 99), new Size(28, 22), "−", MirButtonVariant.Slim, () => { Settings.AutoPotMpPercent = Math.Clamp(Settings.AutoPotMpPercent - 5, 10, 90); Settings.Save(); });
            _mpPctLabel = new MirLabel { Parent = assistBox, AutoSize = false, Location = new Point(170, 100), Size = new Size(52, 22), DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, Font = new Font(Settings.FontName, 9F, FontStyle.Bold), ForeColour = UiKitSkin.CreditValueColour, OutLine = true, NotControl = true };
            _ = UiKitSkin.CreateButton(assistBox, new Point(226, 99), new Size(28, 22), "+", MirButtonVariant.Slim, () => { Settings.AutoPotMpPercent = Math.Clamp(Settings.AutoPotMpPercent + 5, 10, 90); Settings.Save(); });

            _ = new MirLabel
            {
                Parent = assistBox, AutoSize = false, Location = new Point(16, 140), Size = new Size(assistBox.Size.Width - 32, 48),
                DrawFormat = TextFormatFlags.WordBreak, Font = new Font(Settings.FontName, 8F), ForeColour = UiKitSkin.MutedLabelColour, OutLine = true, NotControl = true,
                Text = UiKitSkin.L("说明：自动喝药将优先使用快捷腰带(1-6)中的恢复药水，随后自动查找随身包裹内最佳红/蓝药水；技能连击顺序可在「角色 -> 武学技能 -> 连击配置」中定制。", "Auto-Potion uses belt (1-6) potions first then searches inventory. Configure skill combos in Character -> Skills -> Combo."),
            };

            // === TAB 3: Language & Account ===
            var p3 = _tabPages[3];
            _ = new MirSectionHeader { Parent = p3, Location = new Point(0, 2), Size = new Size(p3.Size.Width, 22), Text = UiKitSkin.L("实时双语切换与账号选项", "Live Bilingual Switch & Account") };
            var langBox = new MirInsetBox { Parent = p3, Location = new Point(0, 28), Size = new Size(p3.Size.Width, p3.Size.Height - 32), NotControl = true };

            _ = new MirLabel { Parent = langBox, AutoSize = false, Location = new Point(16, 22), Size = new Size(100, 24), ForeColour = UiKitSkin.WarmBodyColour, Font = new Font(Settings.FontName, 8.5F), OutLine = true, NotControl = true, Text = UiKitSkin.L("当前语言", "UI Language") };
            LangZhButton = UiKitSkin.CreateButton(langBox, new Point(120, 22), new Size(112, 26), "简体中文", MirButtonVariant.Standard, () => SwitchLanguage("Chinese"));
            LangEnButton = UiKitSkin.CreateButton(langBox, new Point(242, 22), new Size(112, 26), "English", MirButtonVariant.Standard, () => SwitchLanguage("English"));

            var remCheck = UiKitSkin.CreateCheckBox(langBox, new Point(16, 68), new Size(220, 20), UiKitSkin.L("记住上次登录账号", "Remember Login Account"), Settings.RememberAccount);
            remCheck.Click += (o, e) => { Settings.RememberAccount = remCheck.Checked; Settings.Save(); };

            _ = new MirLabel
            {
                Parent = langBox, AutoSize = false, Location = new Point(16, 108), Size = new Size(langBox.Size.Width - 32, 64),
                DrawFormat = TextFormatFlags.WordBreak, Font = new Font(Settings.FontName, 8F), ForeColour = UiKitSkin.MutedLabelColour, OutLine = true, NotControl = true,
                Text = UiKitSkin.L("切换语言后将实时同步服务端物品、NPC、任务和导航图文本，无需断线重连。", "Switching language live-syncs items, NPCs, quests, and navigation graph without reconnecting."),
            };

            SwitchTab(0);

            // Footer buttons
            _ = UiKitSkin.CreateButton(this, new Point(f.X + 4, f.Y + 1), new Size(96, 22), UiKitSkin.L("快捷键设置", "Keybinds"), MirButtonVariant.Standard, () =>
            {
                if (GameScene.Scene.KeyboardLayoutDialog.Visible) GameScene.Scene.KeyboardLayoutDialog.Hide();
                else GameScene.Scene.KeyboardLayoutDialog.Show();
            });
            _ = UiKitSkin.CreateButton(this, new Point(f.X + 106, f.Y + 1), new Size(88, 22), UiKitSkin.L("恢复默认", "Defaults"), MirButtonVariant.Standard, () =>
            {
                Settings.Effect = true;
                Settings.DropView = true;
                Settings.NameView = true;
                Settings.HPView = true;
                Settings.SkillBar = true;
                Settings.AutoPotEnabled = false;
                Settings.AutoPotHpPercent = 55;
                Settings.AutoPotMpPercent = 35;
                Settings.AutoCastEnabled = false;
                Settings.ComboEnabled = false;
                Settings.Save();
            });
            _ = UiKitSkin.CreateButton(this, new Point(f.X + 200, f.Y + 1), new Size(88, 22), UiKitSkin.L("切换角色", "Log Out"), MirButtonVariant.Accent, () => GameScene.Scene.LogOut());
            _ = UiKitSkin.CreateButton(this, new Point(f.Right - 96, f.Y + 1), new Size(92, 22), UiKitSkin.L("保存并关闭", "Save & Close"), MirButtonVariant.Standard, () => { Settings.Save(); Hide(); });
        }

        private void SwitchTab(int idx)
        {
            _activeTab = Math.Clamp(idx, 0, _tabPages.Length - 1);
            if (_tabBar != null && _tabBar.SelectedIndex != _activeTab)
                _tabBar.SelectedIndex = _activeTab;
            for (int i = 0; i < _tabPages.Length; i++)
                _tabPages[i].Visible = i == _activeTab;
        }

        private void SwitchLanguage(string lang)
        {
            if (string.Equals(Settings.Language, lang, StringComparison.OrdinalIgnoreCase)) return;
            Settings.Language = lang;
            GameLanguage.LoadClientLanguage(Settings.Language);
            Settings.Save();
            Network.Enqueue(new C.SetLanguage { Language = lang });
        }

        private void ToggleObserve(bool allow)
        {
            if (GameScene.AllowObserve == allow) return;
            Network.Enqueue(new C.Chat { Message = "@ALLOWOBSERVE" });
        }

        public void ToggleSkillButtons(bool Ctrl)
        {
            foreach (KeyBind KeyCheck in CMain.InputKeys.Keylist)
            {
                if (KeyCheck.Key == Keys.None) continue;
                if ((KeyCheck.function < KeybindOptions.Bar1Skill1) || (KeyCheck.function > KeybindOptions.Bar2Skill8)) continue;
                if ((KeyCheck.RequireCtrl != 1) && (KeyCheck.RequireTilde != 1)) continue;
                KeyCheck.RequireCtrl = (byte)(Ctrl ? 1 : 0);
                KeyCheck.RequireTilde = (byte)(Ctrl ? 0 : 1);
            }
        }

        private void SoundBar_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || SoundBar != ActiveControl) return;
            Point p = e.Location.Subtract(SoundBar.DisplayLocation);
            Settings.Volume = (byte)Math.Clamp((int)(p.X / (double)Math.Max(1, SoundBar.Size.Width) * 100), 0, 100);
        }

        private void MusicSoundBar_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || MusicSoundBar != ActiveControl) return;
            Point p = e.Location.Subtract(MusicSoundBar.DisplayLocation);
            Settings.MusicVolume = (byte)Math.Clamp((int)(p.X / (double)Math.Max(1, MusicSoundBar.Size.Width) * 100), 0, 100);
        }

        private void OptionPanel_BeforeDraw(object sender, EventArgs e)
        {
            SkillModeOn.UiKitSelected = Settings.SkillMode;
            SkillModeOff.UiKitSelected = !Settings.SkillMode;
            SkillBarOn.UiKitSelected = Settings.SkillBar;
            SkillBarOff.UiKitSelected = !Settings.SkillBar;
            EffectOn.UiKitSelected = Settings.Effect;
            EffectOff.UiKitSelected = !Settings.Effect;
            DropViewOn.UiKitSelected = Settings.DropView;
            DropViewOff.UiKitSelected = !Settings.DropView;
            NameViewOn.UiKitSelected = Settings.NameView;
            NameViewOff.UiKitSelected = !Settings.NameView;
            HPViewOn.UiKitSelected = Settings.HPView;
            HPViewOff.UiKitSelected = !Settings.HPView;
            NewMoveOn.UiKitSelected = Settings.NewMove;
            NewMoveOff.UiKitSelected = !Settings.NewMove;
            ObserveOn.UiKitSelected = GameScene.AllowObserve;
            ObserveOff.UiKitSelected = !GameScene.AllowObserve;

            _sfxBar.Ratio = Settings.Volume / 100f;
            _sfxBar.LabelText = $"{Settings.Volume}%";
            SoundBar.Hint = $"{Settings.Volume}%";

            _bgmBar.Ratio = Settings.MusicVolume / 100f;
            _bgmBar.LabelText = $"{Settings.MusicVolume}%";
            MusicSoundBar.Hint = $"{Settings.MusicVolume}%";

            bool zh = UiKitSkin.IsChinese();
            LangZhButton.UiKitSelected = zh;
            LangEnButton.UiKitSelected = !zh;

            AutoPotCheckBox.Checked = Settings.AutoPotEnabled;
            AutoCastCheckBox.Checked = Settings.AutoCastEnabled;
            ComboCheckBox.Checked = Settings.ComboEnabled;
            _hpPctLabel.Text = $"{Settings.AutoPotHpPercent}%";
            _mpPctLabel.Text = $"{Settings.AutoPotMpPercent}%";
        }
    }

    public sealed class MenuDialog : MirImageControl
    {
        public MirButton ExitButton,
                         LogOutButton,
                         HelpButton,
                         KeyboardLayoutButton,
                         RankingButton,
                         CraftingButton,
                         IntelligentCreatureButton,
                         RideButton,
                         FishingButton,
                         FriendButton,
                         MentorButton,
                         RelationshipButton,
                         GroupButton,
                         GuildButton;

        public MenuDialog()
        {
            const int w = 170, h = 368;
            Parent = GameScene.Scene;
            Sort = true;
            Visible = false;
            Movable = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("系统菜单", "Menu"), out _, WindowFooterStyle.Slim, showWatermark: false, showHeader: true);
            Location = new Point(Settings.ScreenWidth - w - 8, GameScene.Scene.MainDialog.Location.Y - h + 14);
            var c = layout.Content;
            UiKitSkin.CreateCloseButton(this, w, Hide);

            int y = c.Y + 4;
            int bw = c.Width - 12;
            const int bh = 22;
            const int step = 24;

            MirButton AddItem(string text, string hint, Action onClick, MirButtonVariant variant = MirButtonVariant.Slim)
            {
                var btn = UiKitSkin.CreateButton(this, new Point(c.X + 6, y), new Size(bw, bh), text, variant, onClick);
                btn.Hint = hint;
                y += step;
                return btn;
            }

            GuildButton = AddItem(UiKitSkin.L("行会管理", "Guild"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildKey, CMain.InputKeys.GetKey(KeybindOptions.Guilds)),
                () => { if (GameScene.Scene.GuildDialog.Visible) GameScene.Scene.GuildDialog.Hide(); else GameScene.Scene.GuildDialog.Show(); });
            GroupButton = AddItem(UiKitSkin.L("队伍成员", "Group"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupsKey, CMain.InputKeys.GetKey(KeybindOptions.Group)),
                () => { if (GameScene.Scene.GroupDialog.Visible) GameScene.Scene.GroupDialog.Hide(); else GameScene.Scene.GroupDialog.Show(); });
            FriendButton = AddItem(UiKitSkin.L("好友名单", "Friends"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendsKey, CMain.InputKeys.GetKey(KeybindOptions.Friends)),
                () => { if (GameScene.Scene.FriendDialog.Visible) GameScene.Scene.FriendDialog.Hide(); else GameScene.Scene.FriendDialog.Show(); });
            RelationshipButton = AddItem(UiKitSkin.L("婚姻伴侣", "Relationship"), string.Format(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RelationshipKey), CMain.InputKeys.GetKey(KeybindOptions.Relationship)),
                () => { if (GameScene.Scene.RelationshipDialog.Visible) GameScene.Scene.RelationshipDialog.Hide(); else GameScene.Scene.RelationshipDialog.Show(); });
            MentorButton = AddItem(UiKitSkin.L("师徒关系", "Mentor"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MentorKey, CMain.InputKeys.GetKey(KeybindOptions.Mentor)),
                () => { if (GameScene.Scene.MentorDialog.Visible) GameScene.Scene.MentorDialog.Hide(); else GameScene.Scene.MentorDialog.Show(); });
            RankingButton = AddItem(UiKitSkin.L("全服排行", "Rankings"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RankingKey, CMain.InputKeys.GetKey(KeybindOptions.Ranking)),
                () => { if (GameScene.Scene.RankingDialog.Visible) GameScene.Scene.RankingDialog.Hide(); else GameScene.Scene.RankingDialog.Show(); });
            RideButton = AddItem(UiKitSkin.L("坐骑骑术", "Mount"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MountKey, CMain.InputKeys.GetKey(KeybindOptions.MountWindow)),
                () => { if (GameScene.Scene.MountDialog.Visible) GameScene.Scene.MountDialog.Hide(); else GameScene.Scene.MountDialog.Show(); });
            FishingButton = AddItem(UiKitSkin.L("垂钓休闲", "Fishing"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FishingKey, CMain.InputKeys.GetKey(KeybindOptions.Fishing)),
                () => { if (GameScene.Scene.FishingDialog.Visible) GameScene.Scene.FishingDialog.Hide(); else GameScene.Scene.FishingDialog.Show(); });
            IntelligentCreatureButton = AddItem(UiKitSkin.L("随身灵宠", "Pet"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CreaturesKey, CMain.InputKeys.GetKey(KeybindOptions.Creature)),
                () => { if (GameScene.Scene.IntelligentCreatureDialog.Visible) GameScene.Scene.IntelligentCreatureDialog.Hide(); else GameScene.Scene.IntelligentCreatureDialog.Show(); });
            KeyboardLayoutButton = AddItem(UiKitSkin.L("快捷键配置", "Keybinds"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.KeyboardKeybind, CMain.InputKeys.GetKey(KeybindOptions.Keybind)),
                () => { if (GameScene.Scene.KeyboardLayoutDialog.Visible) GameScene.Scene.KeyboardLayoutDialog.Hide(); else GameScene.Scene.KeyboardLayoutDialog.Show(); });
            HelpButton = AddItem(UiKitSkin.L("游戏帮助", "Help"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.HelpKey, CMain.InputKeys.GetKey(KeybindOptions.Help)),
                () => { if (GameScene.Scene.HelpDialog.Visible) GameScene.Scene.HelpDialog.Hide(); else GameScene.Scene.HelpDialog.Show(); });
            LogOutButton = AddItem(UiKitSkin.L("返回选角", "Log Out"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LogOutKey, CMain.InputKeys.GetKey(KeybindOptions.Logout)),
                () => GameScene.Scene.LogOut());
            ExitButton = AddItem(UiKitSkin.L("退出游戏", "Exit Game"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ExitKey, CMain.InputKeys.GetKey(KeybindOptions.Exit)),
                () => GameScene.Scene.QuitGame(), MirButtonVariant.Accent);

            CraftingButton = new MirButton { Parent = this, Visible = false };
        }
    }
    public sealed class MagicButton : MirControl
    {
        public MirImageControl LevelImage, ExpImage;
        public MirButton SkillButton;
        public MirLabel LevelLabel, NameLabel, ExpLabel, KeyLabel;
        public ClientMagic Magic;
        public MirImageControl CoolDown;
        public bool HeroMagic;
        public bool Selected;
        public event EventHandler RowClicked;

        string[] Prefixes = new string[] { "", "CTRL", "Shift" };

        private MirSkinProgressBar _masteryBar;
        private MirButton _keyCapButton;

        public MagicButton()
        {
            Size = new Size(422, 43);
            BackColour = Color.Transparent;
            DrawControlTexture = false;

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                int x = DisplayLocation.X, y = DisplayLocation.Y;
                bool hovered = MouseControl == this || (MouseControl != null && MouseControl.Parent == this);
                UiKit.DrawNineSlice(UiKit.DefaultTheme, Selected ? "input_focus" : "inset", x, y, Size.Width, Size.Height);
                if (Selected)
                {
                    DXManager.FillRect(new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)), Color.FromArgb(62, 168, 124, 46));
                }
                else if (hovered)
                {
                    DXManager.FillRect(new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)), Color.FromArgb(34, 152, 118, 56));
                }
                UiKit.DrawNineSlice(UiKit.DefaultTheme, "slot_bg", x + 5, y + 4, 38, 34);
            };

            Click += (o, e) => RowClicked?.Invoke(this, EventArgs.Empty);

            void OpenAssignKey()
            {
                RowClicked?.Invoke(this, EventArgs.Empty);
                if (Magic == null) return;
                if (HeroMagic)
                {
                    if (GameScene.Hero == null || GameScene.Hero.Dead)
                        return;
                    new AssignKeyPanel(Magic, 17, new string[]
                        {
                            "Shift F1", "Shift F2", "Shift F3", "Shift F4",
                            "Shift F5", "Shift F6", "Shift F7", "Shift F8"
                        })
                    { Actor = GameScene.Hero };
                }
                else
                {
                    new AssignKeyPanel(Magic, 1, new string[]
                        {
                            "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8",
                            "Ctrl F1", "Ctrl F2", "Ctrl F3", "Ctrl F4",
                            "Ctrl F5", "Ctrl F6", "Ctrl F7", "Ctrl F8"
                        })
                    { Actor = GameScene.User };
                }
            }

            SkillButton = new MirButton
            {
                Index = 0,
                PressedIndex = 1,
                Library = Libraries.MagIcon2,
                Parent = this,
                Location = new Point(8, 6),
                Sound = SoundList.ButtonA,
            };
            SkillButton.Click += (o, e) => OpenAssignKey();

            LevelImage = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            ExpImage = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };

            NameLabel = new MirLabel
            {
                AutoSize = false,
                Parent = this,
                Location = new Point(50, 4),
                Size = new Size(106, 17),
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                NotControl = true,
            };

            LevelLabel = new MirLabel
            {
                AutoSize = false,
                Parent = this,
                Location = new Point(156, 5),
                Size = new Size(44, 16),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKitSkin.PositiveColour,
                OutLine = true,
                NotControl = true,
            };

            ExpLabel = new MirLabel
            {
                AutoSize = false,
                Parent = this,
                Location = new Point(200, 5),
                Size = new Size(160, 16),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.5F),
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
                NotControl = true,
            };

            _masteryBar = new MirSkinProgressBar
            {
                Parent = this,
                Style = MirProgressStyle.Slim,
                Tone = MirProgressTone.Xp,
                Location = new Point(50, 26),
                Size = new Size(310, 9),
                Ratio = 0f,
            };

            _keyCapButton = UiKitSkin.CreateButton(this, new Point(Size.Width - 54, 12), new Size(46, 19), "--", MirButtonVariant.Slim, OpenAssignKey);

            KeyLabel = new MirLabel
            {
                AutoSize = false,
                Parent = this,
                Location = _keyCapButton.Location,
                Size = _keyCapButton.Size,
                Visible = false,
                NotControl = true,
            };

            CoolDown = new MirImageControl
            {
                Library = Libraries.Prguse2,
                Parent = this,
                Location = new Point(8, 6),
                Opacity = 0.6F,
                NotControl = true,
                UseOffSet = true,
            };
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            int rightEdge = Size.Width - 62;
            if (_keyCapButton != null) _keyCapButton.Location = new Point(Size.Width - 54, 12);
            if (_masteryBar != null) _masteryBar.Size = new Size(Math.Max(80, rightEdge - 50), 9);
            if (ExpLabel != null) ExpLabel.Size = new Size(Math.Max(60, rightEdge - 200), 16);
        }

        public void Update(ClientMagic magic)
        {
            Magic = magic;

            NameLabel.Text = Magic.Name;
            NameLabel.ForeColour = Selected ? Color.FromArgb(255, 232, 146) : Color.FromArgb(236, 236, 240);
            LevelLabel.Text = $"Lv.{Magic.Level}";

            float ratio = 1f;
            switch (Magic.Level)
            {
                case 0:
                    ExpLabel.Text = UiKitSkin.L($"熟练度 {Magic.Experience} / {Magic.Need1}", $"{Magic.Experience} / {Magic.Need1}");
                    ratio = Magic.Need1 > 0 ? Math.Clamp(Magic.Experience / (float)Magic.Need1, 0f, 1f) : 0f;
                    break;
                case 1:
                    ExpLabel.Text = UiKitSkin.L($"熟练度 {Magic.Experience} / {Magic.Need2}", $"{Magic.Experience} / {Magic.Need2}");
                    ratio = Magic.Need2 > 0 ? Math.Clamp(Magic.Experience / (float)Magic.Need2, 0f, 1f) : 0f;
                    break;
                case 2:
                    ExpLabel.Text = UiKitSkin.L($"熟练度 {Magic.Experience} / {Magic.Need3}", $"{Magic.Experience} / {Magic.Need3}");
                    ratio = Magic.Need3 > 0 ? Math.Clamp(Magic.Experience / (float)Magic.Need3, 0f, 1f) : 0f;
                    break;
                case 3:
                    ExpLabel.Text = UiKitSkin.L("熟练度 圆满", "Mastery Max");
                    ratio = 1f;
                    break;
            }

            if (_masteryBar != null)
            {
                _masteryBar.Ratio = ratio;
                _masteryBar.Tone = ratio >= 1f ? MirProgressTone.Gold : MirProgressTone.Xp;
            }

            string keyTxt = Magic.Key == 0 ? UiKitSkin.L("未绑", "--") : string.Format("{0}{1}F{2}",
                Prefixes[(Magic.Key - 1) / 8],
                Magic.Key > 8 ? " " : string.Empty,
                (Magic.Key - 1) % 8 + 1);
            KeyLabel.Text = keyTxt;
            if (_keyCapButton != null)
            {
                _keyCapButton.Text = keyTxt;
                _keyCapButton.UiKitSelected = Selected;
            }

            switch (magic.Spell)
            {  //Warrior
                case Spell.Fencing:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FencingSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0);
                    break;
                case Spell.Slaying:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SlayingSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0);
                    break;
                case Spell.Thrusting:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ThrustingSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0);
                    break;
                case Spell.Rage:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.RageSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.ProtectionField:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ProtectionFieldSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.HalfMoon:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HalfMoonSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.FlamingSword:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FlamingSwordSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.ShoulderDash:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ShoulderDashSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.CrossHalfMoon:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.CrossHalfMoonSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.TwinDrakeBlade:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.TwinDrakeBladeSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Entrapment:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.EntrapmentSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.LionRoar:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.LionRoarSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.CounterAttack:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.CounterAttackSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.ImmortalSkin:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ImmortalSkinSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Fury:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FurySkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.SlashingBurst:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SlashingBurstSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.BladeAvalanche:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.BladeAvalancheSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;

                //Wizard
                case Spell.FireBall:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FireballSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.ThunderBolt:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ThunderboltSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.GreatFireBall:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.GreatFireballSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Repulsion:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.RepulsionSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.HellFire:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HellfireSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Lightning:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.LightningSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.ElectricShock:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ElectricShockSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Teleport:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.TeleportSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.FireWall:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FireWallSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.FireBang:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FireBangSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.ThunderStorm:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ThunderstormSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.MagicShield:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MagicShieldSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.TurnUndead:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.TurnUndeadSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.IceStorm:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.IceStormSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.FlameDisruptor:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FlameDisruptorSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.FrostCrunch:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FrostCrunchSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Mirroring:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MirroringSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.FlameField:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FlameFieldSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Vampirism:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.VampirismSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Blizzard:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.BlizzardSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.MeteorStrike:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MeteorStrikeSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.IceThrust:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.IceThrustSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.MagicBooster:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MagicBoosterSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.FastMove:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FastMoveSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.StormEscape:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.StormEscapeSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Blink:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.BlinkSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;

                //Taoist
                case Spell.SpiritSword:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SpiritSwordSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Healing:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HealingSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Poisoning:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PoisoningSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.SoulFireBall:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SoulFireBallSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.SoulShield:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SoulShieldSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.BlessedArmour:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.BlessedArmourSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.TrapHexagon:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.TrapHexagonSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.SummonSkeleton:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SummonSkeletonSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Hiding:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HidingSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.MassHiding:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MassHidingSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Revelation:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.RevelationSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.MassHealing:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MassHealingSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.SummonShinsu:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SummonShinsuSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.UltimateEnhancer:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.UltimateEnhancerSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.EnergyRepulsor:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.EnergyRepulsorSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Purification:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PurificationSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.SummonHolyDeva:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SummonHolyDevaSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Curse:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.CurseSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Hallucination:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HallucinationSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Reincarnation:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ReincarnationSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.PoisonCloud:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PoisonCloudSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.EnergyShield:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.EnergyShieldSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Plague:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PlagueSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.HealingCircle:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HealingCircleSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.PetEnhancer:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PetEnhancerSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;

                //Assassin
                case Spell.FatalSword:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FatalSwordPassiveSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.DoubleSlash:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.DoubleSlashToggleSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Haste:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HasteBuffSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.FlashDash:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FlashDashSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.HeavenlySword:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HeavenlySwordSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.FireBurst:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FireBurstSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Trap:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.TrapSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.MoonLight:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MoonlightSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.MPEater:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MPEaterSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.SwiftFeet:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SwiftFeetSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.LightBody:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.LightBodySkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.PoisonSword:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PoisonSwordSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.DarkBody:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.DarkBodySkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.CrescentSlash:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.CrescentSlashSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Hemorrhage:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HemorrhageSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.MoonMist:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MoonMistSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;

                //Archer
                case Spell.Focus:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.FocusSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.StraightShot:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.StraightShotSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.DoubleShot:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.DoubleShotSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.ExplosiveTrap:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ExplosiveTrapSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.DelayedExplosion:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.DelayedExplosionSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Meditation:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MeditationSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.BackStep:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.BackStepSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.ElementalShot:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ElementalShotSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Concentration:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ConcentrationSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.Stonetrap:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.StoneTrapSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.ElementalBarrier:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ElementalBarrierSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.SummonVampire:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SummonVampireSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.VampireShot:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.VampireShotSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.SummonToad:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SummonToadSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.PoisonShot:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PoisonShotSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.CrippleShot:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.CrippleShotSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.SummonSnakes:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SummonSnakesSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.NapalmShot:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.NapalmShotSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;
                case Spell.OneWithNature:
                    SkillButton.Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.OneWithNatureSkillDescription), Magic.Level, Magic.Level == 0 ? Magic.Level1 : Magic.Level == 1 ? Magic.Level2 : Magic.Level == 2 ? Magic.Level3 : 0, Magic.BaseCost);
                    break;


                default:

                    break;
            }


            SkillButton.Index = Magic.Icon * 2;
            SkillButton.PressedIndex = Magic.Icon * 2 + 1;

            SetDelay();
        }

        public void SetDelay()
        {
            if (Magic == null) return;

            int totalFrames = 34;

            long timeLeft = Magic.CastTime + Magic.Delay - CMain.Time;

            if (timeLeft < 100)
            {
                CoolDown.Visible = false;
                return;
            }

            int delayPerFrame = (int)(Magic.Delay / totalFrames);
            int startFrame = totalFrames - (int)(timeLeft / delayPerFrame);

            if ((CMain.Time <= Magic.CastTime + Magic.Delay))
            {
                CoolDown.Visible = true;
                CoolDown.Index = 1290 + startFrame;
            }
        }
    }
    public sealed class AssignKeyPanel : MirImageControl
    {
        public MirButton SaveButton, NoneButton;
        public UserObject Actor;
        public MirLabel TitleLabel;
        public MirImageControl MagicImage;
        public MirButton[] FKeys;

        public ClientMagic Magic;
        public byte Key;
        public byte KeyOffset;

        public AssignKeyPanel(ClientMagic magic, byte keyOffset, string[] keyStrings)
        {
            Magic = magic;
            Key = magic.Key;
            KeyOffset = keyOffset;

            const int w = 432, h = 208;
            Modal = true;
            Parent = GameScene.Scene;
            Visible = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("设置技能快捷键", "Assign Skill Hotkey"), out _, WindowFooterStyle.HeavyBar, showWatermark: false, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;
            UiKitSkin.CreateCloseButton(this, w, Dispose);

            MagicImage = new MirImageControl
            {
                Location = new Point(c.X + 12, c.Y + 8),
                Index = magic.Icon * 2,
                Library = Libraries.MagIcon2,
                Parent = this,
            };

            TitleLabel = new MirLabel
            {
                Location = new Point(c.X + 54, c.Y + 10),
                Parent = this,
                Size = new Size(c.Width - 66, 28),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak,
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                NotControl = true,
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SelectKey, magic.Name)
            };

            FKeys = new MirButton[keyStrings.Length];
            int btnW = (c.Width - 16 - 7 * 4) / 8;
            for (byte i = 0; i < FKeys.Length; i++)
            {
                int col = i % 8;
                int row = i / 8;
                int num = i + keyOffset;
                FKeys[i] = UiKitSkin.CreateButton(this, new Point(c.X + 8 + col * (btnW + 4), c.Y + 46 + row * 34), new Size(btnW, 28),
                    keyStrings[i].Replace(Environment.NewLine, " "), MirButtonVariant.Slim, () => Key = (byte)num);
            }

            NoneButton = UiKitSkin.CreateButton(this, new Point(f.X + 8, f.Y + 1), new Size(100, 22),
                UiKitSkin.L("清除绑定", "Unbind"), MirButtonVariant.Standard, () => Key = 0);

            SaveButton = UiKitSkin.CreateButton(this, new Point(f.Right - 108, f.Y + 1), new Size(100, 22),
                UiKitSkin.L("保存快捷键", "Save"), MirButtonVariant.Accent, () =>
                {
                    for (int i = 0; i < Actor.Magics.Count; i++)
                    {
                        if (Actor.Magics[i].Key == Key)
                            Actor.Magics[i].Key = 0;
                    }

                    Network.Enqueue(new C.MagicKey { Spell = Magic.Spell, Key = Key, OldKey = Magic.Key });
                    Magic.Key = Key;
                    foreach (SkillBarDialog Bar in GameScene.Scene.SkillBarDialogs)
                        Bar.Update();

                    Dispose();
                });

            BeforeDraw += AssignKeyPanel_BeforeDraw;
        }

        private void AssignKeyPanel_BeforeDraw(object sender, EventArgs e)
        {
            for (int i = 0; i < FKeys.Length; i++)
            {
                FKeys[i].UiKitSelected = false;
                FKeys[i].UiKitActive = false;
                FKeys[i].Visible = true;
            }

            int key = Key - KeyOffset;
            if (key < 0 || key >= FKeys.Length) return;

            FKeys[key].UiKitSelected = true;
            FKeys[key].UiKitActive = true;
        }
    }
    public sealed class DuraStatusDialog : MirImageControl
    {
        public MirButton Character;

        public DuraStatusDialog()
        {
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Size = new Size(44, 20);
            Location = new Point(GameScene.Scene.MiniMapDialog.Location.X + GameScene.Scene.MiniMapDialog.Size.Width - 46, GameScene.Scene.MiniMapDialog.Location.Y + GameScene.Scene.MiniMapDialog.Size.Height + 2);

            Character = UiKitSkin.CreateButton(this, new Point(0, 0), new Size(44, 19), UiKitSkin.L("耐久", "Dura"), MirButtonVariant.Slim, () =>
            {
                if (GameScene.Scene.CharacterDuraPanel.Visible)
                {
                    GameScene.Scene.CharacterDuraPanel.Hide();
                    Settings.DuraView = false;
                }
                else
                {
                    GameScene.Scene.CharacterDuraPanel.Show();
                    Settings.DuraView = true;
                }
            });
            Character.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.DuraPanel);
        }

    }
    public sealed class CharacterDuraPanel : MirImageControl
    {
        public MirImageControl GrayBackground, Background, Helmet, Armour, Belt, Boots, Weapon, Necklace, RightBracelet, LeftBracelet, RightRing, LeftRing, Torch, Stone, Amulet, Mount, Item1, Item2;

        public CharacterDuraPanel()
        {
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Size = new Size(64, 88);
            Movable = false;
            Location = new Point(Settings.ScreenWidth - 68, 200);

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiKit.DefaultTheme, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, opacity: 0.90f);
            };

            GrayBackground = new MirImageControl()
            {
                Index = 2161,
                Library = Libraries.Prguse,
                Parent = this,
                Size = new Size(56, 80),
                Location = new Point(4, 4),
                Opacity = 0.4F
            };
            Background = new MirImageControl()
            {
                Index = 2162,
                Library = Libraries.Prguse,
                Parent = this,
                Size = new Size(56, 80),
                Location = new Point(4, 4),
            };

            #region Pieces

            Helmet = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 12), Location = new Point(24, 3) };
            Belt = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 7), Location = new Point(23, 23) };
            Armour = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(28, 32), Location = new Point(16, 11) };
            Boots = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(24, 9), Location = new Point(17, 43) };
            Weapon = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 33), Location = new Point(4, 5) };
            Necklace = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 12), Location = new Point(3, 67) };
            LeftBracelet = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 8), Location = new Point(3, 43) };
            RightBracelet = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 8), Location = new Point(43, 43) };
            LeftRing = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 12), Location = new Point(3, 54) };
            RightRing = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 12), Location = new Point(43, 54) };
            Torch = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(8, 32), Location = new Point(44, 5) };
            Stone = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 12), Location = new Point(30, 54) };
            Amulet = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 12), Location = new Point(16, 54) };
            Mount = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(12, 12), Location = new Point(43, 68) };
            Item1 = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(8, 12), Location = new Point(19, 67) };
            Item2 = new MirImageControl() { Index = -1, Library = Libraries.Prguse, Parent = Background, Size = new Size(8, 12), Location = new Point(31, 67) };

            #endregion
        }

        public void GetCharacterDura()
        {
            if (GameScene.Scene.CharacterDialog.Grid[0].Item == null) { Weapon.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[1].Item == null) { Armour.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[2].Item == null) { Helmet.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[3].Item == null) { Torch.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[4].Item == null) { Necklace.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[5].Item == null) { LeftBracelet.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[6].Item == null) { RightBracelet.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[7].Item == null) { LeftRing.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[8].Item == null) { RightRing.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[9].Item == null) { Amulet.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[10].Item == null) { Belt.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[11].Item == null) { Boots.Index = -1; }
            if (GameScene.Scene.CharacterDialog.Grid[12].Item == null) { Stone.Index = -1; }

            for (int i = 0; i < MapObject.User.Equipment.Length; i++)
            {
                if (MapObject.User.Equipment[i] == null) continue;
                UpdateCharacterDura(MapObject.User.Equipment[i]);
            }
        }
        public void UpdateCharacterDura(UserItem item)
        {
            int Warning = item.MaxDura / 2;
            int Danger = item.MaxDura / 5;
            ushort AmuletWarning = (ushort)(item.Info.StackSize / 2);
            ushort AmuletDanger = (ushort)(item.Info.StackSize / 5);

            switch (item.Info.Type)
            {
                case ItemType.Amulet: //Based on stacks of 5000
                    if (item.Count > AmuletWarning)
                        Amulet.Index = 2134;
                    if (item.Count <= AmuletWarning)
                        Amulet.Index = 2135;
                    if (item.Count <= AmuletDanger)
                        Amulet.Index = 2136;
                    if (item.Count == 0)
                        Amulet.Index = -1;
                    break;
                case ItemType.Armour:
                    if (item.CurrentDura > Warning)
                        Armour.Index = 2149;
                    if (item.CurrentDura <= Warning)
                        Armour.Index = 2150;
                    if (item.CurrentDura <= Danger)
                        Armour.Index = 2151;
                    if (item.CurrentDura == 0)
                        Armour.Index = -1;
                    break;
                case ItemType.Belt:
                    if (item.CurrentDura > Warning)
                        Belt.Index = 2158;
                    if (item.CurrentDura <= Warning)
                        Belt.Index = 2159;
                    if (item.CurrentDura <= Danger)
                        Belt.Index = 2160;
                    if (item.CurrentDura == 0)
                        Belt.Index = -1;
                    break;
                case ItemType.Boots:
                    if (item.CurrentDura > Warning)
                        Boots.Index = 2152;
                    if (item.CurrentDura <= Warning)
                        Boots.Index = 2153;
                    if (item.CurrentDura <= Danger)
                        Boots.Index = 2154;
                    if (item.CurrentDura == 0)
                        Boots.Index = -1;
                    break;
                case ItemType.Bracelet:
                    if (GameScene.Scene.CharacterDialog.Grid[(byte)EquipmentSlot.BraceletR].Item != null && item.UniqueID == GameScene.Scene.CharacterDialog.Grid[(byte)EquipmentSlot.BraceletR].Item.UniqueID)
                    {
                        if (item.CurrentDura > Warning)
                            RightBracelet.Index = 2143;
                        if (item.CurrentDura <= Warning)
                            RightBracelet.Index = 2144;
                        if (item.CurrentDura <= Danger)
                            RightBracelet.Index = 2145;
                        if (item.CurrentDura == 0)
                            RightBracelet.Index = -1;
                    }
                    else if (GameScene.Scene.CharacterDialog.Grid[(byte)EquipmentSlot.BraceletL].Item != null && item.UniqueID == GameScene.Scene.CharacterDialog.Grid[(byte)EquipmentSlot.BraceletL].Item.UniqueID)
                    {
                        if (item.CurrentDura > Warning)
                            LeftBracelet.Index = 2143;
                        if (item.CurrentDura <= Warning)
                            LeftBracelet.Index = 2144;
                        if (item.CurrentDura <= Danger)
                            LeftBracelet.Index = 2145;
                        if (item.CurrentDura == 0)
                            LeftBracelet.Index = -1;
                    }
                    break;
                case ItemType.Helmet:
                    if (item.CurrentDura > Warning)
                        Helmet.Index = 2155;
                    if (item.CurrentDura <= Warning)
                        Helmet.Index = 2156;
                    if (item.CurrentDura <= Danger)
                        Helmet.Index = 2157;
                    if (item.CurrentDura == 0)
                        Helmet.Index = -1;
                    break;
                case ItemType.Necklace:
                    if (item.CurrentDura > Warning)
                        Necklace.Index = 2122;
                    if (item.CurrentDura <= Warning)
                        Necklace.Index = 2123;
                    if (item.CurrentDura <= Danger)
                        Necklace.Index = 2124;
                    if (item.CurrentDura == 0)
                        Necklace.Index = -1;
                    break;
                case ItemType.Ring:
                    if (GameScene.Scene.CharacterDialog.Grid[(byte)EquipmentSlot.RingR].Item != null && item.UniqueID == GameScene.Scene.CharacterDialog.Grid[(byte)EquipmentSlot.RingR].Item.UniqueID)
                    {
                        if (item.CurrentDura > Warning)
                            RightRing.Index = 2131;
                        if (item.CurrentDura <= Warning)
                            RightRing.Index = 2132;
                        if (item.CurrentDura <= Danger)
                            RightRing.Index = 2133;
                        if (item.CurrentDura == 0)
                            RightRing.Index = -1;
                    }
                    else if (GameScene.Scene.CharacterDialog.Grid[(byte)EquipmentSlot.RingL].Item != null && item.UniqueID == GameScene.Scene.CharacterDialog.Grid[(byte)EquipmentSlot.RingL].Item.UniqueID)
                    {
                        if (item.CurrentDura > Warning)
                            LeftRing.Index = 2131;
                        if (item.CurrentDura <= Warning)
                            LeftRing.Index = 2132;
                        if (item.CurrentDura <= Danger)
                            LeftRing.Index = 2133;
                        if (item.CurrentDura == 0)
                            LeftRing.Index = -1;
                    }
                    break;
                case ItemType.Stone:
                    if (item.CurrentDura == 0)
                        Stone.Index = 2137;
                    break;
                case ItemType.Mount:
                    if (item.CurrentDura > Warning)
                        Mount.Index = 2140;
                    if (item.CurrentDura <= Warning)
                        Mount.Index = 2141;
                    if (item.CurrentDura <= Danger)
                        Mount.Index = 2142;
                    if (item.CurrentDura == 0)
                        Mount.Index = -1;
                    break;
                case ItemType.Torch:
                    if (item.CurrentDura > Warning)
                        Torch.Index = 2146;
                    if (item.CurrentDura <= Warning)
                        Torch.Index = 2147;
                    if (item.CurrentDura <= Danger)
                        Torch.Index = 2148;
                    if (item.CurrentDura == 0)
                        Torch.Index = -1;
                    break;
                case ItemType.Weapon:
                    if (item.CurrentDura > Warning)
                        Weapon.Index = 2125;
                    if (item.CurrentDura <= Warning)
                        Weapon.Index = 2126;
                    if (item.CurrentDura <= Danger)
                        Weapon.Index = 2127;
                    if (item.CurrentDura == 0)
                        Weapon.Index = -1;
                    break;
            }
        }

        public override void Hide()
        {
            if (!Visible) return;
            Visible = false;
            GameScene.Scene.DuraStatusPanel.Character.Index = 2113;
        }
        public override void Show()
        {
            if (Visible) return;
            Visible = true;
            GameScene.Scene.DuraStatusPanel.Character.Index = 2110;

            GetCharacterDura();
        }
    }
}
