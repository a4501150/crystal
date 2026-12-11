using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class MountDialog : MirWindowFrame
    {
        public MirLabel MountName, MountLoyalty;
        public MirSkinButton CloseButton, MountButton, HelpButton;
        private MirAnimatedControl MountImage;
        public MirItemCell[] Grid;

        public int StartIndex = 0;
        private Rectangle _contentRect;

        public MountDialog()
        {
            const int w = 316, h = 394;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("坐骑装备", "Mount");
            Size = new Size(w, h);
            Location = new Point(10, 30);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;
            _contentRect = c;
            BeforeDraw += MountDialog_BeforeDraw;

            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            MountName = new MirLabel
            {
                Location = new Point(c.X + 8, c.Y + 4),
                Size = new Size(c.Width - 16, 18),
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                ForeColour = UiKit.GoldTitleColour,
                OutLine = true,
                Parent = this,
                NotControl = true,
            };
            MountLoyalty = new MirLabel
            {
                Location = new Point(c.X + 8, c.Y + 22),
                Size = new Size(c.Width - 16, 16),
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
                ForeColour = UiKit.MutedLabelColour,
                OutLine = true,
                Parent = this,
                NotControl = true,
            };

            // Spotlight stage for mount animation
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 8, c.Y + 42),
                Size = new Size(c.Width - 16, 212),
                NotControl = true
            };

            MountImage = new MirAnimatedControl
            {
                Animated = false,
                AnimationCount = 16,
                AnimationDelay = 100,
                Index = 0,
                Library = Libraries.Prguse,
                Loop = true,
                Location = new Point(c.X + 18, c.Y + 62),
                Parent = this,
                NotControl = true,
                UseOffSet = true
            };

            // Equipment tray inset
            int trayY = c.Y + 260;
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 8, trayY),
                Size = new Size(c.Width - 16, 52),
                NotControl = true
            };

            Grid = new MirItemCell[Enum.GetNames(typeof(MountSlot)).Length];
            for (int i = 0; i < Grid.Length; i++)
            {
                Grid[i] = new MirItemCell
                {
                    ItemSlot = i,
                    GridType = MirGridType.Mount,
                    Parent = this,
                    Size = new Size(38, 34),
                    Location = new Point(c.X + 20 + i * 54, trayY + 9),
                };
            }

            HelpButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 8, f.Y + 1), Size = new Size(76, 22), Text = UiKit.L("坐骑说明", "Help") };
            HelpButton.Click += (o, e) => GameScene.Scene.HelpDialog.DisplayPage(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Mounts));

            MountButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.Right - 104, f.Y + 1), Size = new Size(96, 22), Text = UiKit.L("骑乘 / 下马", "Ride") };
            MountButton.Click += (o, e) =>
            {
                if (CanRide())
                {
                    Ride();
                }
            };
        }

        void MountDialog_BeforeDraw(object sender, EventArgs e)
        {
            RefreshDialog();
        }

        public void RefreshDialog()
        {
            SwitchType();
            DrawMountAnimation();
        }

        private void SwitchType()
        {
            UserItem MountItem = GameScene.User.Equipment[(int)EquipmentSlot.Mount];
            UserItem[] MountSlots = null;

            if (MountItem != null)
            {
                MountSlots = MountItem.Slots;
            }

            if (MountSlots == null) return;

            var c = _contentRect;
            int trayY = c.Y + 269;

            switch (MountSlots.Length)
            {
                case 4:
                    StartIndex = 1170;
                    MountImage.Location = new Point(c.X + 112, c.Y + 216);
                    Grid[(int)MountSlot.Mask].Visible = false;
                    for (int i = 0; i < 4; i++)
                        Grid[i].Location = new Point(c.X + 36 + i * 60, trayY);
                    break;
                case 5:
                    StartIndex = 1330;
                    MountImage.Location = new Point(c.X + 14, c.Y + 56);
                    Grid[(int)MountSlot.Mask].Visible = true;
                    for (int i = 0; i < 5; i++)
                        Grid[i].Location = new Point(c.X + 18 + i * 54, trayY);
                    break;
            }
        }

        private void DrawMountAnimation()
        {
            if (GameScene.User.MountType < 0)
            {
                MountImage.Index = 0;
                MountImage.Animated = false;
            }
            else
            {
                MountImage.Index = StartIndex + (GameScene.User.MountType * 20);
                MountImage.Animated = true;

                UserItem item = MapObject.User.Equipment[(int)EquipmentSlot.Mount];

                if (item != null)
                {
                    MountName.Text = item.FriendlyName;
                    MountLoyalty.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.LoyaltyProgress), item.CurrentDura, item.MaxDura);
                }
            }

        }

        public bool CanRide()
        {
            if (GameScene.User.MountType < 0 || GameScene.User.MountTime + 500 > CMain.Time) return false;
            if (GameScene.User.CurrentAction != MirAction.Standing && GameScene.User.CurrentAction != MirAction.MountStanding) return false;

            return true;
        }

        public void Ride()
        {
            Network.Enqueue(new C.Chat { Message = "@ride" });
        }

        public override void Show()
        {
            if (Visible) return;
            if (GameScene.User.MountType < 0)
            {
                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NoMount), MirMessageBoxButtons.OK);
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
}
