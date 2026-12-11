using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using Client.MirUi;
using Shared.Data;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class CharacterDialog : MirWindowFrame
    {
        public MirButton CharacterButton, StatusButton, StateButton, SkillButton, TitleButton;
        public MirImageControl CharacterPage, StatusPage, StatePage, SkillPage, TitlePage, ClassImage;

        public MirLabel NameLabel, GuildLabel, LoverLabel;
        public MirLabel ACLabel, MACLabel, DCLabel, MCLabel, SCLabel, HealthLabel, ManaLabel;
        public MirLabel CritRLabel, CritDLabel, LuckLabel, AttkSpdLabel, AccLabel, AgilLabel;
        public MirLabel ExpPLabel, BagWLabel, WearWLabel, HandWLabel, MagicRLabel, PoisonRecLabel, HealthRLabel, ManaRLabel, PoisonResLabel, HolyTLabel, FreezeLabel, PoisonAtkLabel;
        public MirLabel HeadingLabel, StatLabel;
        public MirButton NextButton, BackButton;

        public MirSkinCheckBox HideHelmetCheckBox, AutoCastCheckBox, ComboEnabledCheckBox;
        public MirSkinButton HeroInfoButton, ResetKeysButton;

        public MirItemCell[] Grid;
        private MirGridType GridType;
        public MagicButton[] Magics;

        public int StartIndex;
        private UserObject Actor;
        private bool _refreshing;

        // UI summary widgets on CharacterPage
        private MirSkinTabBar _mainTabBar;
        private bool _suppressMainTab;
        private MirPaperdollStage _paperdollStage;
        private MirLabel _paperdollSubtitle;
        private MirLabel _quickHpLabel, _quickMpLabel;
        private MirSkinProgressBar _quickHpBar, _quickMpBar, _expBar;
        private MirLabel[] _quickStatValues;
        private MirLabel _bottomMetaLabel;

        // Skill page sub-tabs, detail card & combo configuration
        private int _skillFilterTab; // 0=All, 1=Active, 2=Passive, 3=Combo
        private MirSkinTabBar _skillTabBar;
        private MirSkinScrollBar _skillScrollBar;
        private MirSectionHeader _skillDetailHeader;
        private MirLabel _skillDetailLabel;
        private ClientMagic _selectedMagic;
        private MirControl _comboPanel;
        private MirSkinButton[] _comboSlotButtons = new MirSkinButton[4];

        // Title & Reputation page widgets
        private MirLabel _repScoreLabel, _activeTitleLabel;
        private MirSkinProgressBar _repProgressBar;
        private MirSkinButton[] _titleRowButtons;

        private bool IsHero => GridType == MirGridType.HeroEquipment;

        public CharacterDialog(MirGridType gridType, UserObject actor)
        {
            Actor = actor;
            GridType = gridType;

            const int w = 486, h = 516;
            Movable = true;
            Sort = true;
            Visible = false;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowWatermark = true;
            ShowHeader = true;
            ShowCloseButton = true;
            Title = IsHero ? UiKit.L("英雄信息", "Hero Info") : UiKit.L("角色信息", "Character");
            Size = new Size(w, h);
            Location = new Point(Settings.UiScreenWidth - w - 16, 24);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            BeforeDraw += (o, e) => RefreshInterface();

            // Top tab strip via shared MirSkinTabBar (exact blueprint parity)
            _mainTabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            if (IsHero)
            {
                _mainTabBar.SetTabs(
                    UiKit.L("装备外观", "Equipment"),
                    UiKit.L("战斗属性", "Combat"),
                    UiKit.L("角色状态", "Status"),
                    UiKit.L("武学技能", "Skills"));
            }
            else
            {
                _mainTabBar.SetTabs(
                    UiKit.L("装备外观", "Equipment"),
                    UiKit.L("战斗属性", "Combat"),
                    UiKit.L("角色状态", "Status"),
                    UiKit.L("武学技能", "Skills"),
                    UiKit.L("称号声望", "Titles"));
            }
            _mainTabBar.SelectedChanged += (o, idx) =>
            {
                if (_suppressMainTab) return;
                switch (idx)
                {
                    case 0: ShowCharacterPage(); break;
                    case 1: ShowStatusPage(); break;
                    case 2: ShowStatePage(); break;
                    case 3: ShowSkillPage(); break;
                    case 4: ShowTitlePage(); break;
                }
            };

            // Hidden proxy MirButtons so public fields stay non-null & callable
            CharacterButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            CharacterButton.Click += (o, e) => ShowCharacterPage();
            StatusButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            StatusButton.Click += (o, e) => ShowStatusPage();
            StateButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            StateButton.Click += (o, e) => ShowStatePage();
            SkillButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            SkillButton.Click += (o, e) => ShowSkillPage();
            if (!IsHero)
            {
                TitleButton = new MirButton { Parent = this, Visible = false, NotControl = true };
                TitleButton.Click += (o, e) => ShowTitlePage();
            }

            // Preserve NameLabel/GuildLabel/LoverLabel/ClassImage public fields
            NameLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            GuildLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            LoverLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            ClassImage = new MirImageControl { Index = 100, Library = Libraries.Prguse, Parent = this, Visible = false, NotControl = true };

            int pageY = c.Y + 33;
            int pageH = c.Height - 37;

            // ================================================================
            // PAGE 1: CharacterPage (Paperdoll + 14 Equip Slots + Quick Stats)
            // ================================================================
            CharacterPage = new MirImageControl
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Location = new Point(c.X + 4, pageY),
                Size = new Size(c.Width - 8, pageH),
                Visible = true,
            };

            const int leftW = 248, paperH = 338;
            _paperdollStage = new MirPaperdollStage
            {
                Parent = CharacterPage,
                Location = new Point(0, 0),
                Size = new Size(leftW, paperH),
                NotControl = true,
            };

            _paperdollSubtitle = new MirLabel
            {
                Parent = CharacterPage,
                AutoSize = false,
                Location = new Point(8, 5),
                Size = new Size(leftW - 16, 16),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKit.GoldTitleColour,
                OutLine = true,
                NotControl = true,
            };

            // All 14 equipment slots neatly surrounding the paperdoll (5 left, 5 right, 4 bottom)
            Grid = new MirItemCell[Enum.GetNames(typeof(EquipmentSlot)).Length];

            void PlaceEquipSlot(EquipmentSlot slot, int x, int y, string zhHint, string enHint)
            {
                Grid[(int)slot] = new MirItemCell
                {
                    ItemSlot = (int)slot,
                    GridType = gridType,
                    Parent = CharacterPage,
                    Size = new Size(38, 34),
                    Location = new Point(x, y),
                };
                _ = new MirLabel
                {
                    Parent = CharacterPage,
                    AutoSize = false,
                    Location = new Point(x - 2, y + 34),
                    Size = new Size(42, 13),
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 6.8F),
                    ForeColour = UiKit.MutedLabelColour,
                    OutLine = true,
                    NotControl = true,
                    Text = UiKit.L(zhHint, enHint),
                };
            }

            // Left column (5 slots)
            PlaceEquipSlot(EquipmentSlot.Weapon, 8, 24, "武器", "Wpn");
            PlaceEquipSlot(EquipmentSlot.Helmet, 8, 76, "头盔", "Helm");
            PlaceEquipSlot(EquipmentSlot.Necklace, 8, 128, "项链", "Neck");
            PlaceEquipSlot(EquipmentSlot.BraceletL, 8, 180, "左手镯", "BrL");
            PlaceEquipSlot(EquipmentSlot.RingL, 8, 232, "左戒指", "RgL");

            // Right column (5 slots)
            PlaceEquipSlot(EquipmentSlot.Armour, leftW - 46, 24, "战甲", "Arm");
            PlaceEquipSlot(EquipmentSlot.Mount, leftW - 46, 76, "坐骑", "Mnt");
            PlaceEquipSlot(EquipmentSlot.Amulet, leftW - 46, 128, "勋章", "Amu");
            PlaceEquipSlot(EquipmentSlot.BraceletR, leftW - 46, 180, "右手镯", "BrR");
            PlaceEquipSlot(EquipmentSlot.RingR, leftW - 46, 232, "右戒指", "RgR");

            // Bottom row (4 slots)
            int botY = paperH - 50;
            PlaceEquipSlot(EquipmentSlot.Belt, 24, botY, "腰带", "Belt");
            PlaceEquipSlot(EquipmentSlot.Boots, 76, botY, "战靴", "Boot");
            PlaceEquipSlot(EquipmentSlot.Stone, 128, botY, "宝石", "Gem");
            PlaceEquipSlot(EquipmentSlot.Torch, 180, botY, "火把", "Trch");

            // Right-side Quick Combat Stats card
            int rx = leftW + 6;
            int rw = CharacterPage.Size.Width - rx;
            _ = new MirSectionHeader
            {
                Parent = CharacterPage,
                Location = new Point(rx, 0),
                Size = new Size(rw, 22),
                Text = UiKit.L("核心战斗属性", "Core Combat Stats"),
            };

            var quickStatBox = new MirInsetBox
            {
                Parent = CharacterPage,
                Location = new Point(rx, 26),
                Size = new Size(rw, paperH - 26),
                NotControl = true,
            };

            int qy = 8;
            _quickHpLabel = CreateCardLabel(quickStatBox, 10, qy, rw - 20, Color.FromArgb(255, 196, 186));
            _quickHpBar = new MirSkinProgressBar
            {
                Parent = quickStatBox,
                Style = MirProgressStyle.Slim,
                Tone = MirProgressTone.Hp,
                Location = new Point(10, qy + 16),
                Size = new Size(rw - 20, 9),
            };
            qy += 30;

            _quickMpLabel = CreateCardLabel(quickStatBox, 10, qy, rw - 20, Color.FromArgb(176, 214, 255));
            _quickMpBar = new MirSkinProgressBar
            {
                Parent = quickStatBox,
                Style = MirProgressStyle.Slim,
                Tone = MirProgressTone.Mp,
                Location = new Point(10, qy + 16),
                Size = new Size(rw - 20, 9),
            };
            qy += 32;

            (string Zh, string En, Color Col)[] quickRows =
            {
                ("攻击力", "DC", UiKit.GoldValueColour),
                ("物理防御", "AC", UiKit.WarmBodyColour),
                ("魔法防御", "MAC", UiKit.WarmBodyColour),
                ("魔法力", "MC", Color.FromArgb(178, 196, 224)),
                ("道术力", "SC", Color.FromArgb(178, 220, 196)),
                ("准  确", "Accuracy", UiKit.PositiveColour),
                ("敏  捷", "Agility", UiKit.PositiveColour),
                ("幸  运", "Luck", UiKit.GoldValueColour),
                ("攻  速", "Atk Spd", UiKit.GoldValueColour),
                ("暴击率", "Crit", Color.FromArgb(255, 152, 118)),
                ("腕力/穿戴", "Hand/Wear", Color.FromArgb(196, 198, 206)),
            };
            _quickStatValues = new MirLabel[quickRows.Length];
            for (int i = 0; i < quickRows.Length; i++)
            {
                CreateCardLabel(quickStatBox, 10, qy, 74, UiKit.MutedLabelColour, UiKit.L(quickRows[i].Zh, quickRows[i].En));
                _quickStatValues[i] = CreateCardLabel(quickStatBox, 76, qy, rw - 86, quickRows[i].Col, right: true);
                qy += 21;
            }

            // Bottom summary & Experience bar
            int expY = paperH + 8;
            _ = new MirDivider { Parent = CharacterPage, Location = new Point(0, expY), Size = new Size(CharacterPage.Size.Width, 6) };
            _bottomMetaLabel = CreateCardLabel(CharacterPage, 6, expY + 10, CharacterPage.Size.Width - 12, Color.FromArgb(226, 214, 184));
            _expBar = new MirSkinProgressBar
            {
                Parent = CharacterPage,
                Style = MirProgressStyle.Standard,
                Tone = MirProgressTone.Xp,
                Location = new Point(0, expY + 32),
                Size = new Size(CharacterPage.Size.Width, 20),
            };

            // ================================================================
            // PAGE 2: StatusPage (Detailed Combat Stats)
            // ================================================================
            StatusPage = new MirImageControl
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Location = new Point(c.X + 4, pageY),
                Size = new Size(c.Width - 8, pageH),
                Visible = false,
            };

            _ = new MirSectionHeader { Parent = StatusPage, Location = new Point(0, 0), Size = new Size(StatusPage.Size.Width, 22), Text = UiKit.L("详细战斗属性", "Detailed Combat Attributes") };
            var statusBox = new MirInsetBox { Parent = StatusPage, Location = new Point(0, 26), Size = new Size(StatusPage.Size.Width, pageH - 30), NotControl = true };

            HealthLabel = AddStatRow(statusBox, 0, UiKit.L("生命值 (HP)", "Health (HP)"), Color.FromArgb(255, 176, 166));
            ManaLabel = AddStatRow(statusBox, 1, UiKit.L("魔法值 (MP)", "Mana (MP)"), Color.FromArgb(156, 204, 255));
            ACLabel = AddStatRow(statusBox, 2, UiKit.L("物理防御 (AC)", "Physical Defense (AC)"), UiKit.WarmBodyColour);
            MACLabel = AddStatRow(statusBox, 3, UiKit.L("魔法防御 (MAC)", "Magic Defense (MAC)"), UiKit.WarmBodyColour);
            DCLabel = AddStatRow(statusBox, 4, UiKit.L("破坏/物理攻击 (DC)", "Destruction (DC)"), UiKit.GoldValueColour);
            MCLabel = AddStatRow(statusBox, 5, UiKit.L("自然/魔法攻击 (MC)", "Magic Attack (MC)"), Color.FromArgb(166, 214, 255));
            SCLabel = AddStatRow(statusBox, 6, UiKit.L("灵魂/道术攻击 (SC)", "Spirit Attack (SC)"), UiKit.PositiveColour);
            CritRLabel = AddStatRow(statusBox, 7, UiKit.L("暴击几率", "Critical Rate"), Color.FromArgb(255, 162, 118));
            CritDLabel = AddStatRow(statusBox, 8, UiKit.L("暴击伤害", "Critical Damage"), Color.FromArgb(255, 162, 118));
            AttkSpdLabel = AddStatRow(statusBox, 9, UiKit.L("攻击速度", "Attack Speed"), UiKit.GoldValueColour);
            AccLabel = AddStatRow(statusBox, 10, UiKit.L("准  确", "Accuracy"), UiKit.PositiveColour);
            AgilLabel = AddStatRow(statusBox, 11, UiKit.L("敏  捷", "Agility"), UiKit.PositiveColour);
            LuckLabel = AddStatRow(statusBox, 12, UiKit.L("幸  运", "Luck"), UiKit.GoldValueColour);

            StatusPage.BeforeDraw += (o, e) =>
            {
                ACLabel.Text = $"{Actor.Stats[Stat.MinAC]} - {Actor.Stats[Stat.MaxAC]}";
                MACLabel.Text = $"{Actor.Stats[Stat.MinMAC]} - {Actor.Stats[Stat.MaxMAC]}";
                DCLabel.Text = $"{Actor.Stats[Stat.MinDC]} - {Actor.Stats[Stat.MaxDC]}";
                MCLabel.Text = $"{Actor.Stats[Stat.MinMC]} - {Actor.Stats[Stat.MaxMC]}";
                SCLabel.Text = $"{Actor.Stats[Stat.MinSC]} - {Actor.Stats[Stat.MaxSC]}";
                HealthLabel.Text = $"{Actor.HP} / {Actor.Stats[Stat.HP]}";
                ManaLabel.Text = $"{Actor.MP} / {Actor.Stats[Stat.MP]}";
                CritRLabel.Text = $"{Actor.Stats[Stat.CriticalRate]}%";
                CritDLabel.Text = $"{Actor.Stats[Stat.CriticalDamage]}";
                AttkSpdLabel.Text = $"{Actor.Stats[Stat.AttackSpeed]}";
                AccLabel.Text = $"+{Actor.Stats[Stat.Accuracy]}";
                AgilLabel.Text = $"+{Actor.Stats[Stat.Agility]}";
                LuckLabel.Text = $"{Actor.Stats[Stat.Luck]}";
            };

            // ================================================================
            // PAGE 3: StatePage (Resistances, Weights & Recovery)
            // ================================================================
            StatePage = new MirImageControl
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Location = new Point(c.X + 4, pageY),
                Size = new Size(c.Width - 8, pageH),
                Visible = false,
            };

            _ = new MirSectionHeader { Parent = StatePage, Location = new Point(0, 0), Size = new Size(StatePage.Size.Width, 22), Text = UiKit.L("抗性 · 负重 · 回复状态", "Resistances, Weights & Recovery") };
            var stateBox = new MirInsetBox { Parent = StatePage, Location = new Point(0, 26), Size = new Size(StatePage.Size.Width, pageH - 30), NotControl = true };

            ExpPLabel = AddStatRow(stateBox, 0, UiKit.L("当前经验进度", "Experience Progress"), UiKit.GoldValueColour);
            BagWLabel = AddStatRow(stateBox, 1, UiKit.L("背包负重", "Bag Weight"), UiKit.WarmBodyColour);
            WearWLabel = AddStatRow(stateBox, 2, UiKit.L("穿戴负重", "Wear Weight"), UiKit.WarmBodyColour);
            HandWLabel = AddStatRow(stateBox, 3, UiKit.L("腕力负重", "Hand Weight"), UiKit.WarmBodyColour);
            MagicRLabel = AddStatRow(stateBox, 4, UiKit.L("魔法躲避", "Magic Resist"), Color.FromArgb(166, 214, 255));
            PoisonResLabel = AddStatRow(stateBox, 5, UiKit.L("中毒躲避", "Poison Resist"), UiKit.PositiveColour);
            HealthRLabel = AddStatRow(stateBox, 6, UiKit.L("生命回复", "Health Recovery"), Color.FromArgb(255, 176, 166));
            ManaRLabel = AddStatRow(stateBox, 7, UiKit.L("魔法回复", "Spell Recovery"), Color.FromArgb(156, 204, 255));
            PoisonRecLabel = AddStatRow(stateBox, 8, UiKit.L("中毒恢复", "Poison Recovery"), UiKit.PositiveColour);
            HolyTLabel = AddStatRow(stateBox, 9, UiKit.L("神圣属性", "Holy"), UiKit.GoldValueColour);
            FreezeLabel = AddStatRow(stateBox, 10, UiKit.L("冰冻控制", "Freezing"), Color.FromArgb(148, 228, 255));
            PoisonAtkLabel = AddStatRow(stateBox, 11, UiKit.L("毒素强化", "Poison Attack"), Color.FromArgb(162, 232, 134));

            StatePage.BeforeDraw += (o, e) =>
            {
                double expPct = Actor.MaxExperience > 0 ? Actor.Experience / (double)Actor.MaxExperience : 0;
                ExpPLabel.Text = $"{expPct:0.##%}";
                BagWLabel.Text = $"{Actor.CurrentBagWeight} / {Actor.Stats[Stat.BagWeight]}";
                WearWLabel.Text = $"{Actor.CurrentWearWeight} / {Actor.Stats[Stat.WearWeight]}";
                HandWLabel.Text = $"{Actor.CurrentHandWeight} / {Actor.Stats[Stat.HandWeight]}";
                MagicRLabel.Text = $"+{Actor.Stats[Stat.MagicResist]}";
                PoisonResLabel.Text = $"+{Actor.Stats[Stat.PoisonResist]}";
                HealthRLabel.Text = $"+{Actor.Stats[Stat.HealthRecovery]}";
                ManaRLabel.Text = $"+{Actor.Stats[Stat.SpellRecovery]}";
                PoisonRecLabel.Text = $"+{Actor.Stats[Stat.PoisonRecovery]}";
                HolyTLabel.Text = $"+{Actor.Stats[Stat.Holy]}";
                FreezeLabel.Text = $"+{Actor.Stats[Stat.Freezing]}";
                PoisonAtkLabel.Text = $"+{Actor.Stats[Stat.PoisonAttack]}";
            };

            // ================================================================
            // PAGE 4: SkillPage (Skills list + Detail Card + Combo Config)
            // ================================================================
            SkillPage = new MirImageControl
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Location = new Point(c.X + 4, pageY),
                Size = new Size(c.Width - 8, pageH),
                Visible = false,
            };

            _skillTabBar = new MirSkinTabBar
            {
                Parent = SkillPage,
                Location = new Point(0, 0),
                Size = new Size(SkillPage.Size.Width, 23),
            };
            if (IsHero)
            {
                _skillTabBar.SetTabs(
                    UiKit.L("全部技能", "All Skills"),
                    UiKit.L("主动绝学", "Active"),
                    UiKit.L("被动心法", "Passive"));
            }
            else
            {
                _skillTabBar.SetTabs(
                    UiKit.L("全部技能", "All Skills"),
                    UiKit.L("主动绝学", "Active"),
                    UiKit.L("被动心法", "Passive"),
                    UiKit.L("连击配置", "Combo"));
            }
            _skillTabBar.SelectedChanged += (o, idx) =>
            {
                _skillFilterTab = idx;
                StartIndex = 0;
                if (_skillScrollBar != null) _skillScrollBar.Value = 0;
                RefreshSkillTabView();
            };

            int listY = 29;
            int listH = 264;
            int listW = SkillPage.Size.Width - 16;

            var skillListBox = new MirInsetBox
            {
                Parent = SkillPage,
                Location = new Point(0, listY),
                Size = new Size(listW, listH),
                NotControl = true,
            };

            _skillScrollBar = new MirSkinScrollBar
            {
                Parent = SkillPage,
                Location = new Point(listW + 4, listY),
                Size = new Size(12, listH),
                Maximum = 0,
                Value = 0,
            };
            _skillScrollBar.ValueChanged += (o, val) =>
            {
                StartIndex = val;
                RefreshInterface();
            };

            SkillPage.MouseWheel += (o, e) =>
            {
                if (_skillFilterTab == 3) return;
                int delta = e.Delta < 0 ? 1 : -1;
                _skillScrollBar.Value = Math.Clamp(_skillScrollBar.Value + delta, 0, _skillScrollBar.Maximum);
            };

            Magics = new MagicButton[6];
            for (int i = 0; i < Magics.Length; i++)
            {
                int rowIdx = i;
                Magics[i] = new MagicButton
                {
                    Parent = SkillPage,
                    Visible = false,
                    Location = new Point(6, listY + 6 + i * 42),
                    Size = new Size(listW - 12, 39),
                    HeroMagic = IsHero,
                };
                Magics[i].RowClicked += (o, e) =>
                {
                    if (Magics[rowIdx].Magic != null)
                    {
                        _selectedMagic = Magics[rowIdx].Magic;
                        RefreshInterface();
                    }
                };
            }

            // Hidden legacy pagination proxies so public fields stay valid
            BackButton = new MirButton { Parent = SkillPage, Visible = false, NotControl = true };
            BackButton.Click += (o, e) => { _skillScrollBar.Value = Math.Max(0, _skillScrollBar.Value - 1); };
            NextButton = new MirButton { Parent = SkillPage, Visible = false, NotControl = true };
            NextButton.Click += (o, e) => { _skillScrollBar.Value = Math.Min(_skillScrollBar.Maximum, _skillScrollBar.Value + 1); };

            // Bottom Selected Skill Detail Card (exact BuildSkillsDialog parity)
            int detY = listY + listH + 7;
            _skillDetailHeader = new MirSectionHeader
            {
                Parent = SkillPage,
                Location = new Point(0, detY),
                Size = new Size(SkillPage.Size.Width, 22),
                Text = UiKit.L("技能说明", "Skill Details"),
            };
            var skillDescBox = new MirInsetBox
            {
                Parent = SkillPage,
                Location = new Point(0, detY + 25),
                Size = new Size(SkillPage.Size.Width, Math.Max(52, pageH - detY - 29)),
                NotControl = true,
            };
            _skillDetailLabel = new MirLabel
            {
                Parent = skillDescBox,
                AutoSize = false,
                Location = new Point(10, 6),
                Size = new Size(skillDescBox.Size.Width - 20, skillDescBox.Size.Height - 12),
                DrawFormat = TextFormatFlags.WordBreak,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = UiKit.WarmBodyColour,
                OutLine = true,
                NotControl = true,
                Text = UiKit.L("点击上方任意技能查看详细说明，点击技能图标或右侧快捷键按钮可绑定热键。", "Click a skill row for details, or click its icon/keycap to assign a hotkey."),
            };

            if (!IsHero)
            {
                // Combo Configuration sub-panel (shown when _skillFilterTab == 3)
                _comboPanel = new MirControl
                {
                    Parent = SkillPage,
                    Location = new Point(8, listY + 6),
                    Size = new Size(listW - 16, listH - 12),
                    BackColour = Color.Transparent,
                    DrawControlTexture = false,
                    Visible = false,
                };

                CreateCardLabel(_comboPanel, 4, 4, _comboPanel.Size.Width - 8, UiKit.GoldTitleColour,
                    UiKit.L("自定义连击循环（按序自动释放已就绪技能）", "Skill Combo Sequence (cycles ready skills in order)"));

                ComboEnabledCheckBox = new MirSkinCheckBox
                {
                    Parent = _comboPanel,
                    Location = new Point(4, 28),
                    Size = new Size(220, 20),
                    Text = UiKit.L("启用自动连击辅助", "Enable Combo Assist"),
                    Checked = Settings.ComboEnabled,
                };
                ComboEnabledCheckBox.CheckedChanged += (o, e) =>
                {
                    if (_refreshing) return;
                    Settings.ComboEnabled = ComboEnabledCheckBox.Checked;
                    Settings.Save();
                };

                for (int s = 0; s < 4; s++)
                {
                    int slotIdx = s;
                    int sy = 56 + s * 44;
                    CreateCardLabel(_comboPanel, 8, sy + 7, 86, UiKit.WarmBodyColour,
                        UiKit.L($"连击槽位 #{s + 1}", $"Combo Slot #{s + 1}"));

                    var slotBtn = new MirSkinButton
                    {
                        Parent = _comboPanel,
                        Location = new Point(100, sy + 2),
                        Size = new Size(206, 26),
                        Text = UiKit.L("(未设置 — 点击循环选择)", "(Empty — Click to pick)"),
                        Variant = MirButtonVariant.Standard,
                    };
                    slotBtn.Click += (o, e) => CycleComboSlot(slotIdx);
                    _comboSlotButtons[s] = slotBtn;

                    var clearBtn = new MirSkinButton
                    {
                        Parent = _comboPanel,
                        Location = new Point(314, sy + 2),
                        Size = new Size(64, 26),
                        Text = UiKit.L("清空", "Clear"),
                        Variant = MirButtonVariant.Slim,
                    };
                    clearBtn.Click += (o, e) =>
                    {
                        Settings.ComboSpells[slotIdx] = Spell.None;
                        Settings.Save();
                        RefreshComboSlotLabels();
                    };
                }

                CreateCardLabel(_comboPanel, 8, 236, _comboPanel.Size.Width - 16, UiKit.MutedLabelColour,
                    UiKit.L("提示：配置好连击槽并勾选启用后，在战斗锁定目标时将自动按序释放。",
                        "Tip: Configure slots and enable Combo Assist to chain ready skills during combat."));
            }

            // ================================================================
            // PAGE 5: TitlePage (Titles & Reputation — Player only)
            // ================================================================
            if (!IsHero)
            {
                TitlePage = new MirImageControl
                {
                    Parent = this,
                    DrawImage = false,
                    DrawControlTexture = false,
                    BackColour = Color.Transparent,
                    Location = new Point(c.X + 4, pageY),
                    Size = new Size(c.Width - 8, pageH),
                    Visible = false,
                };

                _ = new MirSectionHeader { Parent = TitlePage, Location = new Point(0, 0), Size = new Size(TitlePage.Size.Width, 22), Text = UiKit.L("声望与江湖称号", "Reputation & Titles") };

                var repBox = new MirInsetBox { Parent = TitlePage, Location = new Point(0, 26), Size = new Size(TitlePage.Size.Width, 74), NotControl = true };
                _repScoreLabel = CreateCardLabel(repBox, 12, 6, 200, UiKit.GoldValueColour);
                _activeTitleLabel = CreateCardLabel(repBox, 210, 6, repBox.Size.Width - 222, UiKit.PositiveColour, right: true);
                _repProgressBar = new MirSkinProgressBar
                {
                    Parent = repBox,
                    Style = MirProgressStyle.Standard,
                    Tone = MirProgressTone.Gold,
                    Location = new Point(12, 27),
                    Size = new Size(repBox.Size.Width - 24, 18),
                };
                CreateCardLabel(repBox, 12, 50, repBox.Size.Width - 24, UiKit.MutedLabelColour,
                    UiKit.L("击败怪物（普通/非凡/稀有/精英/首领）与完成任务均可累积声望并解锁称号。",
                        "Defeat monsters and complete quests to earn Reputation and unlock milestone titles."));

                _ = new MirSectionHeader { Parent = TitlePage, Location = new Point(0, 106), Size = new Size(TitlePage.Size.Width, 22), Text = UiKit.L("可选称号列表（点击已解锁称号佩戴）", "Milestone Titles (click unlocked to equip)") };
                int listBoxY = 132;
                int listBoxH = pageH - listBoxY - 4;
                var listBox = new MirInsetBox { Parent = TitlePage, Location = new Point(0, listBoxY), Size = new Size(TitlePage.Size.Width, listBoxH), NotControl = true };

                _titleRowButtons = new MirSkinButton[TitleCatalog.All.Length];
                int rowPitch = Math.Max(26, (listBoxH - 12) / Math.Max(1, TitleCatalog.All.Length));
                int rowH = Math.Min(26, rowPitch - 4);
                for (int i = 0; i < TitleCatalog.All.Length; i++)
                {
                    var def = TitleCatalog.All[i];
                    int ry = listBoxY + 6 + i * rowPitch;
                    var btn = new MirSkinButton
                    {
                        Parent = TitlePage,
                        Location = new Point(8, ry),
                        Size = new Size(TitlePage.Size.Width - 16, rowH),
                        Text = string.Empty,
                        Variant = MirButtonVariant.Standard,
                    };
                    btn.Click += (o, e) =>
                    {
                        if (Actor == null || !TitleCatalog.IsUnlocked(def.Id, Actor.Reputation)) return;
                        Network.Enqueue(new C.SetActiveTitle { TitleId = def.Id });
                    };
                    _titleRowButtons[i] = btn;
                }
            }

            // ================================================================
            // FOOTER (Character: Hide Helmet + Hero Info; Skills: Auto-Buff + Reset Keys)
            // ================================================================
            if (!IsHero)
            {
                HideHelmetCheckBox = new MirSkinCheckBox
                {
                    Parent = this,
                    Location = new Point(f.X + 4, f.Y + 4),
                    Size = new Size(128, 18),
                    Text = UiKit.L("隐藏头盔外观", "Hide Helmet"),
                    Checked = Actor?.HideHelmet ?? false,
                };
                HideHelmetCheckBox.CheckedChanged += (o, e) =>
                {
                    if (_refreshing) return;
                    bool hide = HideHelmetCheckBox.Checked;
                    if (Actor != null) Actor.HideHelmet = hide;
                    Network.Enqueue(new C.ToggleHideHelmet { Hide = hide });
                };

                HeroInfoButton = new MirSkinButton
                {
                    Parent = this,
                    Location = new Point(f.Right - 184, f.Y + 1),
                    Size = new Size(92, 22),
                    Text = UiKit.L("英雄信息", "Hero"),
                    Variant = MirButtonVariant.Standard,
                };
                HeroInfoButton.Click += (o, e) =>
                {
                    if (GameScene.Scene?.HeroDialog != null)
                    {
                        if (GameScene.Scene.HeroDialog.Visible) GameScene.Scene.HeroDialog.Hide();
                        else GameScene.Scene.HeroDialog.Show();
                    }
                };

                AutoCastCheckBox = new MirSkinCheckBox
                {
                    Parent = this,
                    Location = new Point(f.X + 4, f.Y + 4),
                    Size = new Size(148, 18),
                    Text = UiKit.L("自动蓄力/护盾", "Auto-Buff / Charge"),
                    Checked = Settings.AutoCastEnabled,
                    Visible = false,
                };
                AutoCastCheckBox.CheckedChanged += (o, e) =>
                {
                    if (_refreshing) return;
                    Settings.AutoCastEnabled = AutoCastCheckBox.Checked;
                    Settings.Save();
                };

                ResetKeysButton = new MirSkinButton
                {
                    Parent = this,
                    Location = new Point(f.Right - 186, f.Y + 1),
                    Size = new Size(94, 22),
                    Text = UiKit.L("重置快捷键", "Reset Keys"),
                    Variant = MirButtonVariant.Standard,
                    Visible = false,
                };
                ResetKeysButton.Click += (o, e) =>
                {
                    if (Actor?.Magics != null)
                    {
                        foreach (var m in Actor.Magics)
                        {
                            if (m.Key != 0)
                            {
                                m.Key = 0;
                                Network.Enqueue(new C.MagicKey { Spell = m.Spell, Key = 0 });
                            }
                        }
                    }
                    if (GameScene.Scene?.SkillBarDialogs != null)
                    {
                        foreach (var bar in GameScene.Scene.SkillBarDialogs)
                            bar.Update();
                    }
                    RefreshInterface();
                };
            }

            var closeFooterBtn = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.Right - 86, f.Y + 1),
                Size = new Size(82, 22),
                Text = UiKit.L("关 闭", "Close"),
                Variant = MirButtonVariant.Standard,
            };
            closeFooterBtn.Click += (o, e) => Hide();

            ShowCharacterPage();
        }

        private static MirLabel CreateCardLabel(MirControl parent, int x, int y, int width, Color col, string text = "", bool right = false)
        {
            return new MirLabel
            {
                Parent = parent,
                AutoSize = false,
                Location = new Point(x, y),
                Size = new Size(width, 18),
                DrawFormat = (right ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = col,
                OutLine = true,
                NotControl = true,
                Text = text,
            };
        }

        private static MirLabel AddStatRow(MirControl parent, int rowIdx, string caption, Color valCol)
        {
            int y = 12 + rowIdx * 26;
            CreateCardLabel(parent, 16, y, 210, UiKit.MutedLabelColour, caption);
            return CreateCardLabel(parent, 228, y, parent.Size.Width - 244, valCol, "0", right: true);
        }

        private static bool IsPassiveSpell(Spell spell)
        {
            return spell is Spell.Fencing or Spell.Slaying or Spell.SpiritSword or Spell.FatalSword
                or Spell.DoubleSlash or Spell.MentalState;
        }

        private List<ClientMagic> GetFilteredMagics()
        {
            var list = Actor?.Magics ?? new List<ClientMagic>();
            if (_skillFilterTab == 1)
                return list.Where(m => !IsPassiveSpell(m.Spell)).ToList();
            if (_skillFilterTab == 2)
                return list.Where(m => IsPassiveSpell(m.Spell)).ToList();
            return list;
        }

        private void CycleComboSlot(int slotIdx)
        {
            var actives = (Actor?.Magics ?? new List<ClientMagic>()).Where(m => !IsPassiveSpell(m.Spell)).ToList();
            if (actives.Count == 0) return;

            Spell current = Settings.ComboSpells[slotIdx];
            int idx = actives.FindIndex(m => m.Spell == current);
            Spell next = (idx < 0 || idx + 1 >= actives.Count) ? actives[0].Spell : actives[idx + 1].Spell;
            Settings.ComboSpells[slotIdx] = next;
            Settings.Save();
            RefreshComboSlotLabels();
        }

        private void RefreshComboSlotLabels()
        {
            if (_comboSlotButtons == null || _comboSlotButtons[0] == null) return;
            _refreshing = true;
            try
            {
                for (int i = 0; i < 4; i++)
                {
                    Spell sp = Settings.ComboSpells[i];
                    if (sp == Spell.None)
                    {
                        _comboSlotButtons[i].Text = UiKit.L("(未设置 — 点击选择)", "(Empty — Click)");
                        _comboSlotButtons[i].Selected = false;
                    }
                    else
                    {
                        var m = Actor?.Magics?.FirstOrDefault(x => x.Spell == sp);
                        _comboSlotButtons[i].Text = m != null ? $"{m.Name} (Lv.{m.Level})" : sp.ToString();
                        _comboSlotButtons[i].Selected = true;
                    }
                }
                if (ComboEnabledCheckBox != null)
                    ComboEnabledCheckBox.Checked = Settings.ComboEnabled;
            }
            finally { _refreshing = false; }
        }

        private void RefreshSkillTabView()
        {
            if (_skillTabBar != null && _skillTabBar.SelectedIndex != _skillFilterTab)
                _skillTabBar.SelectedIndex = _skillFilterTab;

            bool isCombo = _skillFilterTab == 3 && !IsHero;
            if (_comboPanel != null) _comboPanel.Visible = isCombo;
            if (_skillScrollBar != null) _skillScrollBar.Visible = !isCombo;
            if (isCombo)
            {
                for (int i = 0; i < Magics.Length; i++) Magics[i].Visible = false;
                RefreshComboSlotLabels();
            }
            else
            {
                RefreshInterface();
            }
        }

        public override void Show()
        {
            if (Visible) return;
            Visible = true;
        }

        public override void Hide()
        {
            GameScene.Scene?.SocketDialog?.Hide();
            base.Hide();
        }

        public void ApplyPreviewData(UserObject demoActor, bool showSkills = false, string loverName = null)
        {
            Actor = demoActor;
            if (demoActor?.Equipment != null)
            {
                for (int i = 0; i < Grid.Length; i++)
                    Grid[i].CustomItemArray = demoActor.Equipment;
            }
            if (!string.IsNullOrEmpty(loverName))
                LoverLabel.Text = loverName;
            if (showSkills) ShowSkillPage();
            else ShowCharacterPage();
            RefreshInterface();
        }

        private void UpdatePageButtons(int activePage)
        {
            _suppressMainTab = true;
            if (_mainTabBar != null)
                _mainTabBar.SelectedIndex = activePage;
            _suppressMainTab = false;

            bool onSkills = activePage == 3;
            if (!IsHero)
            {
                if (HideHelmetCheckBox != null) HideHelmetCheckBox.Visible = !onSkills;
                if (HeroInfoButton != null) HeroInfoButton.Visible = !onSkills;
                if (AutoCastCheckBox != null) AutoCastCheckBox.Visible = onSkills;
                if (ResetKeysButton != null) ResetKeysButton.Visible = onSkills;
            }
        }

        public void ShowCharacterPage()
        {
            CharacterPage.Visible = true;
            StatusPage.Visible = false;
            StatePage.Visible = false;
            SkillPage.Visible = false;
            if (TitlePage != null) TitlePage.Visible = false;
            UpdatePageButtons(0);
        }

        public void ShowStatusPage()
        {
            CharacterPage.Visible = false;
            StatusPage.Visible = true;
            StatePage.Visible = false;
            SkillPage.Visible = false;
            if (TitlePage != null) TitlePage.Visible = false;
            UpdatePageButtons(1);
        }

        public void ShowStatePage()
        {
            CharacterPage.Visible = false;
            StatusPage.Visible = false;
            StatePage.Visible = true;
            SkillPage.Visible = false;
            if (TitlePage != null) TitlePage.Visible = false;
            UpdatePageButtons(2);
        }

        public void ShowSkillPage()
        {
            CharacterPage.Visible = false;
            StatusPage.Visible = false;
            StatePage.Visible = false;
            SkillPage.Visible = true;
            if (TitlePage != null) TitlePage.Visible = false;
            UpdatePageButtons(3);
            RefreshSkillTabView();
        }

        public void ShowTitlePage()
        {
            if (TitlePage == null) return;
            CharacterPage.Visible = false;
            StatusPage.Visible = false;
            StatePage.Visible = false;
            SkillPage.Visible = false;
            TitlePage.Visible = true;
            UpdatePageButtons(4);
        }

        private string GetClassDisplayName()
        {
            return Actor.Class switch
            {
                MirClass.Warrior => UiKit.L("战士", "Warrior"),
                MirClass.Wizard => UiKit.L("法师", "Wizard"),
                MirClass.Taoist => UiKit.L("道士", "Taoist"),
                MirClass.Assassin => UiKit.L("刺客", "Assassin"),
                MirClass.Archer => UiKit.L("弓手", "Archer"),
                _ => Actor.Class.ToString(),
            };
        }

        private void RefreshInterface()
        {
            if (Actor == null) return;
            _refreshing = true;
            try
            {
                ClassImage.Index = Actor.Class switch
                {
                    MirClass.Warrior => 100,
                    MirClass.Wizard => 101,
                    MirClass.Taoist => 102,
                    MirClass.Assassin => 103,
                    MirClass.Archer => 104,
                    _ => 100,
                };

                string classStr = GetClassDisplayName();
                string prefix = IsHero ? UiKit.L("英雄", "Hero") : UiKit.L("角色信息", "Character");
                Title = $"{prefix} · {Actor.Name} (Lv.{Actor.Level} {classStr})";

                NameLabel.Text = Actor.Name;
                GuildLabel.Text = (Actor.GuildName + " " + Actor.GuildRankName).Trim();

                string activeTitle = TitleCatalog.GetDisplayName(Actor.ActiveTitle, UiKit.IsChinese());
                _paperdollSubtitle.Text = string.IsNullOrEmpty(activeTitle) ? $"{classStr} · Lv.{Actor.Level}" : $"{activeTitle} · {classStr}";

                if (HideHelmetCheckBox != null)
                    HideHelmetCheckBox.Checked = Actor.HideHelmet;
                if (HeroInfoButton != null)
                    HeroInfoButton.Enabled = GameScene.Hero != null;

                // Update Paperdoll Stage & Quick Stats on CharacterPage
                if (CharacterPage.Visible)
                {
                    if (_paperdollStage != null)
                    {
                        _paperdollStage.Female = Actor.Gender == MirGender.Female;
                        _paperdollStage.HideHelmet = Actor.HideHelmet;
                        _paperdollStage.CharacterClass = Actor.Class;
                        _paperdollStage.HairIndex = Actor.Hair;

                        var armourItem = Grid[(int)EquipmentSlot.Armour].Item;
                        if (armourItem != null)
                        {
                            var realArmour = Functions.GetRealItem(armourItem.Info, Actor.Level, Actor.Class, GameScene.ItemInfoList);
                            _paperdollStage.ArmourImage = realArmour.Image;
                            _paperdollStage.ArmourEffect = (Actor.WingEffect == 1 || Actor.WingEffect == 2) ? Actor.WingEffect : 0;
                        }
                        else
                        {
                            _paperdollStage.ArmourImage = -1;
                            _paperdollStage.ArmourEffect = 0;
                        }

                        var weaponItem = Grid[(int)EquipmentSlot.Weapon].Item;
                        if (weaponItem != null)
                        {
                            var realWeapon = Functions.GetRealItem(weaponItem.Info, Actor.Level, Actor.Class, GameScene.ItemInfoList);
                            _paperdollStage.WeaponImage = realWeapon.Image;
                        }
                        else
                        {
                            _paperdollStage.WeaponImage = -1;
                        }

                        var helmItem = Grid[(int)EquipmentSlot.Helmet].Item;
                        _paperdollStage.HelmetImage = helmItem != null ? helmItem.Info.Image : -1;
                    }

                    int maxHp = Math.Max(1, Actor.Stats[Stat.HP]);
                    int maxMp = Math.Max(1, Actor.Stats[Stat.MP]);
                    _quickHpLabel.Text = UiKit.L($"生命值  {Actor.HP} / {maxHp}", $"HP  {Actor.HP} / {maxHp}");
                    _quickHpBar.Ratio = Math.Clamp(Actor.HP / (float)maxHp, 0f, 1f);
                    _quickMpLabel.Text = UiKit.L($"魔法值  {Actor.MP} / {maxMp}", $"MP  {Actor.MP} / {maxMp}");
                    _quickMpBar.Ratio = Math.Clamp(Actor.MP / (float)maxMp, 0f, 1f);

                    _quickStatValues[0].Text = $"{Actor.Stats[Stat.MinDC]} - {Actor.Stats[Stat.MaxDC]}";
                    _quickStatValues[1].Text = $"{Actor.Stats[Stat.MinAC]} - {Actor.Stats[Stat.MaxAC]}";
                    _quickStatValues[2].Text = $"{Actor.Stats[Stat.MinMAC]} - {Actor.Stats[Stat.MaxMAC]}";
                    _quickStatValues[3].Text = $"{Actor.Stats[Stat.MinMC]} - {Actor.Stats[Stat.MaxMC]}";
                    _quickStatValues[4].Text = $"{Actor.Stats[Stat.MinSC]} - {Actor.Stats[Stat.MaxSC]}";
                    _quickStatValues[5].Text = $"+{Actor.Stats[Stat.Accuracy]}";
                    _quickStatValues[6].Text = $"+{Actor.Stats[Stat.Agility]}";
                    _quickStatValues[7].Text = $"{Actor.Stats[Stat.Luck]}";
                    _quickStatValues[8].Text = $"{Actor.Stats[Stat.AttackSpeed]}";
                    _quickStatValues[9].Text = $"{Actor.Stats[Stat.CriticalRate]}% (+{Actor.Stats[Stat.CriticalDamage]})";
                    _quickStatValues[10].Text = $"{Actor.CurrentHandWeight}/{Actor.Stats[Stat.HandWeight]} · {Actor.CurrentWearWeight}/{Actor.Stats[Stat.WearWeight]}";

                    string guildDisplay = string.IsNullOrWhiteSpace(Actor.GuildName)
                        ? UiKit.L("无行会", "No Guild")
                        : (string.IsNullOrWhiteSpace(Actor.GuildRankName) ? Actor.GuildName : $"{Actor.GuildName} ({Actor.GuildRankName})");
                    string loverDisplay = !string.IsNullOrWhiteSpace(LoverLabel?.Text)
                        ? LoverLabel.Text
                        : (GameScene.Scene?.RelationshipDialog?.LoverName ?? string.Empty);
                    if (string.IsNullOrWhiteSpace(loverDisplay)) loverDisplay = UiKit.L("无", "None");
                    _bottomMetaLabel.Text = UiKit.L(
                        $"行会：{guildDisplay}   ·   伴侣：{loverDisplay}   ·   声望：{Actor.Reputation:N0}",
                        $"Guild: {guildDisplay}  ·  Spouse: {loverDisplay}  ·  Rep: {Actor.Reputation:N0}");

                    float expRatio = Actor.MaxExperience > 0 ? Math.Clamp((float)(Actor.Experience / (double)Actor.MaxExperience), 0f, 1f) : 0f;
                    _expBar.Ratio = expRatio;
                    _expBar.LabelText = UiKit.L(
                        $"Lv.{Actor.Level}  经验 {Actor.Experience:N0} / {Actor.MaxExperience:N0} ({expRatio * 100f:0.0}%)",
                        $"Lv.{Actor.Level}  EXP {Actor.Experience:N0} / {Actor.MaxExperience:N0} ({expRatio * 100f:0.0}%)");
                }

                // Update SkillPage rows & detail card
                if (SkillPage.Visible)
                {
                    int totalSkills = Actor.Magics?.Count ?? 0;
                    _skillTabBar?.SetTabText(0, UiKit.L($"全部技能 ({totalSkills})", $"All ({totalSkills})"));
                    if (AutoCastCheckBox != null) AutoCastCheckBox.Checked = Settings.AutoCastEnabled;

                    if (_skillFilterTab != 3)
                    {
                        var filtered = GetFilteredMagics();
                        int maxScroll = Math.Max(0, filtered.Count - Magics.Length);
                        if (_skillScrollBar != null)
                        {
                            _skillScrollBar.Maximum = maxScroll;
                            if (StartIndex > maxScroll) StartIndex = maxScroll;
                            if (_skillScrollBar.Value != StartIndex) _skillScrollBar.Value = StartIndex;
                        }

                        if (_selectedMagic == null || !filtered.Contains(_selectedMagic))
                            _selectedMagic = filtered.Count > 0 ? filtered[0] : null;

                        MagicButton selectedBtn = null;
                        for (int i = 0; i < Magics.Length; i++)
                        {
                            if (i + StartIndex >= filtered.Count)
                            {
                                Magics[i].Visible = false;
                                Magics[i].Selected = false;
                                continue;
                            }
                            var m = filtered[i + StartIndex];
                            Magics[i].Visible = true;
                            Magics[i].Selected = m == _selectedMagic;
                            Magics[i].Update(m);
                            if (m == _selectedMagic) selectedBtn = Magics[i];
                        }

                        if (_selectedMagic != null)
                        {
                            _skillDetailHeader.Text = UiKit.L(
                                $"{_selectedMagic.Name} Lv.{_selectedMagic.Level} · 技能说明",
                                $"{_selectedMagic.Name} Lv.{_selectedMagic.Level} · Details");
                            string desc = selectedBtn?.SkillButton?.Hint;
                            if (string.IsNullOrWhiteSpace(desc))
                            {
                                desc = UiKit.L(
                                    $"当前等级 Lv.{_selectedMagic.Level}   ·   基础消耗：{_selectedMagic.BaseCost} MP   ·   点击右侧热键按钮绑定快捷键。",
                                    $"Level {_selectedMagic.Level}  ·  Base Cost: {_selectedMagic.BaseCost} MP  ·  Click keycap to bind hotkey.");
                            }
                            else
                            {
                                desc = string.Join("  ", desc.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries).Take(2));
                            }
                            _skillDetailLabel.Text = desc;
                        }
                        else
                        {
                            _skillDetailHeader.Text = UiKit.L("技能说明", "Skill Details");
                            _skillDetailLabel.Text = UiKit.L("尚未学习任何此类技能。", "No skills learned in this category.");
                        }
                    }
                }

                // Update TitlePage
                if (TitlePage != null && TitlePage.Visible)
                {
                    bool zh = UiKit.IsChinese();
                    int rep = Actor.Reputation;
                    _repScoreLabel.Text = UiKit.L($"当前声望：{rep:N0}", $"Reputation: {rep:N0}");
                    string curT = string.IsNullOrEmpty(Actor.ActiveTitle)
                        ? UiKit.L("未佩戴", "None")
                        : TitleCatalog.GetDisplayName(Actor.ActiveTitle, zh);
                    _activeTitleLabel.Text = UiKit.L($"当前称号：{curT}", $"Active: {curT}");

                    TitleDefinition nextMilestone = TitleCatalog.All.FirstOrDefault(t => t.MinReputation > rep);
                    if (nextMilestone != null)
                    {
                        float r = Math.Clamp(rep / (float)Math.Max(1, nextMilestone.MinReputation), 0f, 1f);
                        _repProgressBar.Ratio = r;
                        _repProgressBar.LabelText = UiKit.L(
                            $"下一阶「{nextMilestone.NameZh}」：{rep:N0} / {nextMilestone.MinReputation:N0}",
                            $"Next 「{nextMilestone.NameEn}」: {rep:N0} / {nextMilestone.MinReputation:N0}");
                    }
                    else
                    {
                        _repProgressBar.Ratio = 1f;
                        _repProgressBar.LabelText = UiKit.L("已达成最高声望阶级！", "Maximum Reputation Reached!");
                    }

                    for (int i = 0; i < TitleCatalog.All.Length; i++)
                    {
                        var def = TitleCatalog.All[i];
                        bool unlocked = rep >= def.MinReputation;
                        bool equipped = string.Equals(Actor.ActiveTitle, def.Id, StringComparison.OrdinalIgnoreCase);
                        string name = zh ? def.NameZh : def.NameEn;
                        string status = equipped
                            ? UiKit.L("✓ 佩戴中", "✓ Active")
                            : (unlocked ? UiKit.L("已解锁 · 点击佩戴", "Unlocked · Equip") : UiKit.L($"需要声望 {def.MinReputation:N0}", $"Req. Rep {def.MinReputation:N0}"));
                        _titleRowButtons[i].Text = $"{name}   —   {status}";
                        _titleRowButtons[i].Enabled = unlocked;
                        _titleRowButtons[i].Selected = equipped;
                        _titleRowButtons[i].Active = equipped;
                    }
                }
            }
            finally
            {
                _refreshing = false;
            }
        }

        public MirItemCell GetCell(ulong id)
        {
            for (int i = 0; i < Grid.Length; i++)
            {
                if (Grid[i].Item == null || Grid[i].Item.UniqueID != id) continue;
                return Grid[i];
            }
            return null;
        }
    }
}
