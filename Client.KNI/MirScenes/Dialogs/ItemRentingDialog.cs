using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;

using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class ItemRentingDialog : MirImageControl
    {
        public static UserItem RentalItem;

        public readonly MirItemCell ItemCell;
        public uint RentalPeriod;

        private readonly MirLabel _nameLabel, _rentalPeriodLabel;
        private readonly MirButton _lockButton, _setRentalPeriodButton, _confirmButton;

        public ItemRentingDialog()
        {
            const int w = 264, h = 148;
            Movable = true;
            Sort = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("出租装备", "Rent Item"), out _nameLabel, WindowFooterStyle.HeavyBar, showWatermark: false, showHeader: true);
            Location = new Point(Settings.ScreenWidth - w - w / 2, h * 2 + 24);
            var c = layout.Content;
            var f = layout.Footer;

            UiKitSkin.CreateCloseButton(this, w, CancelItemRental);

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 6), Size = new Size(c.Width - 12, c.Height - 12), NotControl = true };

            ItemCell = new MirItemCell
            {
                BorderColour = Color.Lime,
                GridType = MirGridType.Renting,
                Library = Libraries.Items,
                Parent = this,
                Location = new Point(c.X + 14, c.Y + 14),
                Size = new Size(38, 34),
                ItemSlot = 0,
            };

            _rentalPeriodLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(c.X + 60, c.Y + 20),
                Size = new Size(c.Width - 72, 22),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                NotControl = true,
            };

            _lockButton = UiKitSkin.CreateButton(this, new Point(f.X + 4, f.Y + 1), new Size(64, 22), UiKitSkin.L("锁定", "Lock"), MirButtonVariant.Slim, () =>
            {
                if (RentalPeriod < 1 || RentalPeriod > 30) return;
                Network.Enqueue(new C.ItemRentalLockItem());
            });

            _setRentalPeriodButton = UiKitSkin.CreateButton(this, new Point(f.X + 72, f.Y + 1), new Size(88, 22), UiKitSkin.L("设置天数", "Period"), MirButtonVariant.Standard, InputRentalPeroid);

            _confirmButton = UiKitSkin.CreateButton(this, new Point(f.Right - 72, f.Y + 1), new Size(68, 22), UiKitSkin.L("确认", "Confirm"), MirButtonVariant.Accent, () =>
            {
                Network.Enqueue(new C.ConfirmItemRental());
            });
            _confirmButton.Enabled = false;
        }

        private static void CancelItemRental()
        {
            Network.Enqueue(new C.CancelItemRental());
        }

        public void EnableConfirmButton()
        {
            _confirmButton.Enabled = true;
        }

        public void InputRentalPeroid()
        {
            if (RentalItem == null) return;
            var inputBox = new MirInputBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.RentItemDurationQuestion), RentalItem.FriendlyName, GameScene.Scene.GuestItemRentDialog.GuestName));

            inputBox.OKButton.Click += (o1, e1) =>
            {
                if (!uint.TryParse(inputBox.InputTextBox.Text, out RentalPeriod))
                    return;

                if (RentalPeriod < 1 || RentalPeriod > 30)
                    return;

                RefreshInterface();
                inputBox.Dispose();

                Network.Enqueue(new C.ItemRentalPeriod { Days = RentalPeriod });
            };

            inputBox.Show();
        }

        public void RefreshInterface()
        {
            _nameLabel.Text = GameScene.User.Name;
            _rentalPeriodLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.RentalPeriodDays), RentalPeriod);

            GameScene.Scene.GuestItemRentDialog.RefreshInterface();
            GameScene.Scene.GuestItemRentingDialog.RefreshInterface();

            Redraw();
        }

        public void OpenItemRentalDialog()
        {
            GameScene.Scene.InventoryDialog.Show();

            Show();
            RefreshInterface();
            GameScene.Scene.GuestItemRentDialog.Show();
        }

        public void Reset()
        {
            RentalItem = null;
            RentalPeriod = 0;
            _confirmButton.Enabled = false;
            GameScene.User.RentalGoldAmount = 0;

            GameScene.Scene.GuestItemRentingDialog.Reset();

            Unlock();
            RefreshInterface();
            Hide();
        }

        public void Lock()
        {
            _lockButton.UiKitActive = true;
            _lockButton.Text = UiKitSkin.L("已锁", "Locked");
            _lockButton.Enabled = false;
            _setRentalPeriodButton.Enabled = false;

            RefreshInterface();
        }

        private void Unlock()
        {
            _lockButton.UiKitActive = false;
            _lockButton.Text = UiKitSkin.L("锁定", "Lock");
            _lockButton.Enabled = true;
            _setRentalPeriodButton.Enabled = true;
        }
    }

    public sealed class GuestItemRentingDialog : MirImageControl
    {
        public static UserItem GuestLoanItem;

        public uint GuestRentalPeriod;

        private readonly MirLabel _nameLabel, _rentalPeriodLabel;
        private readonly MirButton _lockButton, _setRentalPeriodButton, _confirmButton;
        private string _guestName;

        private MirItemCell _guestItemCell;

        public GuestItemRentingDialog()
        {
            const int w = 264, h = 148;
            Movable = true;
            Sort = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("对方装备", "Guest Item"), out _nameLabel, WindowFooterStyle.HeavyBarClean, showWatermark: false, showHeader: true);
            Location = new Point(Settings.ScreenWidth - w - w / 2, h * 2 + 24);
            var c = layout.Content;
            var f = layout.Footer;

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 6), Size = new Size(c.Width - 12, c.Height - 12), NotControl = true };

            _guestItemCell = new MirItemCell
            {
                BorderColour = Color.Lime,
                GridType = MirGridType.GuestRenting,
                Library = Libraries.Items,
                Parent = this,
                Location = new Point(c.X + 14, c.Y + 14),
                Size = new Size(38, 34),
                ItemSlot = 0,
            };

            _rentalPeriodLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(c.X + 60, c.Y + 20),
                Size = new Size(c.Width - 72, 22),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                NotControl = true,
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RentalPeriodZeroDays)
            };

            _lockButton = UiKitSkin.CreateButton(this, new Point(f.X + 4, f.Y + 1), new Size(76, 22), UiKitSkin.L("未锁定", "Unlocked"), MirButtonVariant.Slim);
            _lockButton.Enabled = false;

            _setRentalPeriodButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            _confirmButton = new MirButton { Parent = this, Visible = false, NotControl = true };
        }

        public void RefreshInterface()
        {
            _nameLabel.Text = _guestName;
            _rentalPeriodLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.RentalPeriodDays), GuestRentalPeriod);

            if (GuestLoanItem != null)
                GameScene.Bind(GuestLoanItem);

            Redraw();
        }

        public void Reset()
        {
            Unlock();
            GuestLoanItem = null;
            _guestName = string.Empty;

            Hide();
        }

        public void SetGuestName(string name)
        {
            _guestName = name;
        }

        public void Lock()
        {
            _lockButton.UiKitActive = true;
            _lockButton.Text = UiKitSkin.L("已锁定", "Locked");
            RefreshInterface();
        }

        private void Unlock()
        {
            _lockButton.UiKitActive = false;
            _lockButton.Text = UiKitSkin.L("未锁定", "Unlocked");
        }
    }
}
