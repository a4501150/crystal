using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class HeroInventoryDialog : MirWindowFrame
    {
        public MirImageControl[] LockBar = new MirImageControl[4];
        public MirImageControl HPLockBar, MPLockBar;
        public MirItemCell[] Grid;
        public MirSkinButton HPButton, MPButton;
        public MirLabel AutoHPPercentLabel, AutoMPPercentLabel;
        public MirItemCell HPItem, MPItem;

        private bool AutoPot => GameScene.Hero != null && GameScene.Hero.AutoPot;
        private uint AutoHPPercent => GameScene.Hero?.AutoHPPercent ?? 0;
        private uint AutoMPPercent => GameScene.Hero?.AutoMPPercent ?? 0;

        public MirSkinButton CloseButton;

        public HeroInventoryDialog()
        {
            const int w = 356, h = 304;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Visible = false;
            Title = UiKit.L("英雄包裹", "Hero Inventory");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            // 8x5 grid container
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 186),
                NotControl = true
            };

            Grid = new MirItemCell[8 * 5];

            for (int x = 0; x < 8; x++)
            {
                for (int y = 0; y < 5; y++)
                {
                    int idx = 8 * y + x;
                    Grid[idx] = new MirItemCell
                    {
                        ItemSlot = 2 + idx,
                        GridType = MirGridType.HeroInventory,
                        Library = Libraries.Items,
                        Parent = this,
                        Size = new Size(38, 34),
                        Location = new Point(c.X + 10 + x * 40, c.Y + 10 + y * 35),
                    };

                    if (idx >= 40)
                        Grid[idx].Visible = false;
                }
            }

            for (int i = 0; i < LockBar.Length; i++)
            {
                int rowIndex = i;
                LockBar[i] = new MirImageControl
                {
                    DrawImage = false,
                    Location = new Point(c.X + 10, c.Y + 45 + i * 35),
                    Size = new Size(318, 34),
                    Parent = this,
                    NotControl = true,
                    Visible = false,
                };
                LockBar[i].BeforeDraw += (o, e) =>
                {
                    if (!LockBar[rowIndex].Visible) return;
                    var r = LockBar[rowIndex].DisplayRectangle;
                    DXManager.FillRect(r, Color.FromArgb(165, 14, 11, 8));
                    DXManager.StrokeRect(r, Color.FromArgb(140, 128, 98, 56), 1);
                };
            }

            // Auto-potion panel below grid
            int autoY = c.Y + 194;
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, autoY),
                Size = new Size(c.Width - 8, 44),
                NotControl = true
            };

            HPLockBar = new MirImageControl
            {
                DrawImage = false,
                Location = new Point(c.X + 8, autoY + 4),
                Size = new Size(156, 36),
                Parent = this,
                NotControl = true,
                Visible = false,
            };
            HPLockBar.BeforeDraw += (o, e) =>
            {
                if (!HPLockBar.Visible) return;
                DXManager.FillRect(HPLockBar.DisplayRectangle, Color.FromArgb(150, 14, 11, 8));
            };

            MPLockBar = new MirImageControl
            {
                DrawImage = false,
                Location = new Point(c.X + 168, autoY + 4),
                Size = new Size(156, 36),
                Parent = this,
                NotControl = true,
                Visible = false,
            };
            MPLockBar.BeforeDraw += (o, e) =>
            {
                if (!MPLockBar.Visible) return;
                DXManager.FillRect(MPLockBar.DisplayRectangle, Color.FromArgb(150, 14, 11, 8));
            };

            HPButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(c.X + 10, autoY + 6), Size = new Size(64, 22), Text = UiKit.L("红药线", "HP %"), Visible = false };
            HPButton.Click += (o, e) =>
            {
                MirAmountBox amountBox = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EnterValue), 116, 99);
                amountBox.OKButton.Click += (o1, a) => Network.Enqueue(new C.SetAutoPotValue { Stat = Stat.HP, Value = amountBox.Amount });
                amountBox.Show();
            };

            AutoHPPercentLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(c.X + 76, autoY + 6),
                AutoSize = false,
                Size = new Size(40, 22),
                ForeColour = UiKit.DangerColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Visible = false
            };

            HPItem = new MirItemCell
            {
                ItemSlot = 0,
                GridType = MirGridType.HeroHPItem,
                Library = Libraries.Items,
                Parent = this,
                Size = new Size(36, 34),
                Location = new Point(c.X + 118, autoY + 5),
                Visible = false
            };

            MPButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(c.X + 174, autoY + 6), Size = new Size(64, 22), Text = UiKit.L("蓝药线", "MP %"), Visible = false };
            MPButton.Click += (o, e) =>
            {
                MirAmountBox amountBox = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EnterValue), 116, 99);
                amountBox.OKButton.Click += (o1, a) => Network.Enqueue(new C.SetAutoPotValue { Stat = Stat.MP, Value = amountBox.Amount });
                amountBox.Show();
            };

            AutoMPPercentLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(c.X + 240, autoY + 6),
                AutoSize = false,
                Size = new Size(40, 22),
                ForeColour = UiKit.CreditValueColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Visible = false
            };

            MPItem = new MirItemCell
            {
                ItemSlot = 0,
                GridType = MirGridType.HeroMPItem,
                Library = Libraries.Items,
                Parent = this,
                Size = new Size(36, 34),
                Location = new Point(c.X + 282, autoY + 5),
                Visible = false
            };

            _ = new MirLabel
            {
                Parent = this,
                Location = new Point(f.X + 8, f.Y + 2),
                Size = new Size(f.Width - 16, 20),
                Text = UiKit.L("提示: 拖入药水设置英雄自动补给", "Drag potions into auto-pot slots"),
                ForeColour = UiKit.MutedLabelColour,
                OutLine = true,
                NotControl = true,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter
            };

            if (GameScene.Hero != null)
                RefreshInterface();
        }

        public void RefreshInterface()
        {
            if (GameScene.Hero == null) return;
            foreach (MirItemCell grid in Grid)
            {
                grid.Enabled = grid.ItemSlot < GameScene.Hero.Inventory.Length;
            }

            for (int i = 0; i < LockBar.Length; i++)
            {
                LockBar[i].Visible = GameScene.Hero.Inventory.Length < 11 + 8 * i;
            }

            HPLockBar.Visible = !AutoPot;
            MPLockBar.Visible = !AutoPot;
            HPButton.Visible = AutoPot;
            MPButton.Visible = AutoPot;
            AutoHPPercentLabel.Visible = AutoPot;
            AutoMPPercentLabel.Visible = AutoPot;
            HPItem.Visible = AutoPot;
            MPItem.Visible = AutoPot;
            AutoHPPercentLabel.Text = AutoHPPercent.ToString() + '%';
            AutoMPPercentLabel.Text = AutoMPPercent.ToString() + '%';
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

        public void DisplayItemGridEffect(ulong id, int type = 0)
        {
            MirItemCell cell = GetCell(id);

            if (cell.Item == null) return;

            MirAnimatedControl animEffect = null;

            switch (type)
            {
                case 0:
                    animEffect = new MirAnimatedControl
                    {
                        Animated = true,
                        AnimationCount = 9,
                        AnimationDelay = 150,
                        Index = 410,
                        Library = Libraries.Prguse,
                        Location = cell.Location,
                        Parent = this,
                        Loop = false,
                        NotControl = true,
                        UseOffSet = true,
                        Blending = true,
                        BlendingRate = 1F
                    };
                    animEffect.AfterAnimation += (o, e) => animEffect.Dispose();
                    SoundManager.PlaySound(20000 + (ushort)Spell.MagicShield * 10);
                    break;
            }
        }
    }
    public sealed class HeroBeltDialog : MirImageControl
    {
        public MirLabel[] Key = new MirLabel[2];
        public MirSkinButton CloseButton, RotateButton;
        public MirItemCell[] Grid;
        private bool _vertical = false;

        public HeroBeltDialog()
        {
            DrawImage = false;
            DrawControlTexture = false;
            Size = new Size(124, 46);
            Movable = true;
            Sort = true;
            Visible = true;
            Location = new Point(GameScene.Scene.MainDialog.Location.X + 624, Settings.ScreenHeight - 156);

            BeforeDraw += BeltPanel_BeforeDraw;

            Grid = new MirItemCell[2];
            for (int x = 0; x < 2; x++)
            {
                Grid[x] = new MirItemCell
                {
                    ItemSlot = x,
                    Size = new Size(38, 36),
                    GridType = MirGridType.HeroInventory,
                    Library = Libraries.Items,
                    Parent = this,
                    Location = new Point(8 + x * 42, 5),
                };
            }

            for (int i = 0; i < Key.Length; i++)
            {
                Key[i] = new MirLabel
                {
                    Parent = this,
                    Size = new Size(18, 14),
                    Location = new Point(10 + i * 42, 6),
                    ForeColour = UiKit.GoldTitleColour,
                    Font = new Font(Settings.FontName, 7F, FontStyle.Bold),
                    OutLine = true,
                    NotControl = true,
                    Text = (i + 7).ToString()
                };
            }

            RotateButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(94, 5), Size = new Size(24, 17), Text = "↻", Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Rotate) };
            RotateButton.Click += (o, e) => Flip();

            CloseButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(94, 24), Size = new Size(24, 17), Text = "×", Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.CloseKey), CMain.InputKeys.GetKey(KeybindOptions.Belt)) };
            CloseButton.Click += (o, e) => Hide();
        }

        private void BeltPanel_BeforeDraw(object sender, EventArgs e)
        {
            if (!Visible) return;
            UiKit.DrawNineSlice(UiThemeKind.OrnateBronze, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
        }

        public void Flip()
        {
            _vertical = !_vertical;
            if (_vertical)
            {
                Size = new Size(46, 112);
                Location = new Point(0, 446);
                for (int x = 0; x < 2; x++)
                {
                    Grid[x].Location = new Point(6, 8 + x * 38);
                    Key[x].Location = new Point(8, 8 + x * 38);
                }
                RotateButton.Location = new Point(5, 86);
                CloseButton.Location = new Point(24, 86);
            }
            else
            {
                Size = new Size(112, 46);
                Location = new Point(GameScene.Scene.MainDialog.Location.X + 475, Settings.ScreenHeight - 150);
                for (int x = 0; x < 2; x++)
                {
                    Grid[x].Location = new Point(8 + x * 38, 6);
                    Key[x].Location = new Point(10 + x * 38, 6);
                }
                RotateButton.Location = new Point(86, 5);
                CloseButton.Location = new Point(86, 24);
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
    public sealed class HeroMenuPanel : MirImageControl
    {
        public MirSkinButton HeroMagicsButton, HeroInventoryButton, HeroEquipmentButton;

        public HeroMenuPanel(MirControl parent)
        {
            DrawImage = false;
            DrawControlTexture = false;
            Size = new Size(34, 76);
            Parent = parent;

            Location = new Point(((Settings.ScreenWidth / 2) - (Size.Width / 2)) + 362, Settings.ScreenHeight - Size.Height - 77);

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiThemeKind.OrnateBronze, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            };

            HeroMagicsButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(5, 5), Size = new Size(24, 20), Text = UiKit.L("技", "S"), Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HeroSkills), CMain.InputKeys.GetKey(KeybindOptions.HeroSkills)) };
            HeroMagicsButton.Click += (o, e) =>
            {
                if (GameScene.Scene.HeroDialog.Visible && GameScene.Scene.HeroDialog.SkillPage.Visible)
                    GameScene.Scene.HeroDialog.Hide();
                else
                {
                    GameScene.Scene.HeroDialog.Show();
                    GameScene.Scene.HeroDialog.ShowSkillPage();
                }
            };

            HeroInventoryButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(5, 28), Size = new Size(24, 20), Text = UiKit.L("包", "B"), Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HeroInventory), CMain.InputKeys.GetKey(KeybindOptions.HeroInventory)) };
            HeroInventoryButton.Click += (o, e) => GameScene.Scene.HeroInventoryDialog.Visible = !GameScene.Scene.HeroInventoryDialog.Visible;

            HeroEquipmentButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(5, 51), Size = new Size(24, 20), Text = UiKit.L("装", "E"), Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HeroCharacter), CMain.InputKeys.GetKey(KeybindOptions.HeroEquipment)) };
            HeroEquipmentButton.Click += (o, e) =>
            {
                if (GameScene.Scene.HeroDialog.Visible && GameScene.Scene.HeroDialog.CharacterPage.Visible)
                    GameScene.Scene.HeroDialog.Hide();
                else
                {
                    GameScene.Scene.HeroDialog.Show();
                    GameScene.Scene.HeroDialog.ShowCharacterPage();
                }
            };
        }

        public void Toggle()
        {
            Visible = !Visible;
        }
    }
    public sealed class HeroInfoPanel : MirImageControl
    {
        private MirImageControl Avatar, NameContainer, HealthContainer, HealthBar, ManaBar, ExperienceBar, DangerAvatar, DeadAvatar;
        private MirLabel NameLabel, LevelLabel, Hplabel, Mplabel, ExLabel;
        private DateTime NextAvatarChange;
        private HeroAutoPotPreview HPItem, MPItem;
        private MirSkinProgressBar _hpBar, _mpBar, _xpBar;

        private string Name => GameScene.Hero?.Name ?? "";
        private int Level => GameScene.Hero?.Level ?? 0;
        private MirClass Class => GameScene.Hero?.Class ?? MirClass.Warrior;
        private MirGender Gender => GameScene.Hero?.Gender ?? MirGender.Male;
        private long Experience => GameScene.Hero?.Experience ?? 0;
        private long MaxExperience => Math.Max(1, GameScene.Hero?.MaxExperience ?? 1);
        private byte PercentHealth => GameScene.Hero?.PercentHealth ?? 0;
        private byte PercentMana => GameScene.Hero?.PercentMana ?? 0;
        private bool Dead => GameScene.Scene.HeroSpawnState == HeroSpawnState.Dead;

        public HeroInfoPanel()
        {
            DrawImage = false;
            DrawControlTexture = false;
            Size = new Size(194, 84);
            Location = new Point(95, 48);

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiThemeKind.OrnateBronze, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
                UiKit.DrawNineSlice(UiThemeKind.OrnateBronze, "slot_bg", DisplayLocation.X + 8, DisplayLocation.Y + 8, 46, 46);
                RefreshBars();
            };

            Avatar = new MirImageControl
            {
                Index = 1400,
                Library = Libraries.Prguse,
                Location = new Point(12, 12),
                Parent = this,
                Visible = true
            };
            Avatar.BeforeDraw += Avatar_BeforeDraw;

            DangerAvatar = new MirImageControl
            {
                Index = 1750,
                Library = Libraries.Prguse,
                Location = new Point(12, 12),
                Parent = this,
                Visible = false
            };

            DeadAvatar = new MirImageControl
            {
                Index = 1379,
                Library = Libraries.Prguse,
                Location = new Point(12, 12),
                Parent = this,
                Visible = false
            };

            NameContainer = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            HealthContainer = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            HealthBar = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            ManaBar = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            ExperienceBar = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            Hplabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            Mplabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            ExLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };

            LevelLabel = new MirLabel
            {
                AutoSize = false,
                Size = new Size(28, 16),
                Location = new Point(8, 58),
                ForeColour = UiKit.GoldValueColour,
                Font = new Font(Settings.FontName, 7.5F, FontStyle.Bold),
                OutLine = true,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
            };

            NameLabel = new MirLabel
            {
                AutoSize = false,
                Size = new Size(146, 16),
                Location = new Point(38, 58),
                ForeColour = UiKit.WarmBodyColour,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                OutLine = true,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
            };

            _hpBar = new MirSkinProgressBar
            {
                Parent = this,
                Location = new Point(60, 10),
                Size = new Size(124, 13),
                Tone = MirProgressTone.Hp,
                Style = MirProgressStyle.Slim,
            };

            _mpBar = new MirSkinProgressBar
            {
                Parent = this,
                Location = new Point(60, 26),
                Size = new Size(124, 13),
                Tone = MirProgressTone.Mp,
                Style = MirProgressStyle.Slim,
            };

            _xpBar = new MirSkinProgressBar
            {
                Parent = this,
                Location = new Point(60, 42),
                Size = new Size(80, 11),
                Tone = MirProgressTone.Xp,
                Style = MirProgressStyle.Slim,
            };

            HPItem = new HeroAutoPotPreview()
            {
                Parent = this,
                Location = new Point(144, 40),
                GetInfo = () => { return GameScene.Hero?.HPItem[0]?.Info; }
            };

            MPItem = new HeroAutoPotPreview()
            {
                Parent = this,
                Location = new Point(166, 40),
                GetInfo = () => { return GameScene.Hero?.MPItem[0]?.Info; }
            };
        }

        public void Update()
        {
            Avatar.Index = GameScene.Scene.HeroAvatar(Class, Gender);
            DangerAvatar.Index = Avatar.Index + 350;
            NameLabel.Text = Name;
            LevelLabel.Text = "Lv" + Level.ToString();
        }

        private void RefreshBars()
        {
            if (GameScene.Hero == null) return;
            _hpBar.Ratio = Math.Clamp(PercentHealth / 100f, 0f, 1f);
            _hpBar.LabelText = $"{GameScene.Hero.HP}/{GameScene.Hero.Stats[Stat.HP]}";

            _mpBar.Ratio = Math.Clamp(PercentMana / 100f, 0f, 1f);
            _mpBar.LabelText = $"{GameScene.Hero.MP}/{GameScene.Hero.Stats[Stat.MP]}";

            double xpPct = Experience / (double)MaxExperience;
            _xpBar.Ratio = (float)Math.Clamp(xpPct, 0.0, 1.0);
            _xpBar.LabelText = $"{xpPct * 100:F1}%";
        }

        private void Avatar_BeforeDraw(object sender, EventArgs e)
        {
            DeadAvatar.Visible = Dead;
            if (PercentHealth > 20)
            {
                DangerAvatar.Visible = false;
                return;
            }
            if (CMain.Now < NextAvatarChange) return;

            NextAvatarChange = CMain.Now.AddMilliseconds(400);
            DangerAvatar.Visible = !DangerAvatar.Visible;
        }
    }
    public sealed class HeroAutoPotPreview : MirImageControl
    {
        public Func<ItemInfo> GetInfo;
        private ItemInfo Info => GetInfo();
        public MirLabel AmountLabel;

        public HeroAutoPotPreview()
        {
            DrawImage = false;
            NotControl = true;
            AutoSize = false;
            Size = new Size(20, 18);

            AmountLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(0, 4),
                AutoSize = false,
                Size = new Size(20, 14),
                DrawFormat = TextFormatFlags.Right,
                ForeColour = Color.Yellow,
                OutLine = true,
                Font = new Font(Settings.FontName, 6.5F, FontStyle.Bold),
                Visible = false
            };

            AfterDraw += AutoPotPreview_AfterDraw;
        }

        void AutoPotPreview_AfterDraw(object sender, EventArgs e)
        {
            UiKit.DrawNineSlice(UiThemeKind.OrnateBronze, "slot_bg", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            AmountLabel.Visible = Info != null;
            if (Info == null) return;
            AmountLabel.Text = CountItem(Info).ToString();
            Libraries.Items.Draw(Info.Image, DisplayLocation.Add(2, 2), new Size(Size.Width - 4, Size.Height - 4), Color.White);
            AmountLabel.Draw();
        }

        int CountItem(ItemInfo info)
        {
            var count = 0;
            if (GameScene.Hero == null) return count;

            for (int i = 0; i < GameScene.Hero.Inventory.Length; i++)
            {
                UserItem item = GameScene.Hero.Inventory[i];
                if (item == null) continue;
                if (item.Info.Index != info.Index) continue;

                count += item.Count;
            }
            return count;
        }
    }
    public sealed class HeroBehaviourPanel : MirImageControl
    {
        private MirSkinButton[] BehaviourButtons;
        public HeroBehaviourPanel()
        {
            AutoSize = false;
            Size = new Size(124, 24);
            DrawImage = false;
            DrawControlTexture = false;
            Location = new Point(GameScene.Scene.MainDialog.Location.X + 165, GameScene.Scene.MainDialog.Location.Y + 37);

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiThemeKind.OrnateBronze, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            };

            string[] shortLabels = UiKit.IsChinese()
                ? new[] { "攻", "守", "随", "定" }
                : new[] { "A", "D", "F", "S" };

            BehaviourButtons = new MirSkinButton[4];

            for (int i = 0; i < BehaviourButtons.Length; i++)
            {
                HeroBehaviour hb = (HeroBehaviour)i;
                BehaviourButtons[i] = new MirSkinButton
                {
                    Parent = this,
                    Variant = MirButtonVariant.Slim,
                    Location = new Point(4 + 29 * i, 3),
                    Size = new Size(27, 18),
                    Text = shortLabels[i],
                    Hint = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.HeroBehaviourFormat), Enum.Parse<HeroBehaviour>(i.ToString()).ToLocalizedString()),
                };
                BehaviourButtons[i].Click += (o, e) => SetBehaviour(hb);
            }
        }

        private void SetBehaviour(HeroBehaviour behaviour)
        {
            Network.Enqueue(new C.SetHeroBehaviour { Behaviour = behaviour });
        }
        public void UpdateBehaviour(HeroBehaviour behaviour)
        {
            for (int i = 0; i < BehaviourButtons.Length; i++)
            {
                bool active = (byte)behaviour == i;
                BehaviourButtons[i].Enabled = !active;
                BehaviourButtons[i].Selected = active;
            }
        }
    }
    public sealed class HeroManageDialog : MirWindowFrame
    {
        public HeroManageAvatar CurrentAvatar;
        public HeroManageAvatar[] Avatars = new HeroManageAvatar[8];
        public MirSkinButton CloseButton;
        private Rectangle _contentRect;

        public HeroManageDialog()
        {
            const int w = 368, h = 204;
            FooterStyle = WindowFooterStyle.Slim;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("英雄切换管理", "Hero Management");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            _contentRect = c;

            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            _ = new MirLabel { Parent = this, Location = new Point(c.X + 8, c.Y + 6), Size = new Size(76, 18), Text = UiKit.L("当前英雄", "Active"), ForeColour = UiKit.GoldTitleColour, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), OutLine = true, DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, NotControl = true };
            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 8, c.Y + 26), Size = new Size(76, 114), NotControl = true };

            _ = new MirLabel { Parent = this, Location = new Point(c.X + 94, c.Y + 6), Size = new Size(240, 18), Text = UiKit.L("寄放英雄 (点击切换)", "Stored Heroes (Click to Switch)"), ForeColour = UiKit.GoldTitleColour, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), OutLine = true, DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter, NotControl = true };
            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 92, c.Y + 26), Size = new Size(c.Width - 100, 114), NotControl = true };

            CurrentAvatar = new HeroManageAvatar() { Parent = this, Location = new Point(c.X + 20, c.Y + 56) };

            for (int i = 0; i < Avatars.Length; i++)
            {
                int index = i;
                Avatars[i] = new HeroManageAvatar() { Parent = this };
                Avatars[i].Click += (o, e) =>
                {
                    if (Avatars[index].Info == null) return;
                    MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MakeActiveHero), Avatars[index].Info.Name), MirMessageBoxButtons.YesNo);
                    messageBox.YesButton.Click += (o1, e1) => Network.Enqueue(new C.ChangeHero { ListIndex = index + 1 });
                    messageBox.Show();
                };
            }
        }

        public void RefreshInterface()
        {
            var c = _contentRect;
            for (int i = 0; i < Avatars.Length; i++)
            {
                Avatars[i].Location = new Point(c.X + 104 + 58 * (i % 4), c.Y + 34 + 50 * (i / 4));
                if (i > GameScene.MaximumHeroCount - 2)
                {
                    Avatars[i].Info = null;
                    Avatars[i].Visible = false;
                    Avatars[i].NotControl = true;
                    continue;
                }

                Avatars[i].Info = GameScene.HeroStorage[i];
                Avatars[i].Visible = GameScene.HeroStorage[i] != null;
                Avatars[i].NotControl = false;
            }
        }

        public void SetCurrentHero(ClientHeroInformation hero)
        {
            CurrentAvatar.Location = new Point(_contentRect.X + 22, _contentRect.Y + 56);
            CurrentAvatar.Info = hero;
        }

        public override void Show()
        {
            RefreshInterface();
            base.Show();
        }
    }
    public sealed class HeroManageAvatar : MirImageControl
    {
        const int DefaultIndex = 1689;
        private ClientHeroInformation info;
        public ClientHeroInformation Info
        {
            get { return info; }
            set
            {
                info = value;
                if (info == null)
                {
                    Visible = false;
                }
                else
                {
                    Index = GameScene.Scene.HeroAvatar(info.Class, info.Gender) + 370;
                    Hint = info.ToString();
                    Visible = true;
                }
            }
        }
        public HeroManageAvatar()
        {
            Index = DefaultIndex;
            Library = Libraries.Prguse;
            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiThemeKind.OrnateBronze, "slot_bg", DisplayLocation.X - 4, DisplayLocation.Y - 4, Math.Max(42, Size.Width + 8), Math.Max(42, Size.Height + 8));
            };
        }
    }
}

