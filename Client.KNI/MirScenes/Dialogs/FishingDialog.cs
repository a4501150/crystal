using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class FishingDialog : MirWindowFrame
    {
        public MirLabel TitleLabel;
        public MirSkinButton CloseButton;
        public MirItemCell[] Grid;

        public MirControl FishingRod;

        public FishingDialog()
        {
            const int w = 232, h = 308;
            FooterStyle = WindowFooterStyle.Slim;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("钓具装备", "Fishing Gear");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            BeforeDraw += FishingDialog_BeforeDraw;

            TitleLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 6, c.Y + 6),
                Size = new Size(c.Width - 12, 166),
                NotControl = true
            };

            FishingRod = new MirControl
            {
                Parent = this,
                Location = new Point(c.X + 8, c.Y + 8),
                Size = new Size(c.Width - 16, 160),
                NotControl = true,
            };
            FishingRod.BeforeDraw += FishingRod_BeforeDraw;

            int trayY = c.Y + 178;
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 6, trayY),
                Size = new Size(c.Width - 12, 82),
                NotControl = true
            };

            Grid = new MirItemCell[Enum.GetNames(typeof(FishingSlot)).Length];

            Grid[(int)FishingSlot.Hook] = new MirItemCell
            {
                ItemSlot = (int)FishingSlot.Hook,
                GridType = MirGridType.Fishing,
                Parent = this,
                Size = new Size(38, 34),
                Location = new Point(c.X + 16, trayY + 6),
            };
            Grid[(int)FishingSlot.Float] = new MirItemCell
            {
                ItemSlot = (int)FishingSlot.Float,
                GridType = MirGridType.Fishing,
                Parent = this,
                Size = new Size(38, 34),
                Location = new Point(c.X + 16, trayY + 44),
            };
            Grid[(int)FishingSlot.Bait] = new MirItemCell
            {
                ItemSlot = (int)FishingSlot.Bait,
                GridType = MirGridType.Fishing,
                Parent = this,
                Size = new Size(38, 34),
                Location = new Point(c.X + 60, trayY + 44),
            };
            Grid[(int)FishingSlot.Finder] = new MirItemCell
            {
                ItemSlot = (int)FishingSlot.Finder,
                GridType = MirGridType.Fishing,
                Parent = this,
                Size = new Size(38, 34),
                Location = new Point(c.X + 104, trayY + 44),
            };
            Grid[(int)FishingSlot.Reel] = new MirItemCell
            {
                ItemSlot = (int)FishingSlot.Reel,
                GridType = MirGridType.Fishing,
                Parent = this,
                Size = new Size(38, 34),
                Location = new Point(c.X + 148, trayY + 44),
            };
        }

        void FishingDialog_BeforeDraw(object sender, EventArgs e)
        {
            UserItem item = MapObject.User.Equipment[(int)EquipmentSlot.Weapon];

            if (MapObject.User.HasFishingRod && item != null)
            {
                Title = item.FriendlyName;
                TitleLabel.Text = item.FriendlyName;
            }
        }

        void FishingRod_BeforeDraw(object sender, EventArgs e)
        {
            int FishingImage = 0;
            if (MapObject.User.HasFishingRod)
            {
                UserItem rod = MapObject.User.Equipment[(int)EquipmentSlot.Weapon];

                if (GameScene.User.Weapon == 49)
                    FishingImage = 1333;
                else if (GameScene.User.Weapon == 50)
                    FishingImage = 1335;

                if (rod != null && rod.Slots.Length >= 5 && rod.Slots[(int)FishingSlot.Hook] != null)
                {
                    FishingImage++;
                }
            }

            if (FishingImage > 0)
                Libraries.StateItems.Draw(FishingImage, new Point(FishingRod.DisplayLocation.X + 24, FishingRod.DisplayLocation.Y + 12), Color.White, false);
        }

        public override void Show()
        {
            if (Visible) return;

            if (!GameScene.User.HasFishingRod)
            {
                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NoFishingRod), MirMessageBoxButtons.OK);
                messageBox.Show();
                return;
            }

            Visible = true;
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
    public sealed class FishingStatusDialog : MirWindowFrame
    {
        public MirImageControl TitleLabel, AutoCastBox, ESCTick, ESCExit, FishDisableButton;
        public MirControl ChanceBar, ProgressBar;
        public MirLabel ChanceLabel;
        public MirSkinButton CloseButton, AutoCastButton, FishButton, ESCExitButton;

        public int ChancePercent = 0, ProgressPercent = 0;

        private bool _canAutoCast = false;
        private bool _autoCast = false;
        public bool bEscExit = false;

        private MirSkinProgressBar _chanceProgress, _castProgress;
        private MirSkinCheckBox _escCheckBox;

        public FishingStatusDialog()
        {
            const int w = 268, h = 158;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = false;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("垂钓进度", "Fishing");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, 300);
            CloseClicked += (o, e) => Cancel();

            var c = ContentBounds;
            var f = FooterBounds;
            BeforeDraw += FishingStatusDialog_BeforeDraw;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            _escCheckBox = new MirSkinCheckBox { Parent = this, Location = new Point(c.X + 10, c.Y + 6), Size = new Size(c.Width - 20, 18), Text = UiKit.L("按 ESC 结束垂钓", "ESC to Exit Fishing"), Checked = false };
            _escCheckBox.CheckedChanged += (o, e) =>
            {
                bEscExit = _escCheckBox.Checked;
                ESCTick.Visible = bEscExit;
            };

            _chanceProgress = new MirSkinProgressBar
            {
                Parent = this,
                Location = new Point(c.X + 10, c.Y + 30),
                Size = new Size(c.Width - 20, 18),
                Tone = MirProgressTone.Gold,
                Ratio = 0f,
                LabelText = "0%"
            };

            _castProgress = new MirSkinProgressBar
            {
                Parent = this,
                Location = new Point(c.X + 10, c.Y + 54),
                Size = new Size(c.Width - 20, 14),
                Tone = MirProgressTone.Xp,
                Style = MirProgressStyle.Slim,
                Ratio = 0f,
                LabelText = ""
            };

            ChanceBar = new MirControl { Parent = this, Visible = false, NotControl = true };
            ProgressBar = new MirControl { Parent = this, Visible = false, NotControl = true };
            ChanceLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };

            FishDisableButton = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            AutoCastBox = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            ESCTick = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            ESCExit = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            ESCExitButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            FishButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 8, f.Y + 1), Size = new Size(104, 22), Text = UiKit.L("拉杆起鱼", "Catch Fish"), Visible = false };
            FishButton.Click += (o, e) => Network.Enqueue(new C.FishingCast { CastOut = false });

            AutoCastButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.Right - 112, f.Y + 1), Size = new Size(104, 22), Text = UiKit.L("自动抛竿", "Auto Cast") };
            AutoCastButton.Click += (o, e) =>
            {
                if (_canAutoCast)
                {
                    _autoCast = !_autoCast;
                    AutoCastButton.Active = _autoCast;
                    Network.Enqueue(new C.FishingChangeAutocast { AutoCast = _autoCast });
                }
            };
        }

        void FishingStatusDialog_BeforeDraw(object sender, EventArgs e)
        {
            if (_chanceProgress != null)
            {
                _chanceProgress.Ratio = Math.Clamp(ChancePercent / 100f, 0f, 1f);
                _chanceProgress.LabelText = !string.IsNullOrEmpty(ChanceLabel.Text)
                    ? ChanceLabel.Text
                    : UiKit.L($"上钩概率 {ChancePercent}%", $"Chance {ChancePercent}%");
            }
            if (_castProgress != null)
            {
                _castProgress.Ratio = Math.Clamp(ProgressPercent / 100f, 0f, 1f);
            }

            if (MapObject.User.HasFishingRod)
            {
                UserItem rod = MapObject.User.Equipment[(int)EquipmentSlot.Weapon];

                if (rod == null || rod.Slots.Length < 5 || rod.Slots[(int)FishingSlot.Reel] == null)
                {
                    _canAutoCast = false;
                    AutoCastButton.Visible = false;
                }
                else
                {
                    _canAutoCast = true;
                    AutoCastButton.Visible = true;
                    AutoCastButton.Active = _autoCast;
                }
            }

            if (_autoCast && !_canAutoCast)
            {
                _autoCast = false;
                AutoCastButton.Active = false;
                Network.Enqueue(new C.FishingChangeAutocast { AutoCast = _autoCast });
            }
        }

        public void Cancel()
        {
            if (Visible)
                Network.Enqueue(new C.FishingCast { CastOut = false });
            Hide();
        }
    }
}
