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
    public sealed class MainDialog : MirWindowFrame
    {
        public static UserObject User
        {
            get { return MapObject.User; }
            set { MapObject.User = value; }
        }

        public MirImageControl ExperienceBar, WeightBar, LeftCap, RightCap;
        public MirHudIconButton GameShopButton, MenuButton, InventoryButton, CharacterButton, SkillButton, QuestButton, OptionButton;
        public MirControl HealthOrb;
        public MirLabel HealthLabel, ManaLabel, TopLabel, BottomLabel, LevelLabel, CharacterName, ExperienceLabel, GoldLabel, WeightLabel, SpaceLabel, AModeLabel, PModeLabel, SModeLabel;
        public HeroInfoPanel HeroInfoPanel;
        public HeroBehaviourPanel HeroBehaviourPanel;

        public MirSkinButton HeroMenuButton, HeroSummonButton;
        public MirSkinButton AttackModeButton, PetModeButton, SoundModeButton, LangModeButton, AutoPotHudButton, AutoCastHudButton;
        public MirSkinButton AutoLootHudButton => AutoPotHudButton;
        public MirSkinButton AutoAssistHudButton => AutoCastHudButton;
        public MirLabel MapCoordsLabel;

        private readonly MirVitalOrb _vitalOrb;
        private readonly MirSkinProgressBar _xpBar;
        private readonly MirSkinProgressBar _bagBar;
        private readonly MirStatBadge _weightBadge;
        private readonly MirStatBadge _goldBadge;
        private readonly MirItemSlot[] _quickSkillSlots = new MirItemSlot[10];
        private readonly MirSpriteBox[] _quickSkillIcons = new MirSpriteBox[10];
        private readonly MirImageControl[] _quickSkillCooldowns = new MirImageControl[10];
        private readonly MirItemCell[] _quickBeltCells = new MirItemCell[5];
        private readonly MirLabel _barHintLabel;
        private readonly int _centerX, _centerW, _rightX;
        private byte _savedVolume = 100;
        private bool _previewMode;

        public bool HPOnly
        {
            get { return User != null && User.Class == MirClass.Warrior && User.Level < 26; }
        }

        public MainDialog() : this(Math.Min(Settings.ScreenWidth, 980)) { }

        public MainDialog(int width)
        {
            int w = Math.Max(780, width);
            const int h = 192;
            FooterStyle = WindowFooterStyle.Slim;
            ShowHeader = false;
            ShowWatermark = true;
            ShowCloseButton = false;
            Movable = false;
            Sort = false;
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, Settings.ScreenHeight - h);

            var hc = ContentBounds;
            _centerX = hc.X + 122;
            int rightClusterW = 152;
            _centerW = Math.Max(480, hc.Width - 122 - rightClusterW);
            _rightX = _centerX + _centerW + 12;
            int rw = Math.Max(120, hc.Right - _rightX - 4);

            LeftCap = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            RightCap = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };

            // Left: Dragon-Crest MirVitalOrb (104x124) + Level/Name inset badges (1:1 blueprint)
            _vitalOrb = new MirVitalOrb
            {
                Parent = this,
                Location = new Point(hc.X + 6, hc.Y + 2),
                Size = new Size(104, 124),
                ShowValues = true,
                ShowPrefix = Settings.HPView,
            };

            HealthOrb = new MirControl
            {
                Parent = this,
                Location = _vitalOrb.Location,
                Size = _vitalOrb.Size,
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
                Location = new Point(hc.X + 4, hc.Y + 128),
                Size = new Size(34, 22),
                NotControl = true,
            };
            LevelLabel = new MirLabel
            {
                Parent = lvBox,
                AutoSize = false,
                Location = new Point(2, 2),
                Size = new Size(30, 18),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 232, 148),
                OutLine = true,
                NotControl = true,
            };

            var nameBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(hc.X + 40, hc.Y + 128),
                Size = new Size(74, 22),
                NotControl = true,
            };
            CharacterName = new MirLabel
            {
                Parent = nameBox,
                AutoSize = false,
                Location = new Point(2, 2),
                Size = new Size(70, 18),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(242, 238, 226),
                OutLine = true,
                NotControl = true,
            };

            // Center Top Row: Map/Coords + 6 Slim Mode Chips (exact blueprint coordinates at 980px width)
            bool fullCenter = _centerW >= 670;
            int coordsW = fullCenter ? 220 : Math.Max(110, _centerW - 446);
            MapCoordsLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(_centerX, hc.Y + 4),
                Size = new Size(coordsW, 18),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = Color.FromArgb(234, 222, 186),
                OutLine = true,
                NotControl = true,
            };

            int chipX = _centerX + coordsW + 6;
            int atkW = fullCenter ? 72 : 66;
            int petW = fullCenter ? 72 : 66;
            int sndW = fullCenter ? 72 : 64;
            int lngW = fullCenter ? 68 : 58;
            int lootW = fullCenter ? 68 : 62;
            int gap = fullCenter ? 6 : 4;
            int assistW = Math.Max(56, (_centerX + _centerW) - (chipX + atkW + petW + sndW + lngW + lootW + gap * 5));

            AttackModeButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(chipX, hc.Y + 2),
                Size = new Size(atkW, 18),
                Text = UiKit.L("攻击: 和平", "ATK: Peace"),
                Hint = UiKit.L("点击切换攻击模式 (Ctrl+H)", "Click to cycle Attack Mode (Ctrl+H)"),
            };
            AttackModeButton.Click += (o, e) => GameScene.Scene?.ChangeAttackMode();
            chipX += atkW + gap;

            PetModeButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(chipX, hc.Y + 2),
                Size = new Size(petW, 18),
                Text = UiKit.L("宝宝: 休息", "Pet: Rest"),
                Hint = UiKit.L("点击切换宠物攻击模式 (Ctrl+A)", "Click to cycle Pet Mode (Ctrl+A)"),
            };
            PetModeButton.Click += (o, e) => GameScene.Scene?.ChangePetMode();
            chipX += petW + gap;

            SoundModeButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(chipX, hc.Y + 2),
                Size = new Size(sndW, 18),
                Text = UiKit.L("声音: 开启", "Sound: On"),
                Hint = UiKit.L("点击开关游戏音效", "Click to mute/unmute audio"),
            };
            SoundModeButton.Click += (o, e) => ToggleMuteSound();
            chipX += sndW + gap;

            LangModeButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(chipX, hc.Y + 2),
                Size = new Size(lngW, 18),
                Text = UiKit.IsChinese() ? "中文/EN" : "EN/中文",
                Hint = UiKit.L("实时切换中文 / English", "Switch language live (Chinese / English)"),
            };
            LangModeButton.Click += (o, e) =>
            {
                string next = UiKit.IsChinese() ? "English" : "Chinese";
                GameScene.Scene?.SwitchLanguage(next);
            };
            chipX += lngW + gap;

            AutoPotHudButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(chipX, hc.Y + 2),
                Size = new Size(lootW, 18),
                Text = UiKit.L("自动拾取", "Auto-Loot"),
                Selected = Settings.AutoLoot,
                Hint = UiKit.L("点击开关自动拾取周围地面掉落物品", "Toggle automatic pickup of nearby ground items"),
            };
            AutoPotHudButton.Click += (o, e) =>
            {
                Settings.AutoLoot = !Settings.AutoLoot;
                Settings.Save();
            };
            chipX += lootW + gap;

            AutoCastHudButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(chipX, hc.Y + 2),
                Size = new Size(assistW, 18),
                Text = UiKit.L("挂机辅助", "Auto-Hunt"),
                Hint = UiKit.L("点击开关自动锁定/战斗挂机辅助", "Toggle automatic combat & target lock assist"),
            };
            AutoCastHudButton.Click += (o, e) => GameScene.Scene?.TargetSelectorDialog?.ToggleAutoAttack();

            // Center Inset: 10 Quick Skill Slots (F1..F10) + Divider + 5 Quick Belt Slots (1..5) + Hint + Gold Bar
            var barInset = new MirInsetBox
            {
                Parent = this,
                Location = new Point(_centerX, hc.Y + 26),
                Size = new Size(_centerW, 90),
                NotControl = true,
            };

            int skillStep = _centerW >= 670 ? 44 : 38;
            for (int i = 0; i < 10; i++)
            {
                int slotIdx = i;
                var qSlot = new MirItemSlot
                {
                    Parent = barInset,
                    Location = new Point(8 + i * skillStep, 8),
                    Size = new Size(38, 36),
                    NotControl = false,
                    Sound = SoundList.ButtonA,
                };
                qSlot.Click += (o, e) =>
                {
                    if (!_previewMode)
                        GameScene.Scene?.UseSpell(slotIdx + 1);
                };
                var iconBox = new MirSpriteBox
                {
                    Parent = qSlot,
                    Location = new Point(2, 2),
                    Size = new Size(34, 30),
                    Library = Libraries.MagIcon,
                    Index = -1,
                    ScaleToFit = true,
                };
                _ = new MirLabel
                {
                    Parent = qSlot,
                    AutoSize = false,
                    Location = new Point(2, 1),
                    Size = new Size(24, 14),
                    Font = new Font(Settings.FontName, 7F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(255, 228, 134),
                    OutLine = true,
                    NotControl = true,
                    Text = $"F{i + 1}",
                };
                var cd = new MirImageControl
                {
                    Library = Libraries.Prguse2,
                    Parent = qSlot,
                    Location = new Point(2, 2),
                    NotControl = true,
                    UseOffSet = true,
                    Opacity = 0.6F,
                    Visible = false,
                };
                _quickSkillSlots[i] = qSlot;
                _quickSkillIcons[i] = iconBox;
                _quickSkillCooldowns[i] = cd;
            }

            int divX = _centerW >= 670 ? 450 : (8 + 10 * skillStep + 2);
            _ = new MirDivider
            {
                Parent = barInset,
                Orientation = DividerOrientation.Vertical,
                Location = new Point(divX, 8),
                Size = new Size(6, 74),
            };

            int beltStartX = divX + 10;
            int beltStep = _centerW >= 670 ? 42 : Math.Max(36, (_centerW - beltStartX - 8) / 5);
            for (int i = 0; i < 5; i++)
            {
                var pCell = new MirItemCell
                {
                    Parent = barInset,
                    Location = new Point(beltStartX + i * beltStep, 8),
                    Size = new Size(38, 36),
                    GridType = MirGridType.Inventory,
                    ItemSlot = i,
                    Library = Libraries.Items,
                };
                _ = new MirLabel
                {
                    Parent = pCell,
                    AutoSize = false,
                    Location = new Point(2, 1),
                    Size = new Size(16, 14),
                    Font = new Font(Settings.FontName, 7F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(204, 232, 255),
                    OutLine = true,
                    NotControl = true,
                    Text = $"{i + 1}",
                };
                _quickBeltCells[i] = pCell;
            }

            _barHintLabel = new MirLabel
            {
                Parent = barInset,
                AutoSize = false,
                Location = new Point(10, 50),
                Size = new Size(_centerW - 20, 16),
                Font = new Font(Settings.FontName, 7F),
                ForeColour = Color.FromArgb(164, 166, 176),
                OutLine = true,
                NotControl = true,
                Text = UiKit.L("快捷技能栏 (F1 - F10 · 右键技能绑定)                     快捷腰带 (1 - 5 · 瞬间补给)",
                               "Quick Skills (F1-F10 · F11 to bind)                     Quick Belt (1-5 · Instant Use)"),
            };

            _bagBar = new MirSkinProgressBar
            {
                Parent = barInset,
                Style = MirProgressStyle.Slim,
                Tone = MirProgressTone.Gold,
                Location = new Point(10, 70),
                Size = new Size(_centerW - 20, 10),
                Ratio = 0f,
            };

            // Center Bottom Full-Width EXP Bar (1:1 blueprint)
            _xpBar = new MirSkinProgressBar
            {
                Parent = this,
                Style = MirProgressStyle.Standard,
                Tone = MirProgressTone.Xp,
                Location = new Point(_centerX, hc.Y + 126),
                Size = new Size(_centerW, 22),
                LabelText = "EXP  0.00%",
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
                Visible = false,
                NotControl = true,
            };

            // Right Cluster: Vertical Divider + 2 Circular Medallions + 5 Sapphire Icons + Weight & Gold Badges
            _ = new MirDivider
            {
                Parent = this,
                Orientation = DividerOrientation.Vertical,
                Location = new Point(_rightX - 8, hc.Y + 4),
                Size = new Size(6, 146),
            };

            GameShopButton = new MirHudIconButton
            {
                Parent = this,
                Kind = MirHudIconKind.ShopMedallion,
                Location = new Point(_rightX + 20, hc.Y + 6),
                Size = new Size(44, 42),
                Sound = SoundList.ButtonC,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GameShopKey, CMain.InputKeys.GetKey(KeybindOptions.GameShop)),
            };
            GameShopButton.Click += (o, e) =>
            {
                if (GameScene.Scene?.GameShopDialog == null) return;
                if (!GameScene.Scene.GameShopDialog.Visible) GameScene.Scene.GameShopDialog.Show();
                else GameScene.Scene.GameShopDialog.Hide();
            };

            MenuButton = new MirHudIconButton
            {
                Parent = this,
                Kind = MirHudIconKind.MenuMedallion,
                Location = new Point(_rightX + 78, hc.Y + 5),
                Size = new Size(44, 44),
                Sound = SoundList.ButtonC,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Menu),
            };
            MenuButton.Click += (o, e) =>
            {
                if (GameScene.Scene?.MenuDialog == null) return;
                if (!GameScene.Scene.MenuDialog.Visible) GameScene.Scene.MenuDialog.Show();
                else GameScene.Scene.MenuDialog.Hide();
            };

            CharacterButton = new MirHudIconButton
            {
                Parent = this,
                Kind = MirHudIconKind.Character,
                Location = new Point(_rightX + 2, hc.Y + 58),
                Size = new Size(26, 26),
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CharacterKey, CMain.InputKeys.GetKey(KeybindOptions.Equipment)),
            };
            CharacterButton.Click += (o, e) =>
            {
                if (GameScene.Scene?.CharacterDialog == null) return;
                if (GameScene.Scene.CharacterDialog.Visible && GameScene.Scene.CharacterDialog.CharacterPage.Visible)
                    GameScene.Scene.CharacterDialog.Hide();
                else
                {
                    GameScene.Scene.CharacterDialog.Show();
                    GameScene.Scene.CharacterDialog.ShowCharacterPage();
                }
            };

            InventoryButton = new MirHudIconButton
            {
                Parent = this,
                Kind = MirHudIconKind.Inventory,
                Location = new Point(_rightX + 30, hc.Y + 58),
                Size = new Size(26, 26),
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InventoryKey, CMain.InputKeys.GetKey(KeybindOptions.Inventory)),
            };
            InventoryButton.Click += (o, e) =>
            {
                if (GameScene.Scene?.InventoryDialog == null) return;
                if (GameScene.Scene.InventoryDialog.Visible) GameScene.Scene.InventoryDialog.Hide();
                else GameScene.Scene.InventoryDialog.Show();
            };

            SkillButton = new MirHudIconButton
            {
                Parent = this,
                Kind = MirHudIconKind.Skills,
                Location = new Point(_rightX + 58, hc.Y + 58),
                Size = new Size(26, 26),
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SkillsKey, CMain.InputKeys.GetKey(KeybindOptions.Skills)),
            };
            SkillButton.Click += (o, e) =>
            {
                if (GameScene.Scene?.CharacterDialog == null) return;
                if (GameScene.Scene.CharacterDialog.Visible && GameScene.Scene.CharacterDialog.SkillPage.Visible)
                    GameScene.Scene.CharacterDialog.Hide();
                else
                {
                    GameScene.Scene.CharacterDialog.Show();
                    GameScene.Scene.CharacterDialog.ShowSkillPage();
                }
            };

            QuestButton = new MirHudIconButton
            {
                Parent = this,
                Kind = MirHudIconKind.Quests,
                Location = new Point(_rightX + 86, hc.Y + 58),
                Size = new Size(26, 26),
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.QuestsKey, CMain.InputKeys.GetKey(KeybindOptions.Quests)),
            };
            QuestButton.Click += (o, e) =>
            {
                if (GameScene.Scene?.QuestLogDialog == null) return;
                if (!GameScene.Scene.QuestLogDialog.Visible) GameScene.Scene.QuestLogDialog.Show();
                else GameScene.Scene.QuestLogDialog.Hide();
            };

            OptionButton = new MirHudIconButton
            {
                Parent = this,
                Kind = MirHudIconKind.Options,
                Location = new Point(_rightX + 114, hc.Y + 58),
                Size = new Size(26, 26),
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.OptionsKey, CMain.InputKeys.GetKey(KeybindOptions.Options)),
            };
            OptionButton.Click += (o, e) =>
            {
                if (GameScene.Scene?.OptionDialog == null) return;
                if (!GameScene.Scene.OptionDialog.Visible) GameScene.Scene.OptionDialog.Show();
                else GameScene.Scene.OptionDialog.Hide();
            };

            _weightBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Weight,
                Location = new Point(_rightX + 2, hc.Y + 94),
                Size = new Size(rw - 4, 22),
                Text = "0",
                SecondaryText = "0",
            };

            _goldBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(_rightX + 2, hc.Y + 124),
                Size = new Size(rw - 4, 22),
                PrimaryColour = UiKit.GoldValueColour,
                Bold = true,
                Text = "0",
            };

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
                Hint = UiKit.L("点击拾取/放下金币", "Click to pick up gold"),
            };
            GoldLabel.Click += (o, e) =>
            {
                if (GameScene.SelectedCell == null)
                    GameScene.PickedUpGold = !GameScene.PickedUpGold && GameScene.Gold > 0;
            };

            // Hero control buttons (shown cleanly above the right wing only when player owns a Hero)
            HeroMenuButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(_rightX + 4, -24),
                Size = new Size(44, 22),
                Text = UiKit.L("英雄", "Hero"),
                Visible = false,
            };
            HeroMenuButton.Click += (o, e) => GameScene.Scene?.HeroMenuPanel?.Toggle();

            HeroSummonButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Accent,
                Location = new Point(_rightX + 52, -24),
                Size = new Size(44, 22),
                Text = UiKit.L("召唤", "Sum"),
                Visible = false,
            };
            HeroSummonButton.Click += (o, e) => Network.Enqueue(new C.Chat { Message = "@SUMMONHERO" });

            HeroInfoPanel = new HeroInfoPanel { Parent = this, Visible = false };

            AModeLabel = new MirLabel
            {
                AutoSize = true,
                ForeColour = UiKit.GoldValueColour,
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
                ForeColour = UiKit.PositiveColour,
                OutLine = true,
                OutLineColour = Color.Black,
                Parent = this,
                Location = new Point(w - 130, -463),
                Visible = false,
                NotControl = true,
            };
        }

        public void ApplyPreviewData(string mapText, string name, int level, int hp, int maxHp, int mp, int maxMp,
            float expRatio, string expText, int[] skillIcons, UserItem[] beltItems, int remWeight, int freeSlots, long gold)
        {
            _previewMode = true;
            Visible = true;
            MapCoordsLabel.Text = mapText;
            CharacterName.Text = name;
            LevelLabel.Text = level.ToString();
            _vitalOrb.ShowPrefix = true;
            _vitalOrb.SetVitals(hp, maxHp, mp, maxMp, hpOnly: false);

            AttackModeButton.Text = UiKit.L("攻击: 和平", "ATK: Peace");
            PetModeButton.Text = UiKit.L("宝宝: 休息", "Pet: Rest");
            SoundModeButton.Text = UiKit.L("声音: 开启", "Sound: On");
            LangModeButton.Text = "中文/EN";
            AutoPotHudButton.Text = UiKit.L("自动拾取", "Auto-Loot");
            AutoPotHudButton.Selected = true;
            AutoCastHudButton.Text = UiKit.L("挂机辅助", "Auto-Hunt");
            AutoCastHudButton.Selected = false;

            for (int i = 0; i < _quickSkillSlots.Length; i++)
            {
                _quickSkillSlots[i].Selected = (i == 0);
                _quickSkillIcons[i].Index = (skillIcons != null && i < skillIcons.Length) ? skillIcons[i] : -1;
                _quickSkillCooldowns[i].Visible = false;
            }
            for (int i = 0; i < _quickBeltCells.Length; i++)
                _quickBeltCells[i].CustomItemArray = beltItems;

            _bagBar.Ratio = 0.72f;
            _xpBar.Ratio = expRatio;
            _xpBar.LabelText = expText;
            _weightBadge.Text = remWeight.ToString();
            _weightBadge.SecondaryText = freeSlots.ToString();
            _goldBadge.Text = gold.ToString("###,###,##0");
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

        public void Process()
        {
            if (_previewMode) return;
            if (GameScene.Scene == null) return;

            string atkShort;
            switch (GameScene.Scene.AMode)
            {
                case AttackMode.Peace:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_Peace);
                    atkShort = UiKit.L("和平", "Peace");
                    break;
                case AttackMode.Group:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_Group);
                    atkShort = UiKit.L("编组", "Group");
                    break;
                case AttackMode.Guild:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_Guild);
                    atkShort = UiKit.L("行会", "Guild");
                    break;
                case AttackMode.EnemyGuild:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_EnemyGuild);
                    atkShort = UiKit.L("敌对", "Enemy");
                    break;
                case AttackMode.RedBrown:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_RedBrown);
                    atkShort = UiKit.L("善恶", "PK");
                    break;
                case AttackMode.All:
                    AModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttackMode_All);
                    atkShort = UiKit.L("全体", "All");
                    break;
                default:
                    atkShort = UiKit.L("和平", "Peace");
                    break;
            }
            AttackModeButton.Text = UiKit.L($"攻击: {atkShort}", $"ATK: {atkShort}");
            AttackModeButton.Active = GameScene.Scene.AMode == AttackMode.All || GameScene.Scene.AMode == AttackMode.RedBrown;

            string petShort;
            switch (GameScene.Scene.PMode)
            {
                case PetMode.Both:
                    PModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PetMode_Both);
                    petShort = UiKit.L("攻守", "Both");
                    break;
                case PetMode.MoveOnly:
                    PModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PetMode_MoveOnly);
                    petShort = UiKit.L("跟随", "Move");
                    break;
                case PetMode.AttackOnly:
                    PModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PetMode_AttackOnly);
                    petShort = UiKit.L("攻击", "Atk");
                    break;
                case PetMode.None:
                    PModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PetMode_None);
                    petShort = UiKit.L("休息", "Rest");
                    break;
                case PetMode.FocusMasterTarget:
                    PModeLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PetMode_FocusMasterTarget);
                    petShort = UiKit.L("集火", "Focus");
                    break;
                default:
                    petShort = UiKit.L("攻守", "Both");
                    break;
            }
            PetModeButton.Text = UiKit.L($"宝宝: {petShort}", $"Pet: {petShort}");
            PetModeButton.Selected = GameScene.Scene.PMode == PetMode.AttackOnly || GameScene.Scene.PMode == PetMode.FocusMasterTarget;

            SoundModeButton.Text = Settings.Volume > 0
                ? UiKit.L("声音: 开启", "Sound: On")
                : UiKit.L("声音: 静音", "Sound: Off");
            SoundModeButton.Selected = Settings.Volume == 0;

            LangModeButton.Text = UiKit.IsChinese() ? "中文/EN" : "EN/中文";

            AutoPotHudButton.Text = UiKit.L("自动拾取", "Auto-Loot");
            AutoPotHudButton.Selected = Settings.AutoLoot;

            bool assistActive = GameScene.Scene.TargetSelectorDialog != null && GameScene.Scene.TargetSelectorDialog.AutoAttackActive;
            AutoCastHudButton.Text = UiKit.L("挂机辅助", "Auto-Hunt");
            AutoCastHudButton.Active = assistActive;

            SModeLabel.Text = Settings.SkillMode
                ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SkillModeTilde)
                : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SkillModeCtrl);

            if (User == null) return;

            var map = GameScene.Scene.MapControl;
            if (map != null)
            {
                MapCoordsLabel.Text = $"{map.Title} ({User.CurrentLocation.X}, {User.CurrentLocation.Y})";
            }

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
            string expStr = $"EXP  {expPct * 100:0.##}%   ({User.Experience:N0} / {User.MaxExperience:N0})";
            _xpBar.LabelText = expStr;
            ExperienceLabel.Text = expStr;

            int totalSlots = Math.Max(1, User.Inventory.Length);
            int freeSlots = User.Inventory.Count(t => t == null);
            int maxWeight = Math.Max(1, MapObject.User.Stats[Stat.BagWeight]);
            int remWeight = maxWeight - MapObject.User.CurrentBagWeight;
            _bagBar.Ratio = Math.Clamp((totalSlots - freeSlots) / (float)totalSlots, 0f, 1f);
            _weightBadge.Text = remWeight.ToString();
            _weightBadge.SecondaryText = freeSlots.ToString();
            WeightLabel.Text = remWeight.ToString();
            SpaceLabel.Text = freeSlots.ToString();

            _goldBadge.Text = GameScene.Gold.ToString("###,###,##0");
            GoldLabel.Text = string.Empty;

            // Update integrated 10-slot quick skill bar (F1..F10)
            for (int i = 0; i < _quickSkillSlots.Length; i++)
            {
                int keyIndex = i + 1;
                ClientMagic bound = null;
                if (User.Magics != null)
                {
                    for (int m = 0; m < User.Magics.Count; m++)
                    {
                        if (User.Magics[m].Key == keyIndex)
                        {
                            bound = User.Magics[m];
                            break;
                        }
                    }
                }

                _quickSkillSlots[i].Selected = (i == 0 && bound != null);
                if (bound != null)
                {
                    _quickSkillIcons[i].Index = bound.Icon * 2;
                    _quickSkillSlots[i].Hint = GameLanguage.ClientTextMap.GetLocalization(
                        ClientTextKeys.SkillMpCooldownKey, bound.Name,
                        bound.BaseCost + (bound.LevelCost * bound.Level),
                        Functions.PrintTimeSpanFromMilliSeconds(bound.Delay), $"F{keyIndex}");

                    long timeLeft = bound.CastTime + bound.Delay - CMain.Time;
                    if (timeLeft >= 100 && bound.Delay > 0 && CMain.Time <= bound.CastTime + bound.Delay)
                    {
                        const int totalFrames = 22;
                        int delayPerFrame = Math.Max(1, (int)(bound.Delay / totalFrames));
                        int frame = Math.Clamp(totalFrames - (int)(timeLeft / delayPerFrame), 0, totalFrames - 1);
                        _quickSkillCooldowns[i].Visible = true;
                        _quickSkillCooldowns[i].Index = 1260 + frame;
                    }
                    else
                    {
                        _quickSkillCooldowns[i].Visible = false;
                    }
                }
                else
                {
                    _quickSkillIcons[i].Index = -1;
                    _quickSkillSlots[i].Hint = UiKit.L($"快捷技能位 F{keyIndex}（按 F11 打开技能界面绑定）", $"Quick Skill F{keyIndex} (press F11 to bind)");
                    _quickSkillCooldowns[i].Visible = false;
                }
            }
        }
    }
    public sealed class ChatDialog : MirWindowFrame
    {
        public List<ChatHistory> FullHistory = new List<ChatHistory>();
        public List<ChatHistory> History = new List<ChatHistory>();
        public List<MirRichTextLine> ChatLines = new List<MirRichTextLine>();

        public List<ChatItem> LinkedItems = new List<ChatItem>();

        public MirSkinButton HomeButton, UpButton, EndButton, DownButton, PositionBar;
        public MirImageControl CountBar;
        public MirTextBox ChatTextBox => _chatInput.InnerTextBox;
        public Font ChatFont = new Font(Settings.FontName, 8F);
        public string LastPM = string.Empty;

        public int StartIndex, LineCount = 9, WindowSize;
        public string ChatPrefix = "";

        public bool Transparent;

        private readonly MirSkinTabBar _tabBar;
        private readonly MirInsetBox _chatLog;
        private readonly MirSkinScrollBar _scrollBar;
        private readonly MirSkinButton _channelButton;
        private readonly MirSkinInput _chatInput;
        private readonly MirSkinButton _sendButton;
        private int _activeChannelTab; // 0=All, 1=Nearby, 2=Whisper, 3=Group, 4=Guild, 5=System
        private int _sendChannelIndex;
        private bool _previewMode;

        private static readonly (string Zh, string En, string Prefix)[] SendChannels =
        {
            ("附近 ▾", "Near ▾", ""),
            ("喊话 ▾", "Sht ▾", "!"),
            ("私聊 ▾", "PM ▾", "/"),
            ("组队 ▾", "Grp ▾", "!!"),
            ("行会 ▾", "Gld ▾", "!~"),
        };

        public ChatDialog()
        {
            const int cw = 462;
            const int defaultH = 228;
            FooterStyle = WindowFooterStyle.Slim;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = false;
            Title = UiKit.L("世界频道 · 聊天与系统消息", "World Channel · Chat & System");
            Size = new Size(cw, defaultH);
            int mainY = GameScene.Scene?.MainDialog?.Location.Y ?? (Settings.ScreenHeight - 192);
            Location = new Point(6, Math.Max(4, mainY - defaultH - 4));
            CloseClicked += (o, e) => Visible = false;

            KeyPress += ChatPanel_KeyPress;
            KeyDown += ChatPanel_KeyDown;
            MouseWheel += ChatPanel_MouseWheel;

            _tabBar = new MirSkinTabBar
            {
                Parent = this,
            };
            _tabBar.SetTabs(
                UiKit.L("全部", "All"),
                UiKit.L("附近", "Near"),
                UiKit.L("私聊", "PM"),
                UiKit.L("组队", "Party"),
                UiKit.L("行会", "Guild"),
                UiKit.L("系统", "Sys"));
            _tabBar.SelectedIndex = 0;
            _tabBar.SelectedChanged += (o, idx) =>
            {
                _activeChannelTab = idx;
                StartIndex = Math.Max(0, History.Count - LineCount);
                Update();
            };

            _chatLog = new MirInsetBox
            {
                Parent = this,
                NotControl = true,
            };

            _scrollBar = new MirSkinScrollBar
            {
                Parent = this,
                Maximum = 0,
                Value = 0,
            };
            _scrollBar.ValueChanged += (o, e) =>
            {
                if (_previewMode) return;
                if (StartIndex != _scrollBar.Value)
                {
                    StartIndex = Math.Clamp(_scrollBar.Value, 0, Math.Max(0, History.Count - 1));
                    Update();
                }
            };

            _channelButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Text = UiKit.L(SendChannels[0].Zh, SendChannels[0].En),
            };
            _channelButton.Click += (o, e) =>
            {
                _sendChannelIndex = (_sendChannelIndex + 1) % SendChannels.Length;
                ApplySendChannel(_sendChannelIndex);
            };

            _chatInput = new MirSkinInput
            {
                Parent = this,
                Placeholder = UiKit.L("按回车输入消息（支持原生中文拼音 IME）...", "Press Enter to chat..."),
                MaxLength = Globals.MaxChatLength,
                Font = ChatFont,
                CanLoseFocus = true,
            };
            _chatInput.KeyPress += ChatTextBox_KeyPress;
            _chatInput.KeyDown += ChatTextBox_KeyDown;
            _chatInput.KeyUp += ChatTextBox_KeyUp;

            _sendButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Standard,
                Text = UiKit.L("发 送", "Send"),
            };
            _sendButton.Click += (o, e) => SubmitCurrentInput();

            // Hidden legacy compatibility buttons
            HomeButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            UpButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            DownButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            EndButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            PositionBar = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            CountBar = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };

            Relayout();
        }

        private void ApplySendChannel(int index)
        {
            _sendChannelIndex = Math.Clamp(index, 0, SendChannels.Length - 1);
            var ch = SendChannels[_sendChannelIndex];
            _channelButton.Text = UiKit.L(ch.Zh, ch.En);
            ChatPrefix = ch.Prefix;
        }

        private void Relayout()
        {
            var cc = ContentBounds;
            _tabBar.Location = new Point(cc.X + 4, cc.Y + 4);
            _tabBar.Size = new Size(cc.Width - 8, 22);

            int inpY = cc.Bottom - 26;
            int logH = Math.Max(48, inpY - (cc.Y + 30) - 6);
            _chatLog.Location = new Point(cc.X + 4, cc.Y + 30);
            _chatLog.Size = new Size(cc.Width - 22, logH);

            _scrollBar.Location = new Point(cc.Right - 16, cc.Y + 30);
            _scrollBar.Size = new Size(12, logH);

            _channelButton.Location = new Point(cc.X + 4, inpY + 2);
            _channelButton.Size = new Size(46, 20);

            _chatInput.Location = new Point(cc.X + 54, inpY);
            _chatInput.Size = new Size(cc.Width - 118, 24);

            _sendButton.Location = new Point(cc.Right - 60, inpY);
            _sendButton.Size = new Size(56, 24);

            LineCount = Math.Max(3, (logH - 12) / 22);
        }

        public void ApplyPreviewData(params RichTextSpan[][] rows) => ApplyPreviewData(368, rows);

        public void ApplyPreviewData(int height, params RichTextSpan[][] rows)
        {
            _previewMode = true;
            Visible = true;
            Size = new Size(462, Math.Max(180, height));
            Relayout();
            _tabBar.SelectedIndex = 0;
            _scrollBar.Maximum = 20;
            _scrollBar.Value = 18;
            _chatInput.Text = string.Empty;

            for (int i = 0; i < ChatLines.Count; i++)
                ChatLines[i].Dispose();
            ChatLines.Clear();

            int rowStep = height <= 240 ? 22 : 24;
            int maxRows = Math.Max(1, (_chatLog.Size.Height - 10) / rowStep);
            int count = Math.Min(rows.Length, maxRows);
            for (int idx = 0; idx < count; idx++)
            {
                var line = new MirRichTextLine
                {
                    Parent = _chatLog,
                    Location = new Point(8, 6 + idx * rowStep),
                    Size = new Size(_chatLog.Size.Width - 16, 20),
                    Font = ChatFont,
                    OutLine = true,
                    NotControl = true,
                };
                line.SetSpans(rows[idx]);
                ChatLines.Add(line);
            }
        }

        public void SetChatText(string newText)
        {
            string newMsg = ChatTextBox.Text + newText;
            if (newMsg.Length > Globals.MaxChatLength) return;

            ChatTextBox.Text = newMsg;
            _chatInput.SetFocus();
            ChatTextBox.TextBox.SelectionLength = 0;
            ChatTextBox.TextBox.SelectionStart = ChatTextBox.Text.Length;
        }

        // debug bridge: send a chat/command line without keyboard input
        public void SendChat(string text)
        {
            ChatTextBox.Text = text;
            SubmitCurrentInput();
        }

        private void SubmitCurrentInput()
        {
            if (!string.IsNullOrEmpty(ChatTextBox.Text))
            {
                string msg = ChatTextBox.Text;

                if (msg.ToUpper() == "@LEVELEFFECT")
                    Settings.LevelEffect = !Settings.LevelEffect;

                if (msg.ToUpper() == "@TARGETDEAD")
                    Settings.TargetDead = !Settings.TargetDead;

                Network.Enqueue(new C.Chat
                {
                    Message = msg,
                    LinkedItems = new List<ChatItem>(LinkedItems)
                });

                if (msg[0] == '/')
                {
                    string[] parts = msg.Split(' ');
                    if (parts.Length > 0)
                        LastPM = parts[0];
                }
            }

            ChatTextBox.Text = string.Empty;
            LinkedItems.Clear();
            if (Program.Form != null && Program.Form.ActiveControl == ChatTextBox.TextBox)
                Program.Form.ActiveControl = null;
        }

        private void ChatTextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            switch (e.KeyChar)
            {
                case (char)Keys.Enter:
                    e.Handled = true;
                    SubmitCurrentInput();
                    break;
                case (char)Keys.Escape:
                    e.Handled = true;
                    ChatTextBox.Text = string.Empty;
                    LinkedItems.Clear();
                    if (Program.Form != null && Program.Form.ActiveControl == ChatTextBox.TextBox)
                        Program.Form.ActiveControl = null;
                    break;
            }
        }

        private bool MatchesActiveTab(ChatType type)
        {
            switch (_activeChannelTab)
            {
                case 1: // Nearby
                    return type == ChatType.Normal || type == ChatType.LineMessage ||
                           type == ChatType.Shout || type == ChatType.Shout2 || type == ChatType.Shout3 ||
                           type == ChatType.Announcement;
                case 2: // Whisper
                    return type == ChatType.WhisperIn || type == ChatType.WhisperOut ||
                           type == ChatType.Relationship || type == ChatType.Mentor;
                case 3: // Party
                    return type == ChatType.Group;
                case 4: // Guild
                    return type == ChatType.Guild;
                case 5: // System
                    return type == ChatType.System || type == ChatType.System2 ||
                           type == ChatType.Hint || type == ChatType.LevelUp || type == ChatType.Announcement;
                default:
                    return true;
            }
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
                    GameScene.Scene?.ChatNoticeDialog?.ShowNotice(RegexFunctions.CleanChatString(text));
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
            int chatWidth = Math.Max(140, _chatLog.Size.Width - 16);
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

                    chat.Add(text.Substring(index, Math.Max(1, offset - 1)));
                    index = newIndex;
                }
            }

            chat.Add(text.Substring(index, text.Length - index));

            bool atBottom = StartIndex >= Math.Max(0, History.Count - LineCount);
            for (int i = 0; i < chat.Count; i++)
                FullHistory.Add(new ChatHistory { Text = chat[i], BackColour = backColour, ForeColour = foreColour, Type = type });

            if (atBottom)
                StartIndex = int.MaxValue;

            Update();
        }

        public void Update()
        {
            if (_previewMode) return;

            History = new List<ChatHistory>();
            for (int i = 0; i < FullHistory.Count; i++)
            {
                var entry = FullHistory[i];
                switch (entry.Type)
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

                if (!MatchesActiveTab(entry.Type)) continue;
                History.Add(entry);
            }

            for (int i = 0; i < ChatLines.Count; i++)
                ChatLines[i].Dispose();
            ChatLines.Clear();

            int maxStart = Math.Max(0, History.Count - LineCount);
            if (StartIndex > maxStart) StartIndex = maxStart;
            if (StartIndex < 0) StartIndex = 0;

            _scrollBar.Maximum = maxStart;
            _scrollBar.Value = StartIndex;

            int y = 6;
            int chatLineWidth = Math.Max(100, _chatLog.Size.Width - 16);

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
                            Color = Color.FromArgb(255, 224, 96),
                            HoverColor = Color.White,
                            PressedColor = Color.Gold,
                            Sound = SoundList.ButtonC,
                            LinkTag = $"ITEM:{capturedItem.UniqueID}",
                            OnMouseLeave = () => GameScene.Scene?.DisposeItemLabel(),
                            OnClick = () => GameScene.Scene?.CreateItemLabel(capturedItem),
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
                    Location = new Point(8, y),
                    Size = new Size(chatLineWidth, 20),
                    OutLine = true,
                    Parent = _chatLog,
                    Font = ChatFont,
                    CatchLineClick = true,
                };
                lineControl.MouseWheel += ChatPanel_MouseWheel;
                lineControl.OnLineClick = plain =>
                {
                    string[] parts = plain.Split(':', ' ');
                    if (parts.Length == 0) return;

                    string name = Regex.Replace(parts[0], "[^A-Za-z0-9]", "");
                    if (string.IsNullOrEmpty(name)) return;
                    _chatInput.SetFocus();
                    ChatTextBox.Text = string.Format("/{0} ", name);
                    ChatTextBox.TextBox.SelectionLength = 0;
                    ChatTextBox.TextBox.SelectionStart = ChatTextBox.Text.Length;
                };
                lineControl.SetSpans(spans);
                ChatLines.Add(lineControl);

                y += 22;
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
                    if (StartIndex >= History.Count - 1) return;
                    StartIndex++;
                    break;
                case Keys.End:
                    if (StartIndex >= History.Count - 1) return;
                    StartIndex = Math.Max(0, History.Count - LineCount);
                    break;
                case Keys.PageUp:
                    if (StartIndex == 0) return;
                    StartIndex -= LineCount;
                    break;
                case Keys.PageDown:
                    if (StartIndex >= History.Count - 1) return;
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
                    if (!Visible) Visible = true;
                    _chatInput.SetFocus();
                    if (e.KeyChar == '!') ChatTextBox.Text = "!";
                    else if (e.KeyChar == '@') ChatTextBox.Text = "@";
                    else if (!string.IsNullOrEmpty(ChatPrefix)) ChatTextBox.Text = ChatPrefix;

                    ChatTextBox.TextBox.SelectionLength = 0;
                    ChatTextBox.TextBox.SelectionStart = ChatTextBox.Text.Length;
                    e.Handled = true;
                    break;
                case '/':
                    if (!Visible) Visible = true;
                    _chatInput.SetFocus();
                    ChatTextBox.Text = string.IsNullOrEmpty(LastPM) ? "/" : LastPM + " ";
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
            if (StartIndex >= Math.Max(0, History.Count - LineCount) && count <= 0) return;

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

            int bottom = DisplayRectangle.Bottom;
            int cw = Size.Width;
            switch (WindowSize)
            {
                case 0: Size = new Size(cw, 228); break;
                case 1: Size = new Size(cw, 296); break;
                case 2: Size = new Size(cw, 368); break;
            }

            Relayout();
            Location = new Point(Location.X, Math.Max(4, bottom - Size.Height));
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
        public MirSkinButton SizeButton, SettingsButton, NormalButton, ShoutButton, WhisperButton, LoverButton, MentorButton, GroupButton, GuildButton, ReportButton, TradeButton;

        public ChatControlBar()
        {
            int cw = 462;
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Size = new Size(cw, 22);
            Location = new Point(6, Math.Max(4, (GameScene.Scene?.ChatDialog?.Location.Y ?? 300) - 24));
            Visible = false; // ChatDialog now integrates tabs & channel selector directly

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiKit.DefaultTheme, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, opacity: 0.88f);
            };

            int bx = 4;
            const int bw = 40;
            const int bh = 18;

            MirSkinButton MakeBtn(int x, int w, string text, string hint, Action onClick)
            {
                var btn = new MirSkinButton
                {
                    Parent = this,
                    Variant = MirButtonVariant.Slim,
                    Location = new Point(x, 2),
                    Size = new Size(w, bh),
                    Text = text,
                    Hint = hint,
                };
                if (onClick != null) btn.Click += (o, e) => onClick();
                return btn;
            }

            NormalButton = MakeBtn(bx, bw, UiKit.L("综合", "All"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_All), () => ToggleChatFilter("All")); bx += bw + 2;
            ShoutButton = MakeBtn(bx, bw, UiKit.L("喊话", "Sht"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Short), () => ToggleChatFilter("Shout")); bx += bw + 2;
            WhisperButton = MakeBtn(bx, bw, UiKit.L("私聊", "PM"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Whisper), () => ToggleChatFilter("Whisper")); bx += bw + 2;
            GroupButton = MakeBtn(bx, bw, UiKit.L("组队", "Grp"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Group), () => ToggleChatFilter("Group")); bx += bw + 2;
            GuildButton = MakeBtn(bx, bw, UiKit.L("行会", "Gld"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Guild), () => { Settings.ShowGuildChat = !Settings.ShowGuildChat; ToggleChatFilter("Guild"); }); bx += bw + 2;
            LoverButton = MakeBtn(bx, bw, UiKit.L("伴侣", "Lov"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Lover), () => ToggleChatFilter("Lover")); bx += bw + 2;
            MentorButton = MakeBtn(bx, bw, UiKit.L("师徒", "Mnt"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Chat_Mentor), () => ToggleChatFilter("Mentor")); bx += bw + 2;
            TradeButton = MakeBtn(bx, bw, UiKit.L("交易", "Trd"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.TradeKey, CMain.InputKeys.GetKey(KeybindOptions.Trade)), () => Network.Enqueue(new C.TradeRequest()));

            ReportButton = MakeBtn(cw - 134, 40, UiKit.L("举报", "Rpt"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Report), () => GameScene.Scene.ReportDialog.Visible = !GameScene.Scene.ReportDialog.Visible);
            ReportButton.Visible = false;

            SizeButton = MakeBtn(cw - 92, 42, UiKit.L("尺寸", "Size"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Size), () =>
            {
                GameScene.Scene.ChatDialog.ChangeSize();
                Location = new Point(Location.X, GameScene.Scene.ChatDialog.DisplayRectangle.Top - Size.Height);
            });

            SettingsButton = MakeBtn(cw - 46, 42, UiKit.L("过滤", "Opt"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ChatSettings), () =>
            {
                if (GameScene.Scene.ChatOptionDialog.Visible) GameScene.Scene.ChatOptionDialog.Hide();
                else GameScene.Scene.ChatOptionDialog.Show();
            });

            ToggleChatFilter("All");
        }

        public void ToggleChatFilter(string chatFilter)
        {
            NormalButton.Selected = false;
            ShoutButton.Selected = false;
            WhisperButton.Selected = false;
            LoverButton.Selected = false;
            MentorButton.Selected = false;
            GroupButton.Selected = false;
            GuildButton.Selected = false;

            if (GameScene.Scene?.ChatDialog == null) return;
            GameScene.Scene.ChatDialog.ChatPrefix = "";

            switch (chatFilter)
            {
                case "All": NormalButton.Selected = true; GameScene.Scene.ChatDialog.ChatPrefix = ""; break;
                case "Shout": ShoutButton.Selected = true; GameScene.Scene.ChatDialog.ChatPrefix = "!"; break;
                case "Whisper": WhisperButton.Selected = true; GameScene.Scene.ChatDialog.ChatPrefix = "/"; break;
                case "Group": GroupButton.Selected = true; GameScene.Scene.ChatDialog.ChatPrefix = "!!"; break;
                case "Guild": GuildButton.Selected = true; GameScene.Scene.ChatDialog.ChatPrefix = "!~"; break;
                case "Lover": LoverButton.Selected = true; GameScene.Scene.ChatDialog.ChatPrefix = ":)"; break;
                case "Mentor": MentorButton.Selected = true; GameScene.Scene.ChatDialog.ChatPrefix = "!#"; break;
            }
        }
    }

    public sealed class SkillBarDialog : MirImageControl
    {
        private readonly MirSkinButton _switchBindsButton;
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
            Visible = false;

            BeforeDraw += MagicKeyDialog_BeforeDraw;

            _switchBindsButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(8, 5),
                Size = new Size(28, 36),
                Text = "1",
                Hint = UiKit.L("点击切换技能栏第 1/2 页 (F1-F8 / Ctrl+F1-F8)", "Click to toggle Skill Bar Page 1/2 (F1-F8 / Ctrl+F1-F8)"),
            };
            _switchBindsButton.Click += (o, e) =>
            {
                if (BarIndex == 0)
                    _displayPage = _displayPage == 0 ? 1 : 0;
                Update();
            };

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
                    GameScene.Scene?.UseSpell(j + (8 * ActivePageIndex));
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
                ForeColour = UiKit.GoldTitleColour,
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
            return new Point(Math.Max(264, (Settings.ScreenWidth - Size.Width) / 2), 6 + BarIndex * 50);
        }

        private void SkillBar_OnMoving(object sender, MouseEventArgs e)
        {
            if (BarIndex * 2 >= Settings.SkillbarLocation.Length) return;
            Settings.SkillbarLocation[BarIndex, 0] = this.Location.X;
            Settings.SkillbarLocation[BarIndex, 1] = this.Location.Y;
        }

        private string GetKey(int barindex, int i)
        {
            if ((barindex == 0) && (i == 1)) return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill1);
            if ((barindex == 0) && (i == 2)) return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill2);
            if ((barindex == 0) && (i == 3)) return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill3);
            if ((barindex == 0) && (i == 4)) return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill4);
            if ((barindex == 0) && (i == 5)) return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill5);
            if ((barindex == 0) && (i == 6)) return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill6);
            if ((barindex == 0) && (i == 7)) return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill7);
            if ((barindex == 0) && (i == 8)) return CMain.InputKeys.GetKey(KeybindOptions.Bar1Skill8);
            if ((barindex == 1) && (i == 1)) return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill1);
            if ((barindex == 1) && (i == 2)) return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill2);
            if ((barindex == 1) && (i == 3)) return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill3);
            if ((barindex == 1) && (i == 4)) return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill4);
            if ((barindex == 1) && (i == 5)) return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill5);
            if ((barindex == 1) && (i == 6)) return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill6);
            if ((barindex == 1) && (i == 7)) return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill7);
            if ((barindex == 1) && (i == 8)) return CMain.InputKeys.GetKey(KeybindOptions.Bar2Skill8);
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
                Cells[i - 1].Hint = UiKit.L($"快捷技能位 {key}（打开技能界面 F11 绑定技能）", $"Quick Skill Slot {key} (press F11 to bind a skill)");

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

    public sealed class MiniMapDialog : MirWindowFrame
    {
        public MirImageControl LightSetting, NewMail;
        public MirSkinButton ToggleButton, BigMapButton, MailButton;
        public MirLabel LocationLabel, MapNameLabel;
        public MirLabel AModeLabel, PModeLabel;
        public List<MirLabel> QuestIcons = new List<MirLabel>();

        private readonly MirInsetBox _radarInset;
        private readonly MirInsetBox _infoInset;
        private readonly MirLabel _legendLabel;
        private readonly MirSkinButton _worldMapFooterBtn;
        private readonly MirSkinButton _autoPathFooterBtn;
        private float _fade = 1F;
        private bool _bigMode = true;
        private bool _previewMode;

        public MiniMapDialog()
        {
            const int w = 228;
            const int h = 368;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = false;
            CenterTitle = false;
            Movable = true;
            Sort = false;
            Title = UiKit.L("比奇省 (0, 0)", "Map (0, 0)");
            Size = new Size(w, h);
            Location = new Point(Settings.ScreenWidth - w - 4, 4);

            var mc = ContentBounds;
            var mf = FooterBounds;

            BigMapButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(178, 7),
                Size = new Size(40, 17),
                Text = UiKit.L("大地图", "Map"),
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BigMapKey, CMain.InputKeys.GetKey(KeybindOptions.Bigmap)),
            };
            BigMapButton.Click += (o, e) => GameScene.Scene?.BigMapDialog?.Toggle();

            ToggleButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(156, 7),
                Size = new Size(19, 17),
                Text = "−",
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MiniMapKey, CMain.InputKeys.GetKey(KeybindOptions.Minimap)),
            };
            ToggleButton.Click += (o, e) => Toggle();

            _radarInset = new MirInsetBox
            {
                Parent = this,
                Location = new Point(mc.X + 4, mc.Y + 4),
                Size = new Size(mc.Width - 8, 198),
                NotControl = true,
            };
            _radarInset.AfterDraw += RadarInset_AfterDraw;

            _infoInset = new MirInsetBox
            {
                Parent = this,
                Location = new Point(mc.X + 4, mc.Y + 208),
                Size = new Size(mc.Width - 8, 82),
                NotControl = true,
            };

            _legendLabel = new MirLabel
            {
                Parent = _infoInset,
                AutoSize = false,
                Location = new Point(8, 8),
                Size = new Size(_infoInset.Size.Width - 16, 66),
                Font = new Font(Settings.FontName, 7.5F),
                ForeColour = Color.FromArgb(212, 210, 198),
                OutLine = true,
                NotControl = true,
                Text = UiKit.L("• 安全区：允许摆摊/交易\n• 绿点 NPC · 金点 任务\n• 红点 怪物 · 白点 自己",
                               "• Safe Zone: Trade/Stall\n• Green NPC · Gold Quest\n• Red Mob · White Self"),
            };

            MailButton = new MirSkinButton
            {
                Parent = _infoInset,
                Variant = MirButtonVariant.Slim,
                Location = new Point(_infoInset.Size.Width - 36, _infoInset.Size.Height - 24),
                Size = new Size(28, 18),
                Text = UiKit.L("信", "M"),
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Mail),
                Visible = false,
            };
            MailButton.Click += (o, e) => GameScene.Scene?.MailListDialog?.Toggle();

            NewMail = new MirImageControl
            {
                Index = 544,
                Location = new Point(_infoInset.Size.Width - 20, _infoInset.Size.Height - 26),
                Parent = _infoInset,
                Library = Libraries.Prguse,
                Visible = false,
                NotControl = true,
            };

            LightSetting = new MirImageControl
            {
                Index = 2093,
                Library = Libraries.Prguse,
                Parent = _infoInset,
                Location = new Point(_infoInset.Size.Width - 24, 6),
                Visible = false,
                NotControl = true,
            };

            _worldMapFooterBtn = new MirSkinButton
            {
                Parent = this,
                Location = new Point(mf.X + 2, mf.Y + 1),
                Size = new Size(96, 22),
                Text = UiKit.L("世界大地图 (B)", "World Map (B)"),
            };
            _worldMapFooterBtn.Click += (o, e) => GameScene.Scene?.BigMapDialog?.Toggle();

            _autoPathFooterBtn = new MirSkinButton
            {
                Parent = this,
                Location = new Point(mf.Right - 96, mf.Y + 1),
                Size = new Size(94, 22),
                Text = UiKit.L("跨图寻路", "Auto-Route"),
            };
            _autoPathFooterBtn.Click += (o, e) =>
            {
                var bm = GameScene.Scene?.BigMapDialog;
                if (bm != null && !bm.Visible) bm.Show();
            };

            // Hidden compatibility labels
            MapNameLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            LocationLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            AModeLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            PModeLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
        }

        public void ApplyPreviewData(string title)
        {
            _previewMode = true;
            _bigMode = true;
            Visible = true;
            Title = title;
            ToggleButton.Visible = false;
            MailButton.Visible = false;
            NewMail.Visible = false;
            LightSetting.Visible = false;
            SetBigMode();
        }

        private void RadarInset_AfterDraw(object sender, EventArgs e)
        {
            if (!Visible || !_radarInset.Visible) return;

            var r = new Rectangle(_radarInset.DisplayLocation.X, _radarInset.DisplayLocation.Y, _radarInset.Size.Width, _radarInset.Size.Height);
            var inner = new Rectangle(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12);

            MapControl map = _previewMode ? null : GameScene.Scene?.MapControl;
            if (_previewMode || map == null || map.MiniMap <= 0 || Libraries.MiniMap == null || MapObject.User == null)
            {
                // Stylized dark topographic radar map (exact 1:1 blueprint preview & fallback)
                DXManager.FillRect(inner, Color.FromArgb(245, 22, 28, 22));
                DXManager.StrokeRect(new Rectangle(inner.X + 38, inner.Y + 34, 104, 108), Color.FromArgb(200, 128, 110, 74), 2);
                DXManager.FillRect(new Rectangle(inner.X + 86, inner.Y + 6, 8, inner.Height - 12), Color.FromArgb(145, 86, 74, 52));
                DXManager.FillRect(new Rectangle(inner.X + 6, inner.Y + 84, inner.Width - 12, 8), Color.FromArgb(145, 86, 74, 52));
                for (int k = 0; k < 6; k++)
                    DXManager.FillRect(new Rectangle(inner.X + 90 + k * 9, inner.Y + 86 - k * 8, 4, 4), Color.FromArgb(230, 255, 214, 96));
                DXManager.FillRect(new Rectangle(inner.X + 87, inner.Y + 85, 6, 6), Color.White);
                DXManager.FillRect(new Rectangle(inner.X + 54, inner.Y + 58, 5, 5), Color.FromArgb(255, 92, 232, 118));
                DXManager.FillRect(new Rectangle(inner.X + 124, inner.Y + 116, 5, 5), Color.FromArgb(255, 92, 232, 118));
                DXManager.FillRect(new Rectangle(inner.X + 146, inner.Y + 38, 6, 6), Color.FromArgb(255, 255, 218, 68));
                DXManager.FillRect(new Rectangle(inner.X + 26, inner.Y + 148, 5, 5), Color.FromArgb(255, 236, 72, 66));
                DXManager.FillRect(new Rectangle(inner.X + 158, inner.Y + 154, 5, 5), Color.FromArgb(255, 236, 72, 66));
                for (int i = 0; i < QuestIcons.Count; i++) QuestIcons[i].Visible = false;
                return;
            }

            Rectangle viewRect = new Rectangle(0, 0, inner.Width, inner.Height);
            Point drawLocation = inner.Location;

            Size miniMapSize = Libraries.MiniMap.GetSize(map.MiniMap);
            if (miniMapSize.Width <= 0 || miniMapSize.Height <= 0 || map.Width <= 0 || map.Height <= 0) return;

            float scaleX = miniMapSize.Width / (float)map.Width;
            float scaleY = miniMapSize.Height / (float)map.Height;

            viewRect.Location = new Point(
                (int)(scaleX * MapObject.User.CurrentLocation.X) - viewRect.Width / 2,
                (int)(scaleY * MapObject.User.CurrentLocation.Y) - viewRect.Height / 2);

            if (viewRect.Right >= miniMapSize.Width) viewRect.X = miniMapSize.Width - viewRect.Width;
            if (viewRect.Bottom >= miniMapSize.Height) viewRect.Y = miniMapSize.Height - viewRect.Height;
            if (viewRect.X < 0) viewRect.X = 0;
            if (viewRect.Y < 0) viewRect.Y = 0;

            DXManager.FillRect(inner, Color.FromArgb(245, 16, 20, 16));
            Libraries.MiniMap.Draw(map.MiniMap, viewRect, drawLocation, Color.White, _fade);

            int startPointX = (int)(viewRect.X / scaleX);
            int startPointY = (int)(viewRect.Y / scaleY);
            int iconCount = 0;

            foreach (var ob in MapControl.Objects.Values)
            {
                if (ob.Race == ObjectType.Item || ob.Dead || ob.Race == ObjectType.Spell || ob.Sneaking) continue;
                float x = ((ob.CurrentLocation.X - startPointX) * scaleX) + drawLocation.X;
                float y = ((ob.CurrentLocation.Y - startPointY) * scaleY) + drawLocation.Y;
                if (x < inner.Left || x >= inner.Right - 2 || y < inner.Top || y >= inner.Bottom - 2) continue;

                Color colour;
                if ((GroupDialog.GroupList.Contains(ob.Name) && MapObject.User != ob) || ob.Name.EndsWith(string.Format("({0})", MapObject.User.Name)))
                    colour = Color.FromArgb(100, 170, 255);
                else if (ob is PlayerObject)
                    colour = Color.White;
                else if (ob is NPCObject || ob.AI == 6)
                    colour = Color.FromArgb(92, 232, 118);
                else
                    colour = Color.FromArgb(236, 72, 66);

                int dotSz = ob == MapObject.User ? 5 : 4;
                DXManager.FillRect(new Rectangle((int)x - dotSz / 2, (int)y - dotSz / 2, dotSz, dotSz), colour);

                if (ob is NPCObject npc && npc.GetAvailableQuests(true).Any())
                {
                    string text = "";
                    Color color = Color.Empty;
                    switch (npc.QuestIcon)
                    {
                        case QuestIcon.ExclamationBlue: color = Color.DodgerBlue; text = "!"; break;
                        case QuestIcon.ExclamationYellow: color = Color.Yellow; text = "!"; break;
                        case QuestIcon.ExclamationGreen: color = Color.Green; text = "!"; break;
                        case QuestIcon.QuestionBlue: color = Color.DodgerBlue; text = "?"; break;
                        case QuestIcon.QuestionWhite: color = Color.White; text = "?"; break;
                        case QuestIcon.QuestionYellow: color = Color.Yellow; text = "?"; break;
                        case QuestIcon.QuestionGreen: color = Color.Green; text = "?"; break;
                    }

                    int lx = (int)(x - DisplayLocation.X) - 6;
                    int ly = (int)(y - DisplayLocation.Y) - 10;
                    MirLabel icon;
                    if (QuestIcons.Count > iconCount)
                    {
                        icon = QuestIcons[iconCount];
                        icon.Text = text;
                        icon.ForeColour = color;
                        icon.Location = new Point(lx, ly);
                        icon.Visible = true;
                    }
                    else
                    {
                        icon = new MirLabel
                        {
                            AutoSize = true,
                            Parent = this,
                            Font = new Font(Settings.FontName, 9f, FontStyle.Bold),
                            DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                            Text = text,
                            ForeColour = color,
                            Location = new Point(lx, ly),
                            NotControl = true,
                            Visible = true,
                        };
                        QuestIcons.Add(icon);
                    }
                    iconCount++;
                }
            }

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
            else
            {
                _bigMode = false;
                SetSmallMode();
                _fade = 0F;
            }
            Redraw();
        }

        private void SetSmallMode()
        {
            Size = new Size(228, 72);
            ToggleButton.Text = "+";
            _radarInset.Visible = false;
            _infoInset.Visible = false;
            var mf = FooterBounds;
            _worldMapFooterBtn.Location = new Point(mf.X + 2, mf.Y + 1);
            _autoPathFooterBtn.Location = new Point(mf.Right - 96, mf.Y + 1);
            for (int i = 0; i < QuestIcons.Count; i++) QuestIcons[i].Visible = false;

            if (GameScene.Scene?.DuraStatusPanel != null)
                GameScene.Scene.DuraStatusPanel.Location = new Point(Location.X + Size.Width - 46, Location.Y + Size.Height + 2);
        }

        private void SetBigMode()
        {
            Size = new Size(228, 368);
            ToggleButton.Text = "−";
            _radarInset.Visible = true;
            _infoInset.Visible = true;
            var mf = FooterBounds;
            _worldMapFooterBtn.Location = new Point(mf.X + 2, mf.Y + 1);
            _autoPathFooterBtn.Location = new Point(mf.Right - 96, mf.Y + 1);

            if (GameScene.Scene?.DuraStatusPanel != null)
                GameScene.Scene.DuraStatusPanel.Location = new Point(Location.X + Size.Width - 46, Location.Y + Size.Height + 2);
        }

        public void Process()
        {
            if (_previewMode) return;
            MapControl map = GameScene.Scene?.MapControl;
            if (map == null || MapObject.User == null) return;

            string locStr = Functions.PointToString(MapObject.User.CurrentLocation);
            MapNameLabel.Text = map.Title;
            LocationLabel.Text = locStr;
            Title = $"{map.Title} ({MapObject.User.CurrentLocation.X}, {MapObject.User.CurrentLocation.Y})";

            if (GameScene.Scene.MainDialog != null)
            {
                GameScene.Scene.MainDialog.SModeLabel.Location = new Point((Location.X - 3) - GameScene.Scene.MainDialog.Location.X, (Size.Height + 150) - Settings.ScreenHeight);
                GameScene.Scene.MainDialog.AModeLabel.Location = new Point((Location.X - 3) - GameScene.Scene.MainDialog.Location.X, (Size.Height + 165) - Settings.ScreenHeight);
                GameScene.Scene.MainDialog.PModeLabel.Location = new Point((Location.X - 3) - GameScene.Scene.MainDialog.Location.X, (Size.Height + 180) - Settings.ScreenHeight);
            }

            if (GameScene.Scene.NewMail)
            {
                MailButton.Visible = true;
                double time = CMain.Time / 100D;
                if (Math.Round(time) % 10 < 5 || GameScene.Scene.NewMailCounter >= 10)
                    NewMail.Visible = true;
                else
                {
                    if (NewMail.Visible) GameScene.Scene.NewMailCounter++;
                    NewMail.Visible = false;
                }
            }
            else
            {
                NewMail.Visible = false;
                MailButton.Visible = false;
            }
        }
    }
    public sealed class InspectDialog : MirWindowFrame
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

        public MirSkinButton CloseButton, GroupButton, FriendButton, MailButton, TradeButton, ObserveButton;
        public MirButton LoverButton;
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
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Visible = false;
            Title = "";
            Size = new Size(w, h);
            Location = new Point(536, 36);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;
            var hRect = HeaderBounds;

            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            NameLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(32, 4),
                Size = new Size(Math.Max(40, w - 64), Math.Max(18, hRect.Height)),
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 9.5F, FontStyle.Bold),
                ForeColour = UiKit.GoldTitleColour,
                OutLine = true,
                NotControl = false,
                Text = UiKit.L("观察角色", "Inspect"),
            };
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
                ForeColour = UiKit.GoldTitleColour,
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
            GroupButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 2, f.Y + 1), Size = new Size(bw, 22), Text = UiKit.L("组队", "Grp"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InviteToGroup) };
            GroupButton.Click += (o, e) =>
            {
                if (GroupDialog.GroupList.Count >= Globals.MaxGroup)
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupHasMaxMembers), ChatType.System);
                    return;
                }
                if (GroupDialog.GroupList.Count > 0 && GroupDialog.GroupList[0] != MapObject.User.Name)
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouNotGroupLeader), ChatType.System);
                Network.Enqueue(new C.AddMember { Name = Name });
            };

            FriendButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 2 + (bw + 4) * 1, f.Y + 1), Size = new Size(bw, 22), Text = UiKit.L("好友", "Frd"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AddToFriendsList) };
            FriendButton.Click += (o, e) => Network.Enqueue(new C.AddFriend { Name = Name, Blocked = false });

            MailButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 2 + (bw + 4) * 2, f.Y + 1), Size = new Size(bw, 22), Text = UiKit.L("邮件", "Mail"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SendMail) };
            MailButton.Click += (o, e) => GameScene.Scene.MailComposeLetterDialog.ComposeMail(Name);

            TradeButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 2 + (bw + 4) * 3, f.Y + 1), Size = new Size(bw, 22), Text = UiKit.L("交易", "Trd"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Trade) };
            TradeButton.Click += (o, e) => Network.Enqueue(new C.TradeRequest());

            ObserveButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 2 + (bw + 4) * 4, f.Y + 1), Size = new Size(f.Width - 4 - (bw + 4) * 4, 22), Text = UiKit.L("观战", "Obs"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Observe) };
            ObserveButton.Click += (o, e) =>
            {
                if (AllowObserve)
                    Network.Enqueue(new C.Observe { Name = Name });
                else
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PlayerDisabledObservation), ChatType.System);
            };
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
    public sealed class OptionDialog : MirWindowFrame
    {
        public MirSkinButton SkillModeOn, SkillModeOff;
        public MirSkinButton SkillBarOn, SkillBarOff;
        public MirSkinButton EffectOn, EffectOff;
        public MirSkinButton DropViewOn, DropViewOff;
        public MirSkinButton NameViewOn, NameViewOff;
        public MirSkinButton HPViewOn, HPViewOff;
        public MirSkinButton NewMoveOn, NewMoveOff;
        public MirSkinButton ObserveOn, ObserveOff;
        public MirImageControl SoundBar, MusicSoundBar;
        public MirImageControl VolumeBar, MusicVolumeBar;
        public MirSkinButton CloseButton;

        public MirSkinCheckBox AutoPotCheckBox, AutoCastCheckBox, ComboCheckBox, AutoLootCheckBox;
        public MirSkinButton LangZhButton, LangEnButton;
        private static readonly float[] UiScalePresets = { 0.50f, 0.60f, 0.75f, 0.85f, 1.00f };
        private readonly MirSkinButton[] _uiScaleButtons = new MirSkinButton[5];
        private MirSkinCheckBox _retinaCheck, _nameViewCheck, _dropViewCheck, _effectCheck;
        private MirSkinCheckBox _bgmMuteCheck, _sfxMuteCheck;
        private MirSkinCheckBox _displayDamageCheck, _highlightTargetCheck, _targetDeadCheck, _duraViewCheck, _transparentChatCheck, _rememberAccountCheck;
        private MirLabel _hpPctLabel, _mpPctLabel;
        private MirSkinProgressBar _sfxBar, _bgmBar;
        private MirSkinTabBar _tabBar;
        private MirControl[] _tabPages = new MirControl[4];
        private MirSkinButton[] _shortcutButtons = new MirSkinButton[8];
        private int _activeTab;
        private byte _lastNonZeroBgm = 65;
        private byte _lastNonZeroSfx = 85;
        private bool _previewMode;

        private static readonly (string ZhAction, string EnAction, KeybindOptions? Option, string FallbackKey)[] QuickBinds =
        {
            ("打开随身背包", "Inventory", KeybindOptions.Inventory, "F9"),
            ("打开角色属性", "Character", KeybindOptions.Equipment, "F10"),
            ("打开武学技能", "Skills", KeybindOptions.Skills, "F11"),
            ("打开任务日志", "Quest Log", KeybindOptions.Quests, "J"),
            ("打开世界大地图", "Big Map", KeybindOptions.Bigmap, "B"),
            ("切换迷你地图", "Mini Map", KeybindOptions.Minimap, "M"),
            ("附近目标锁定", "Target Lock", null, "Tab"),
            ("快捷拾取物品", "Quick Pickup", KeybindOptions.Pickup, "Space"),
        };

        public OptionDialog()
        {
            const int w = 486, h = 520;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Visible = false;
            Title = UiKit.L("系统设置 · 画面 / 音效 / 快捷键", "System Options · Display / Audio / Keys");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            BeforeDraw += OptionPanel_BeforeDraw;
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            // 4 blueprint tabs via shared MirSkinTabBar
            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            _tabBar.SetTabs(
                UiKit.L("基础设置", "General"),
                UiKit.L("画面与音效", "Display & Audio"),
                UiKit.L("战斗辅助", "Combat Assist"),
                UiKit.L("快捷键位", "Keybinds"));
            _tabBar.SelectedChanged += (o, idx) => SwitchTab(idx);

            for (int i = 0; i < 4; i++)
            {
                _tabPages[i] = new MirControl
                {
                    Parent = this,
                    Location = new Point(c.X, c.Y + 34),
                    Size = new Size(c.Width, c.Height - 38),
                    BackColour = Color.Transparent,
                    DrawControlTexture = false,
                    Visible = i == 0,
                };
            }

            // === TAB 0: General (1:1 BuildOptionDialogBlueprint + live UI Scale presets) ===
            var p0 = _tabPages[0];
            int y = 0;
            _ = new MirSectionHeader { Parent = p0, Location = new Point(4, y), Size = new Size(c.Width - 8, 22), Text = UiKit.L("语言、缩放与画面渲染 (macOS 2x Retina)", "Language, UI Scale & Display (2x Retina)") };
            var g1 = new MirInsetBox { Parent = p0, Location = new Point(4, y + 26), Size = new Size(c.Width - 8, 112), NotControl = true };
            _ = new MirLabel
            {
                Parent = g1, AutoSize = false, Location = new Point(12, 10), Size = new Size(100, 16),
                Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(228, 224, 212),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter, OutLine = true, NotControl = true,
                Text = UiKit.L("实时界面语言：", "UI Language:"),
            };
            LangZhButton = new MirSkinButton { Parent = g1, Location = new Point(114, 7), Size = new Size(86, 22), Text = "简体中文" };
            LangZhButton.Click += (o, e) => SwitchLanguage("Chinese");
            LangEnButton = new MirSkinButton { Parent = g1, Location = new Point(208, 7), Size = new Size(86, 22), Text = "English" };
            LangEnButton.Click += (o, e) => SwitchLanguage("English");

            _ = new MirLabel
            {
                Parent = g1, AutoSize = false, Location = new Point(12, 37), Size = new Size(100, 16),
                Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(228, 224, 212),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter, OutLine = true, NotControl = true,
                Text = UiKit.L("界面缩放比例：", "UI Scale:"),
            };
            for (int i = 0; i < UiScalePresets.Length; i++)
            {
                float preset = UiScalePresets[i];
                int pct = (int)MathF.Round(preset * 100f);
                var sBtn = new MirSkinButton
                {
                    Parent = g1,
                    Variant = MirButtonVariant.Slim,
                    Location = new Point(114 + i * 62, 36),
                    Size = new Size(56, 20),
                    Text = $"{pct}%",
                    Selected = MathF.Abs(Settings.UiScale - preset) < 0.03f,
                };
                sBtn.Click += (o, e) => ApplyUiScalePreset(preset);
                _uiScaleButtons[i] = sBtn;
            }

            _retinaCheck = new MirSkinCheckBox { Parent = g1, Location = new Point(12, 66), Size = new Size(190, 18), Text = UiKit.L("2x Retina 高清图集与文字", "2x Retina HD Atlas & Text"), Checked = DXManager.DpiScale > 1.5f };
            _retinaCheck.CheckedChanged += (o, e) =>
            {
                if (_previewMode) return;
                GameScene.Scene?.ChatDialog?.ReceiveChat(
                    UiKit.L("Retina 2x 渲染随客户端启动参数 (CRYSTAL_RETINA) 生效，当前帧率限制已同步。",
                        "Retina 2x mode follows startup setting (CRYSTAL_RETINA)."), ChatType.Hint);
            };
            _nameViewCheck = new MirSkinCheckBox { Parent = g1, Location = new Point(220, 66), Size = new Size(196, 18), Text = UiKit.L("显示场景人物/怪物头顶名", "Show Character/Mob Names"), Checked = Settings.NameView };
            _nameViewCheck.CheckedChanged += (o, e) => { if (!_previewMode) { Settings.NameView = _nameViewCheck.Checked; Settings.Save(); } };

            _dropViewCheck = new MirSkinCheckBox { Parent = g1, Location = new Point(12, 86), Size = new Size(190, 18), Text = UiKit.L("始终显示地面掉落物品名", "Always Show Ground Drops"), Checked = Settings.DropView };
            _dropViewCheck.CheckedChanged += (o, e) => { if (!_previewMode) { Settings.DropView = _dropViewCheck.Checked; Settings.Save(); } };

            _effectCheck = new MirSkinCheckBox { Parent = g1, Location = new Point(220, 86), Size = new Size(196, 18), Text = UiKit.L("开启技能光效与昼夜光照", "Skill Effects & Day/Night Light"), Checked = Settings.Effect };
            _effectCheck.CheckedChanged += (o, e) => { if (!_previewMode) { Settings.Effect = _effectCheck.Checked; Settings.Save(); } };

            y += 144;
            _ = new MirSectionHeader { Parent = p0, Location = new Point(4, y), Size = new Size(c.Width - 8, 22), Text = UiKit.L("Opus 音频音量", "Opus Audio Volume") };
            var g2 = new MirInsetBox { Parent = p0, Location = new Point(4, y + 26), Size = new Size(c.Width - 8, 62), NotControl = true };
            _ = new MirLabel
            {
                Parent = g2, AutoSize = false, Location = new Point(12, 11), Size = new Size(68, 16),
                Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(220, 216, 206),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter, OutLine = true, NotControl = true,
                Text = UiKit.L("背景音乐", "BGM"),
            };
            _bgmBar = new MirSkinProgressBar { Parent = g2, Tone = MirProgressTone.Gold, Location = new Point(84, 11), Size = new Size(256, 16), Ratio = Settings.MusicVolume / 100f, LabelText = $"{Settings.MusicVolume}%" };
            MusicSoundBar = new MirImageControl { Parent = g2, Location = _bgmBar.Location, Size = _bgmBar.Size, DrawImage = false, DrawControlTexture = false };
            MusicSoundBar.MouseDown += MusicSoundBar_MouseMove;
            MusicSoundBar.MouseMove += MusicSoundBar_MouseMove;
            MusicVolumeBar = new MirImageControl { Parent = g2, DrawImage = false, Visible = false, NotControl = true };

            _bgmMuteCheck = new MirSkinCheckBox { Parent = g2, Location = new Point(352, 10), Size = new Size(84, 18), Text = UiKit.L("静音", "Mute"), Checked = Settings.MusicVolume == 0 };
            _bgmMuteCheck.CheckedChanged += (o, e) =>
            {
                if (_previewMode) return;
                if (_bgmMuteCheck.Checked)
                {
                    if (Settings.MusicVolume > 0) _lastNonZeroBgm = Settings.MusicVolume;
                    Settings.MusicVolume = 0;
                }
                else
                {
                    Settings.MusicVolume = _lastNonZeroBgm > 0 ? _lastNonZeroBgm : (byte)65;
                }
                Settings.Save();
            };

            _ = new MirLabel
            {
                Parent = g2, AutoSize = false, Location = new Point(12, 38), Size = new Size(68, 16),
                Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(220, 216, 206),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter, OutLine = true, NotControl = true,
                Text = UiKit.L("技能音效", "SFX"),
            };
            _sfxBar = new MirSkinProgressBar { Parent = g2, Tone = MirProgressTone.Mp, Location = new Point(84, 38), Size = new Size(256, 16), Ratio = Settings.Volume / 100f, LabelText = $"{Settings.Volume}%" };
            SoundBar = new MirImageControl { Parent = g2, Location = _sfxBar.Location, Size = _sfxBar.Size, DrawImage = false, DrawControlTexture = false };
            SoundBar.MouseDown += SoundBar_MouseMove;
            SoundBar.MouseMove += SoundBar_MouseMove;
            VolumeBar = new MirImageControl { Parent = g2, DrawImage = false, Visible = false, NotControl = true };

            _sfxMuteCheck = new MirSkinCheckBox { Parent = g2, Location = new Point(352, 37), Size = new Size(84, 18), Text = UiKit.L("静音", "Mute"), Checked = Settings.Volume == 0 };
            _sfxMuteCheck.CheckedChanged += (o, e) =>
            {
                if (_previewMode) return;
                if (_sfxMuteCheck.Checked)
                {
                    if (Settings.Volume > 0) _lastNonZeroSfx = Settings.Volume;
                    Settings.Volume = 0;
                }
                else
                {
                    Settings.Volume = _lastNonZeroSfx > 0 ? _lastNonZeroSfx : (byte)85;
                }
                Settings.Save();
            };

            y += 94;
            _ = new MirSectionHeader { Parent = p0, Location = new Point(4, y), Size = new Size(c.Width - 8, 22), Text = UiKit.L("常用快捷键总览", "Common Keybinds Overview") };
            var g3 = new MirInsetBox { Parent = p0, Location = new Point(4, y + 26), Size = new Size(c.Width - 8, 118), NotControl = true };
            for (int i = 0; i < QuickBinds.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                int bx = 12 + col * 220;
                int by = 8 + row * 27;
                _ = new MirLabel
                {
                    Parent = g3, AutoSize = false, Location = new Point(bx, by + 2), Size = new Size(120, 16),
                    Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(222, 218, 208),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter, OutLine = true, NotControl = true,
                    Text = UiKit.L(QuickBinds[i].ZhAction, QuickBinds[i].EnAction),
                };
                var btn = new MirSkinButton
                {
                    Parent = g3,
                    Variant = MirButtonVariant.Slim,
                    Location = new Point(bx + 126, by),
                    Size = new Size(68, 20),
                    Text = ResolveKeybindLabel(QuickBinds[i].Option, QuickBinds[i].FallbackKey),
                };
                btn.Click += (o, e) =>
                {
                    if (GameScene.Scene?.KeyboardLayoutDialog != null)
                        GameScene.Scene.KeyboardLayoutDialog.Show();
                };
                _shortcutButtons[i] = btn;
            }

            // === TAB 1: Advanced Display & Controls ===
            var p1 = _tabPages[1];
            _ = new MirSectionHeader { Parent = p1, Location = new Point(4, 0), Size = new Size(c.Width - 8, 22), Text = UiKit.L("操控模式与界面细节", "Controls & Interface Preferences") };
            var advBox = new MirInsetBox { Parent = p1, Location = new Point(4, 26), Size = new Size(c.Width - 8, 198), NotControl = true };

            (MirSkinButton On, MirSkinButton Off) AddTogglePair(int col, int row, string caption, string onText, string offText, Action onAct, Action offAct)
            {
                int bx = 12 + col * 218;
                int by = 14 + row * 44;
                _ = new MirLabel
                {
                    Parent = advBox, AutoSize = false, Location = new Point(bx, by), Size = new Size(106, 24),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 8F), ForeColour = UiKit.WarmBodyColour, OutLine = true, NotControl = true,
                    Text = caption,
                };
                var bOn = new MirSkinButton { Parent = advBox, Variant = MirButtonVariant.Slim, Location = new Point(bx + 108, by + 1), Size = new Size(46, 22), Text = onText };
                bOn.Click += (o, e) => onAct();
                var bOff = new MirSkinButton { Parent = advBox, Variant = MirButtonVariant.Slim, Location = new Point(bx + 158, by + 1), Size = new Size(46, 22), Text = offText };
                bOff.Click += (o, e) => offAct();
                return (bOn, bOff);
            }

            (SkillModeOn, SkillModeOff) = AddTogglePair(0, 0, UiKit.L("技能切换键", "Skill Mode"), "~", "Ctrl",
                () => GameScene.Scene?.ChangeSkillMode(false), () => GameScene.Scene?.ChangeSkillMode(true));
            (SkillBarOn, SkillBarOff) = AddTogglePair(1, 0, UiKit.L("快捷技能栏", "Skill Bar"), UiKit.L("开", "On"), UiKit.L("关", "Off"),
                () => Settings.SkillBar = true, () => Settings.SkillBar = false);
            (EffectOn, EffectOff) = AddTogglePair(0, 1, UiKit.L("技能特效", "Effects"), UiKit.L("开", "On"), UiKit.L("关", "Off"),
                () => Settings.Effect = true, () => Settings.Effect = false);
            (DropViewOn, DropViewOff) = AddTogglePair(1, 1, UiKit.L("地面物品名", "Drop Names"), UiKit.L("开", "On"), UiKit.L("关", "Off"),
                () => Settings.DropView = true, () => Settings.DropView = false);
            (NameViewOn, NameViewOff) = AddTogglePair(0, 2, UiKit.L("显示角色名", "Char Names"), UiKit.L("开", "On"), UiKit.L("关", "Off"),
                () => Settings.NameView = true, () => Settings.NameView = false);
            (HPViewOn, HPViewOff) = AddTogglePair(1, 2, UiKit.L("血量显示", "HP View"), UiKit.L("模式1", "M1"), UiKit.L("模式2", "M2"),
                () => { Settings.HPView = true; GameScene.Scene?.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.HpMpMode1), ChatType.Hint); },
                () => { Settings.HPView = false; GameScene.Scene?.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.HpMpMode2), ChatType.Hint); });
            (ObserveOn, ObserveOff) = AddTogglePair(0, 3, UiKit.L("允许观战", "Observe"), UiKit.L("开", "On"), UiKit.L("关", "Off"),
                () => ToggleObserve(true), () => ToggleObserve(false));
            (NewMoveOn, NewMoveOff) = AddTogglePair(1, 3, UiKit.L("移动方式", "Movement"), UiKit.L("新版", "New"), UiKit.L("经典", "Old"),
                () => { Settings.NewMove = true; GameScene.Scene?.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NewMovementStyle), ChatType.Hint); },
                () => { Settings.NewMove = false; GameScene.Scene?.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.OldMovementStyle), ChatType.Hint); });

            _ = new MirSectionHeader { Parent = p1, Location = new Point(4, 232), Size = new Size(c.Width - 8, 22), Text = UiKit.L("额外画面与账号偏好", "Additional Display & Account Options") };
            var extraBox = new MirInsetBox { Parent = p1, Location = new Point(4, 258), Size = new Size(c.Width - 8, 114), NotControl = true };
            _displayDamageCheck = new MirSkinCheckBox { Parent = extraBox, Location = new Point(12, 14), Size = new Size(196, 18), Text = UiKit.L("显示飘字伤害数字", "Show Damage Numbers"), Checked = Settings.DisplayDamage };
            _displayDamageCheck.CheckedChanged += (o, e) => { Settings.DisplayDamage = _displayDamageCheck.Checked; Settings.Save(); };
            _highlightTargetCheck = new MirSkinCheckBox { Parent = extraBox, Location = new Point(220, 14), Size = new Size(196, 18), Text = UiKit.L("高亮当前选中目标", "Highlight Target"), Checked = Settings.HighlightTarget };
            _highlightTargetCheck.CheckedChanged += (o, e) => { Settings.HighlightTarget = _highlightTargetCheck.Checked; Settings.Save(); };
            _targetDeadCheck = new MirSkinCheckBox { Parent = extraBox, Location = new Point(12, 44), Size = new Size(196, 18), Text = UiKit.L("允许选中死亡怪物尸体", "Allow Targeting Dead Mobs"), Checked = Settings.TargetDead };
            _targetDeadCheck.CheckedChanged += (o, e) => { Settings.TargetDead = _targetDeadCheck.Checked; Settings.Save(); };
            _duraViewCheck = new MirSkinCheckBox { Parent = extraBox, Location = new Point(220, 44), Size = new Size(196, 18), Text = UiKit.L("持续显示装备耐久提示", "Always Show Durability"), Checked = Settings.DuraView };
            _duraViewCheck.CheckedChanged += (o, e) => { Settings.DuraView = _duraViewCheck.Checked; Settings.Save(); };
            _transparentChatCheck = new MirSkinCheckBox { Parent = extraBox, Location = new Point(12, 74), Size = new Size(196, 18), Text = UiKit.L("半透明聊天背景", "Transparent Chat"), Checked = Settings.TransparentChat };
            _transparentChatCheck.CheckedChanged += (o, e) => { Settings.TransparentChat = _transparentChatCheck.Checked; Settings.Save(); };
            _rememberAccountCheck = new MirSkinCheckBox { Parent = extraBox, Location = new Point(220, 74), Size = new Size(196, 18), Text = UiKit.L("记住上次登录账号", "Remember Login Account"), Checked = Settings.RememberAccount };
            _rememberAccountCheck.CheckedChanged += (o, e) => { Settings.RememberAccount = _rememberAccountCheck.Checked; Settings.Save(); };

            // === TAB 2: Combat Assist ===
            var p2 = _tabPages[2];
            _ = new MirSectionHeader { Parent = p2, Location = new Point(4, 0), Size = new Size(c.Width - 8, 22), Text = UiKit.L("客户端战斗辅助 (自动喝药 / 拾取 / 蓄力 / 连击)", "Combat Assist (Auto-Pot / Loot / Buff / Combo)") };
            var assistBox = new MirInsetBox { Parent = p2, Location = new Point(4, 26), Size = new Size(c.Width - 8, 346), NotControl = true };

            AutoPotCheckBox = new MirSkinCheckBox { Parent = assistBox, Location = new Point(16, 18), Size = new Size(190, 20), Text = UiKit.L("启用自动喝药", "Auto-Potion"), Checked = Settings.AutoPotEnabled };
            AutoPotCheckBox.CheckedChanged += (o, e) => { Settings.AutoPotEnabled = AutoPotCheckBox.Checked; Settings.Save(); };

            AutoLootCheckBox = new MirSkinCheckBox { Parent = assistBox, Location = new Point(220, 18), Size = new Size(190, 20), Text = UiKit.L("自动拾取地面战利品", "Auto-Loot Drops"), Checked = Settings.AutoLoot };
            AutoLootCheckBox.CheckedChanged += (o, e) => { Settings.AutoLoot = AutoLootCheckBox.Checked; Settings.Save(); };

            AutoCastCheckBox = new MirSkinCheckBox { Parent = assistBox, Location = new Point(16, 46), Size = new Size(190, 20), Text = UiKit.L("自动蓄力/护盾", "Auto-Buff"), Checked = Settings.AutoCastEnabled };
            AutoCastCheckBox.CheckedChanged += (o, e) => { Settings.AutoCastEnabled = AutoCastCheckBox.Checked; Settings.Save(); };

            ComboCheckBox = new MirSkinCheckBox { Parent = assistBox, Location = new Point(220, 46), Size = new Size(190, 20), Text = UiKit.L("自动技能连击", "Auto-Combo"), Checked = Settings.ComboEnabled };
            ComboCheckBox.CheckedChanged += (o, e) => { Settings.ComboEnabled = ComboCheckBox.Checked; Settings.Save(); };

            _ = new MirDivider { Parent = assistBox, Location = new Point(12, 78), Size = new Size(assistBox.Size.Width - 24, 6), NotControl = true };

            _ = new MirLabel { Parent = assistBox, AutoSize = false, Location = new Point(16, 96), Size = new Size(116, 22), ForeColour = Color.FromArgb(255, 176, 166), Font = new Font(Settings.FontName, 8.5F), OutLine = true, NotControl = true, Text = UiKit.L("自动喝红阈值", "HP Threshold") };
            var hpMinus = new MirSkinButton { Parent = assistBox, Variant = MirButtonVariant.Slim, Location = new Point(138, 95), Size = new Size(28, 22), Text = "−" };
            hpMinus.Click += (o, e) => { Settings.AutoPotHpPercent = Math.Clamp(Settings.AutoPotHpPercent - 5, 10, 90); Settings.Save(); };
            _hpPctLabel = new MirLabel { Parent = assistBox, AutoSize = false, Location = new Point(170, 96), Size = new Size(52, 22), DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, Font = new Font(Settings.FontName, 9F, FontStyle.Bold), ForeColour = UiKit.GoldValueColour, OutLine = true, NotControl = true };
            var hpPlus = new MirSkinButton { Parent = assistBox, Variant = MirButtonVariant.Slim, Location = new Point(226, 95), Size = new Size(28, 22), Text = "+" };
            hpPlus.Click += (o, e) => { Settings.AutoPotHpPercent = Math.Clamp(Settings.AutoPotHpPercent + 5, 10, 90); Settings.Save(); };

            _ = new MirLabel { Parent = assistBox, AutoSize = false, Location = new Point(16, 134), Size = new Size(116, 22), ForeColour = Color.FromArgb(156, 204, 255), Font = new Font(Settings.FontName, 8.5F), OutLine = true, NotControl = true, Text = UiKit.L("自动喝蓝阈值", "MP Threshold") };
            var mpMinus = new MirSkinButton { Parent = assistBox, Variant = MirButtonVariant.Slim, Location = new Point(138, 133), Size = new Size(28, 22), Text = "−" };
            mpMinus.Click += (o, e) => { Settings.AutoPotMpPercent = Math.Clamp(Settings.AutoPotMpPercent - 5, 10, 90); Settings.Save(); };
            _mpPctLabel = new MirLabel { Parent = assistBox, AutoSize = false, Location = new Point(170, 134), Size = new Size(52, 22), DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, Font = new Font(Settings.FontName, 9F, FontStyle.Bold), ForeColour = UiKit.CreditValueColour, OutLine = true, NotControl = true };
            var mpPlus = new MirSkinButton { Parent = assistBox, Variant = MirButtonVariant.Slim, Location = new Point(226, 133), Size = new Size(28, 22), Text = "+" };
            mpPlus.Click += (o, e) => { Settings.AutoPotMpPercent = Math.Clamp(Settings.AutoPotMpPercent + 5, 10, 90); Settings.Save(); };

            _ = new MirLabel
            {
                Parent = assistBox, AutoSize = false, Location = new Point(16, 180), Size = new Size(assistBox.Size.Width - 32, 84),
                DrawFormat = TextFormatFlags.WordBreak, Font = new Font(Settings.FontName, 8F), ForeColour = UiKit.MutedLabelColour, OutLine = true, NotControl = true,
                Text = UiKit.L("说明：自动喝药将优先使用快捷腰带(1-6)中的恢复药水，随后自动查找随身包裹内最佳红/蓝药水；技能连击顺序可在「角色 -> 武学技能 -> 连击配置」中定制。", "Auto-Potion uses belt (1-6) potions first then searches inventory. Configure skill combos in Character -> Skills -> Combo."),
            };

            // === TAB 3: Keybinds ===
            var p3 = _tabPages[3];
            _ = new MirSectionHeader { Parent = p3, Location = new Point(4, 0), Size = new Size(c.Width - 8, 22), Text = UiKit.L("自定义快捷键与按键方案", "Custom Keybinds & Controls") };
            var keyBox = new MirInsetBox { Parent = p3, Location = new Point(4, 26), Size = new Size(c.Width - 8, 346), NotControl = true };
            _ = new MirLabel
            {
                Parent = keyBox, AutoSize = false, Location = new Point(16, 18), Size = new Size(keyBox.Size.Width - 32, 60),
                DrawFormat = TextFormatFlags.WordBreak, Font = new Font(Settings.FontName, 8.5F), ForeColour = UiKit.WarmBodyColour, OutLine = true, NotControl = true,
                Text = UiKit.L("点击下方按钮可打开完整快捷键配置面板，自由修改背包、技能栏、大地图、拾取与战斗模式等所有按键绑定。", "Open the full Keybinds dialog below to customize every gameplay, skill bar, map, and UI shortcut."),
            };
            var openKeysBtn = new MirSkinButton { Parent = keyBox, Variant = MirButtonVariant.Hero, Location = new Point(16, 92), Size = new Size(210, 33), Text = UiKit.L("打开完整快捷键面板", "Open Keybind Editor") };
            openKeysBtn.Click += (o, e) =>
            {
                if (GameScene.Scene?.KeyboardLayoutDialog != null)
                    GameScene.Scene.KeyboardLayoutDialog.Show();
            };

            SwitchTab(0);

            // Footer buttons (exact BuildOptionDialogBlueprint coordinates)
            var defBtn = new MirSkinButton { Parent = this, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(92, 22), Text = UiKit.L("恢复默认", "Defaults") };
            defBtn.Click += (o, e) =>
            {
                Settings.Effect = true;
                Settings.DropView = true;
                Settings.NameView = true;
                Settings.HPView = true;
                Settings.SkillBar = false;
                Settings.UiScale = Settings.DefaultUiScale;
                Settings.AutoPotEnabled = false;
                Settings.AutoPotHpPercent = 55;
                Settings.AutoPotMpPercent = 35;
                Settings.AutoCastEnabled = false;
                Settings.AutoLoot = false;
                Settings.ComboEnabled = false;
                Settings.Save();
                GameScene.Scene?.ApplyUiScaleLayout();
            };

            var logoutBtn = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 102, f.Y + 1), Size = new Size(92, 22), Text = UiKit.L("切换角色", "Log Out") };
            logoutBtn.Click += (o, e) => GameScene.Scene?.LogOut();

            var saveBtn = new MirSkinButton { Parent = this, Location = new Point(f.Right - 178, f.Y + 1), Size = new Size(88, 22), Text = UiKit.L("保存设置", "Save") };
            saveBtn.Click += (o, e) =>
            {
                Settings.Save();
                GameScene.Scene?.ChatDialog?.ReceiveChat(UiKit.L("系统设置已保存。", "Settings saved."), ChatType.Hint);
            };

            var closeBtn = new MirSkinButton { Parent = this, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = UiKit.L("关 闭", "Close") };
            closeBtn.Click += (o, e) => Hide();
        }

        private static string ResolveKeybindLabel(KeybindOptions? option, string fallback)
        {
            if (option.HasValue && CMain.InputKeys != null)
            {
                string key = CMain.InputKeys.GetKey(option.Value);
                if (!string.IsNullOrWhiteSpace(key))
                    return key;
            }
            return fallback;
        }

        public override void Show()
        {
            _previewMode = false;
            base.Show();
        }

        private void SwitchTab(int idx)
        {
            _activeTab = Math.Clamp(idx, 0, _tabPages.Length - 1);
            if (_tabBar != null && _tabBar.SelectedIndex != _activeTab)
                _tabBar.SelectedIndex = _activeTab;
            for (int i = 0; i < _tabPages.Length; i++)
                _tabPages[i].Visible = i == _activeTab;
        }

        private void ApplyUiScalePreset(float preset)
        {
            if (_previewMode)
            {
                for (int i = 0; i < _uiScaleButtons.Length; i++)
                    if (_uiScaleButtons[i] != null)
                        _uiScaleButtons[i].Selected = MathF.Abs(UiScalePresets[i] - preset) < 0.03f;
                return;
            }
            Settings.UiScale = preset;
            Settings.Save();
            GameScene.Scene?.ApplyUiScaleLayout();
            for (int i = 0; i < _uiScaleButtons.Length; i++)
                if (_uiScaleButtons[i] != null)
                    _uiScaleButtons[i].Selected = MathF.Abs(UiScalePresets[i] - Settings.UiScale) < 0.03f;
        }

        private void SwitchLanguage(string lang)
        {
            if (_previewMode)
            {
                LangZhButton.Selected = string.Equals(lang, "Chinese", StringComparison.OrdinalIgnoreCase);
                LangEnButton.Selected = !LangZhButton.Selected;
                return;
            }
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
            byte vol = (byte)Math.Clamp((int)(p.X / (double)Math.Max(1, SoundBar.Size.Width) * 100), 0, 100);
            if (_previewMode)
            {
                _sfxBar.Ratio = vol / 100f;
                _sfxBar.LabelText = $"{vol}%";
                return;
            }
            Settings.Volume = vol;
            if (vol > 0) _lastNonZeroSfx = vol;
        }

        private void MusicSoundBar_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || MusicSoundBar != ActiveControl) return;
            Point p = e.Location.Subtract(MusicSoundBar.DisplayLocation);
            byte vol = (byte)Math.Clamp((int)(p.X / (double)Math.Max(1, MusicSoundBar.Size.Width) * 100), 0, 100);
            if (_previewMode)
            {
                _bgmBar.Ratio = vol / 100f;
                _bgmBar.LabelText = $"{vol}%";
                return;
            }
            Settings.MusicVolume = vol;
            if (vol > 0) _lastNonZeroBgm = vol;
        }

        private void OptionPanel_BeforeDraw(object sender, EventArgs e)
        {
            if (_previewMode) return;

            SkillModeOn.Selected = !Settings.SkillMode;
            SkillModeOff.Selected = Settings.SkillMode;
            SkillBarOn.Selected = Settings.SkillBar;
            SkillBarOff.Selected = !Settings.SkillBar;
            EffectOn.Selected = Settings.Effect;
            EffectOff.Selected = !Settings.Effect;
            DropViewOn.Selected = Settings.DropView;
            DropViewOff.Selected = !Settings.DropView;
            NameViewOn.Selected = Settings.NameView;
            NameViewOff.Selected = !Settings.NameView;
            HPViewOn.Selected = Settings.HPView;
            HPViewOff.Selected = !Settings.HPView;
            NewMoveOn.Selected = Settings.NewMove;
            NewMoveOff.Selected = !Settings.NewMove;
            ObserveOn.Selected = GameScene.AllowObserve;
            ObserveOff.Selected = !GameScene.AllowObserve;

            _nameViewCheck.Checked = Settings.NameView;
            _dropViewCheck.Checked = Settings.DropView;
            _effectCheck.Checked = Settings.Effect;

            _sfxBar.Ratio = Settings.Volume / 100f;
            _sfxBar.LabelText = $"{Settings.Volume}%";
            SoundBar.Hint = $"{Settings.Volume}%";
            _sfxMuteCheck.Checked = Settings.Volume == 0;

            _bgmBar.Ratio = Settings.MusicVolume / 100f;
            _bgmBar.LabelText = $"{Settings.MusicVolume}%";
            MusicSoundBar.Hint = $"{Settings.MusicVolume}%";
            _bgmMuteCheck.Checked = Settings.MusicVolume == 0;

            bool zh = UiKit.IsChinese();
            LangZhButton.Selected = zh;
            LangEnButton.Selected = !zh;

            for (int i = 0; i < _uiScaleButtons.Length; i++)
                if (_uiScaleButtons[i] != null)
                    _uiScaleButtons[i].Selected = MathF.Abs(UiScalePresets[i] - Settings.UiScale) < 0.03f;

            for (int i = 0; i < QuickBinds.Length && i < _shortcutButtons.Length; i++)
                _shortcutButtons[i].Text = ResolveKeybindLabel(QuickBinds[i].Option, QuickBinds[i].FallbackKey);

            AutoPotCheckBox.Checked = Settings.AutoPotEnabled;
            AutoLootCheckBox.Checked = Settings.AutoLoot;
            AutoCastCheckBox.Checked = Settings.AutoCastEnabled;
            ComboCheckBox.Checked = Settings.ComboEnabled;
            _hpPctLabel.Text = $"{Settings.AutoPotHpPercent}%";
            _mpPctLabel.Text = $"{Settings.AutoPotMpPercent}%";
        }

        /// <summary>Populates this live OptionDialog with blueprint preview state for /ui/components.</summary>
        public void ApplyPreviewData()
        {
            _previewMode = true;
            Movable = false;
            Visible = true;
            Title = "系统设置 · 画面 / 音效 / 快捷键";
            SwitchTab(0);
            LangZhButton.Selected = true;
            LangEnButton.Selected = false;
            for (int i = 0; i < _uiScaleButtons.Length; i++)
                if (_uiScaleButtons[i] != null)
                    _uiScaleButtons[i].Selected = MathF.Abs(UiScalePresets[i] - Settings.DefaultUiScale) < 0.03f;
            _retinaCheck.Checked = true;
            _nameViewCheck.Checked = true;
            _dropViewCheck.Checked = true;
            _effectCheck.Checked = true;
            _bgmBar.Ratio = 0.65f;
            _bgmBar.LabelText = "65%";
            _bgmMuteCheck.Checked = false;
            _sfxBar.Ratio = 0.85f;
            _sfxBar.LabelText = "85%";
            _sfxMuteCheck.Checked = false;
            string[] previewKeys = { "F9", "F10", "F11", "J", "B", "M", "Tab", "Space" };
            for (int i = 0; i < previewKeys.Length && i < _shortcutButtons.Length; i++)
                _shortcutButtons[i].Text = previewKeys[i];
        }
    }

    public sealed class MenuDialog : MirWindowFrame
    {
        public MirSkinButton ExitButton,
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
            FooterStyle = WindowFooterStyle.Slim;
            ShowHeader = true;
            ShowWatermark = false;
            ShowCloseButton = true;
            Sort = true;
            Visible = false;
            Movable = true;
            Title = UiKit.L("系统菜单", "Menu");
            Size = new Size(w, h);
            Location = new Point(Settings.ScreenWidth - w - 8, GameScene.Scene.MainDialog.Location.Y - h + 14);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;

            int y = c.Y + 4;
            int bw = c.Width - 12;
            const int bh = 22;
            const int step = 24;

            MirSkinButton AddItem(string text, string hint, Action onClick, MirButtonVariant variant = MirButtonVariant.Slim)
            {
                var btn = new MirSkinButton { Parent = this, Variant = variant, Location = new Point(c.X + 6, y), Size = new Size(bw, bh), Text = text, Hint = hint };
                btn.Click += (o, e) => onClick();
                y += step;
                return btn;
            }

            GuildButton = AddItem(UiKit.L("行会管理", "Guild"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildKey, CMain.InputKeys.GetKey(KeybindOptions.Guilds)),
                () => { if (GameScene.Scene.GuildDialog.Visible) GameScene.Scene.GuildDialog.Hide(); else GameScene.Scene.GuildDialog.Show(); });
            GroupButton = AddItem(UiKit.L("队伍成员", "Group"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupsKey, CMain.InputKeys.GetKey(KeybindOptions.Group)),
                () => { if (GameScene.Scene.GroupDialog.Visible) GameScene.Scene.GroupDialog.Hide(); else GameScene.Scene.GroupDialog.Show(); });
            FriendButton = AddItem(UiKit.L("好友名单", "Friends"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendsKey, CMain.InputKeys.GetKey(KeybindOptions.Friends)),
                () => { if (GameScene.Scene.FriendDialog.Visible) GameScene.Scene.FriendDialog.Hide(); else GameScene.Scene.FriendDialog.Show(); });
            RelationshipButton = AddItem(UiKit.L("婚姻伴侣", "Relationship"), string.Format(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RelationshipKey), CMain.InputKeys.GetKey(KeybindOptions.Relationship)),
                () => { if (GameScene.Scene.RelationshipDialog.Visible) GameScene.Scene.RelationshipDialog.Hide(); else GameScene.Scene.RelationshipDialog.Show(); });
            MentorButton = AddItem(UiKit.L("师徒关系", "Mentor"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MentorKey, CMain.InputKeys.GetKey(KeybindOptions.Mentor)),
                () => { if (GameScene.Scene.MentorDialog.Visible) GameScene.Scene.MentorDialog.Hide(); else GameScene.Scene.MentorDialog.Show(); });
            RankingButton = AddItem(UiKit.L("全服排行", "Rankings"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RankingKey, CMain.InputKeys.GetKey(KeybindOptions.Ranking)),
                () => { if (GameScene.Scene.RankingDialog.Visible) GameScene.Scene.RankingDialog.Hide(); else GameScene.Scene.RankingDialog.Show(); });
            RideButton = AddItem(UiKit.L("坐骑骑术", "Mount"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MountKey, CMain.InputKeys.GetKey(KeybindOptions.MountWindow)),
                () => { if (GameScene.Scene.MountDialog.Visible) GameScene.Scene.MountDialog.Hide(); else GameScene.Scene.MountDialog.Show(); });
            FishingButton = AddItem(UiKit.L("垂钓休闲", "Fishing"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FishingKey, CMain.InputKeys.GetKey(KeybindOptions.Fishing)),
                () => { if (GameScene.Scene.FishingDialog.Visible) GameScene.Scene.FishingDialog.Hide(); else GameScene.Scene.FishingDialog.Show(); });
            IntelligentCreatureButton = AddItem(UiKit.L("随身灵宠", "Pet"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CreaturesKey, CMain.InputKeys.GetKey(KeybindOptions.Creature)),
                () => { if (GameScene.Scene.IntelligentCreatureDialog.Visible) GameScene.Scene.IntelligentCreatureDialog.Hide(); else GameScene.Scene.IntelligentCreatureDialog.Show(); });
            KeyboardLayoutButton = AddItem(UiKit.L("快捷键配置", "Keybinds"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.KeyboardKeybind, CMain.InputKeys.GetKey(KeybindOptions.Keybind)),
                () => { if (GameScene.Scene.KeyboardLayoutDialog.Visible) GameScene.Scene.KeyboardLayoutDialog.Hide(); else GameScene.Scene.KeyboardLayoutDialog.Show(); });
            HelpButton = AddItem(UiKit.L("游戏帮助", "Help"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.HelpKey, CMain.InputKeys.GetKey(KeybindOptions.Help)),
                () => { if (GameScene.Scene.HelpDialog.Visible) GameScene.Scene.HelpDialog.Hide(); else GameScene.Scene.HelpDialog.Show(); });
            LogOutButton = AddItem(UiKit.L("返回选角", "Log Out"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LogOutKey, CMain.InputKeys.GetKey(KeybindOptions.Logout)),
                () => GameScene.Scene.LogOut());
            ExitButton = AddItem(UiKit.L("退出游戏", "Exit Game"), GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ExitKey, CMain.InputKeys.GetKey(KeybindOptions.Exit)),
                () => GameScene.Scene.QuitGame(), MirButtonVariant.Accent);

            CraftingButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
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
        private MirSkinButton _keyCapButton;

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
                ForeColour = UiKit.WarmBodyColour,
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
                ForeColour = UiKit.PositiveColour,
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
                ForeColour = UiKit.MutedLabelColour,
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

            _keyCapButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(Size.Width - 54, 12),
                Size = new Size(46, 19),
                Text = "--",
                Variant = MirButtonVariant.Slim,
            };
            _keyCapButton.Click += (o, e) => OpenAssignKey();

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
                    ExpLabel.Text = UiKit.L($"熟练度 {Magic.Experience} / {Magic.Need1}", $"{Magic.Experience} / {Magic.Need1}");
                    ratio = Magic.Need1 > 0 ? Math.Clamp(Magic.Experience / (float)Magic.Need1, 0f, 1f) : 0f;
                    break;
                case 1:
                    ExpLabel.Text = UiKit.L($"熟练度 {Magic.Experience} / {Magic.Need2}", $"{Magic.Experience} / {Magic.Need2}");
                    ratio = Magic.Need2 > 0 ? Math.Clamp(Magic.Experience / (float)Magic.Need2, 0f, 1f) : 0f;
                    break;
                case 2:
                    ExpLabel.Text = UiKit.L($"熟练度 {Magic.Experience} / {Magic.Need3}", $"{Magic.Experience} / {Magic.Need3}");
                    ratio = Magic.Need3 > 0 ? Math.Clamp(Magic.Experience / (float)Magic.Need3, 0f, 1f) : 0f;
                    break;
                case 3:
                    ExpLabel.Text = UiKit.L("熟练度 圆满", "Mastery Max");
                    ratio = 1f;
                    break;
            }

            if (_masteryBar != null)
            {
                _masteryBar.Ratio = ratio;
                _masteryBar.Tone = ratio >= 1f ? MirProgressTone.Gold : MirProgressTone.Xp;
            }

            string keyTxt = Magic.Key == 0 ? UiKit.L("未绑", "--") : string.Format("{0}{1}F{2}",
                Prefixes[(Magic.Key - 1) / 8],
                Magic.Key > 8 ? " " : string.Empty,
                (Magic.Key - 1) % 8 + 1);
            KeyLabel.Text = keyTxt;
            if (_keyCapButton != null)
            {
                _keyCapButton.Text = keyTxt;
                _keyCapButton.Selected = Selected;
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
    public sealed class AssignKeyPanel : MirWindowFrame
    {
        public MirSkinButton SaveButton, NoneButton;
        public UserObject Actor;
        public MirLabel TitleLabel;
        public MirImageControl MagicImage;
        public MirSkinButton[] FKeys;

        public ClientMagic Magic;
        public byte Key;
        public byte KeyOffset;

        public AssignKeyPanel(ClientMagic magic, byte keyOffset, string[] keyStrings)
        {
            Magic = magic;
            Key = magic.Key;
            KeyOffset = keyOffset;

            const int w = 432, h = 208;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = false;
            ShowCloseButton = true;
            Modal = true;
            Parent = GameScene.Scene;
            Visible = true;
            Title = UiKit.L("设置技能快捷键", "Assign Skill Hotkey");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Dispose();

            var c = ContentBounds;
            var f = FooterBounds;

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
                ForeColour = UiKit.WarmBodyColour,
                OutLine = true,
                NotControl = true,
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SelectKey, magic.Name)
            };

            FKeys = new MirSkinButton[keyStrings.Length];
            int btnW = (c.Width - 16 - 7 * 4) / 8;
            for (byte i = 0; i < FKeys.Length; i++)
            {
                int col = i % 8;
                int row = i / 8;
                int num = i + keyOffset;
                FKeys[i] = new MirSkinButton
                {
                    Parent = this,
                    Variant = MirButtonVariant.Slim,
                    Location = new Point(c.X + 8 + col * (btnW + 4), c.Y + 46 + row * 34),
                    Size = new Size(btnW, 28),
                    Text = keyStrings[i].Replace(Environment.NewLine, " "),
                };
                FKeys[i].Click += (o, e) => Key = (byte)num;
            }

            NoneButton = new MirSkinButton { Parent = this, Location = new Point(f.X + 8, f.Y + 1), Size = new Size(100, 22), Text = UiKit.L("清除绑定", "Unbind") };
            NoneButton.Click += (o, e) => Key = 0;

            SaveButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.Right - 108, f.Y + 1), Size = new Size(100, 22), Text = UiKit.L("保存快捷键", "Save") };
            SaveButton.Click += (o, e) =>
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
            };

            BeforeDraw += AssignKeyPanel_BeforeDraw;
        }

        private void AssignKeyPanel_BeforeDraw(object sender, EventArgs e)
        {
            for (int i = 0; i < FKeys.Length; i++)
            {
                FKeys[i].Selected = false;
                FKeys[i].Active = false;
                FKeys[i].Visible = true;
            }

            int key = Key - KeyOffset;
            if (key < 0 || key >= FKeys.Length) return;

            FKeys[key].Selected = true;
            FKeys[key].Active = true;
        }
    }
    public sealed class DuraStatusDialog : MirImageControl
    {
        public MirSkinButton Character;

        public DuraStatusDialog()
        {
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Size = new Size(44, 20);
            int miniX = GameScene.Scene?.MiniMapDialog?.Location.X ?? (Settings.ScreenWidth - 232);
            Location = new Point(Math.Max(4, miniX - 48), 52);

            Character = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(0, 0),
                Size = new Size(44, 19),
                Text = UiKit.L("耐久", "Dura"),
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.DuraPanel),
            };
            Character.Click += (o, e) =>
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
            };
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
            int miniX = GameScene.Scene?.MiniMapDialog?.Location.X ?? (Settings.ScreenWidth - 232);
            Location = new Point(Math.Max(4, miniX - 68), 76);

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
            GameScene.Scene.DuraStatusPanel.Character.Selected = false;
        }
        public override void Show()
        {
            if (Visible) return;
            Visible = true;
            GameScene.Scene.DuraStatusPanel.Character.Selected = true;

            GetCharacterDura();
        }
    }
}
