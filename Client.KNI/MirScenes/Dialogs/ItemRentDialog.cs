using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class ItemRentDialog : MirImageControl
    {
        private readonly MirLabel _nameLabel, _rentalPriceLabel;
        private readonly MirButton _lockButton, _rentalPriceButton;

        public ItemRentDialog()
        {
            const int w = 248, h = 136;
            Movable = true;
            Sort = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("租赁租金", "Rental Fee"), out _nameLabel, WindowFooterStyle.HeavyBar, showWatermark: false, showHeader: true);
            Location = new Point(Settings.ScreenWidth - w - w / 2, h + h / 2);
            var c = layout.Content;
            var f = layout.Footer;

            UiKitSkin.CreateCloseButton(this, w, CancelItemRental);

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 6), Size = new Size(c.Width - 12, c.Height - 12), NotControl = true };

            _rentalPriceButton = UiKitSkin.CreateButton(this, new Point(c.X + 12, c.Y + 14), new Size(68, 22), UiKitSkin.L("设定租金", "Fee"), MirButtonVariant.Standard, OpenFeePrompt);
            _rentalPriceButton.Sound = SoundList.Gold;

            _rentalPriceLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(c.X + 86, c.Y + 14),
                Size = new Size(c.Width - 98, 22),
                ForeColour = UiKitSkin.GoldValueColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
            };
            _rentalPriceLabel.Click += (o, e) =>
            {
                if (e is MouseEventArgs clickEventArgs && clickEventArgs.Button == MouseButtons.Left)
                    OpenFeePrompt();
            };

            _lockButton = UiKitSkin.CreateButton(this, new Point(f.X + 8, f.Y + 1), new Size(88, 22), UiKitSkin.L("锁定租金", "Lock Fee"), MirButtonVariant.Accent, () =>
            {
                if (GameScene.User.RentalGoldAmount < 1) return;
                Network.Enqueue(new C.ItemRentalLockFee());
            });
        }

        private void OpenFeePrompt()
        {
            if (GameScene.SelectedCell != null || GameScene.Gold <= 0) return;

            var amountBox = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RentalFee), 116, GameScene.Gold);
            amountBox.OKButton.Click += (c, a) =>
            {
                if (amountBox.Amount <= 0) return;
                GameScene.User.RentalGoldAmount += amountBox.Amount;
                Network.Enqueue(new C.ItemRentalFee { Amount = GameScene.User.RentalGoldAmount });
                RefreshInterface();
            };
            amountBox.Show();
            GameScene.PickedUpGold = false;
        }

        public void RefreshInterface()
        {
            _nameLabel.Text = GameScene.User.Name;
            _rentalPriceLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.RentalFeeGoldAmount), GameScene.User.RentalGoldAmount);

            GameScene.Scene.GuestItemRentingDialog.RefreshInterface();
            GameScene.Scene.GuestItemRentDialog.RefreshInterface();

            Redraw();
        }

        public void OpenItemRentDialog()
        {
            GameScene.Scene.InventoryDialog.Show();

            Show();
            RefreshInterface();
            GameScene.Scene.GuestItemRentingDialog.Show();
        }

        public void Reset()
        {
            GameScene.User.RentalGoldAmount = 0;
            GameScene.Scene.GuestItemRentDialog.Reset();

            RefreshInterface();
            Unlock();
            Hide();
        }

        public void Lock()
        {
            _lockButton.UiKitActive = true;
            _lockButton.Text = UiKitSkin.L("已锁定", "Locked");
            _lockButton.Enabled = false;
            _rentalPriceButton.Enabled = false;

            RefreshInterface();
        }

        private void Unlock()
        {
            _lockButton.UiKitActive = false;
            _lockButton.Text = UiKitSkin.L("锁定租金", "Lock Fee");
            _lockButton.Enabled = true;
            _rentalPriceButton.Enabled = true;
        }

        private static void CancelItemRental()
        {
            Network.Enqueue(new C.CancelItemRental());
        }
    }

    public sealed class GuestItemRentDialog : MirImageControl
    {
        public string GuestName => _guestName;

        private readonly MirLabel _nameLabel, _rentalPriceLabel;
        private readonly MirButton _lockButton, _rentalPriceButton;
        private string _guestName;
        private uint _guestGold;

        public GuestItemRentDialog()
        {
            const int w = 248, h = 136;
            Movable = true;
            Sort = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("对方租金", "Guest Fee"), out _nameLabel, WindowFooterStyle.HeavyBarClean, showWatermark: false, showHeader: true);
            Location = new Point(Settings.ScreenWidth - w - w / 2, h + h / 2);
            var c = layout.Content;
            var f = layout.Footer;

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 6), Size = new Size(c.Width - 12, c.Height - 12), NotControl = true };

            _rentalPriceButton = UiKitSkin.CreateButton(this, new Point(c.X + 12, c.Y + 14), new Size(68, 22), UiKitSkin.L("租金", "Fee"), MirButtonVariant.Slim);
            _rentalPriceButton.Enabled = false;

            _rentalPriceLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(c.X + 86, c.Y + 14),
                Size = new Size(c.Width - 98, 22),
                ForeColour = UiKitSkin.GoldValueColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                NotControl = true,
            };

            _lockButton = UiKitSkin.CreateButton(this, new Point(f.X + 8, f.Y + 1), new Size(88, 22), UiKitSkin.L("等待锁定", "Unlocked"), MirButtonVariant.Slim);
            _lockButton.Enabled = false;
        }

        public void RefreshInterface()
        {
            _nameLabel.Text = _guestName;
            _rentalPriceLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.RentalFeeGoldAmount), _guestGold);

            Redraw();
        }

        public void SetGuestName(string name)
        {
            _guestName = name;
        }

        public void SetGuestFee(uint amount)
        {
            _guestGold = amount;
        }

        public void Reset()
        {
            Unlock();
            _guestName = string.Empty;
            _guestGold = 0;

            Hide();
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
            _lockButton.Text = UiKitSkin.L("等待锁定", "Unlocked");
        }
    }
}
