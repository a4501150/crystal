using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using System.Globalization;
using Client.MirNetwork;
using Client.MirUi;

using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class ItemRentalDialog : MirWindowFrame
    {
        private readonly ItemRow[] _itemRows = new ItemRow[3];
        private DateTime _lastRequestTime = CMain.Now;

        public ItemRentalDialog()
        {
            const int w = 420, h = 216;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("装备租赁", "Item Rental");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Toggle();

            var c = ContentBounds;
            var f = FooterBounds;

            var rentedTabButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(86, 22), Text = UiKit.L("已租出", "Rented"), Selected = true, Enabled = false };
            var borrowedTabButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(c.X + 94, c.Y + 4), Size = new Size(86, 22), Text = UiKit.L("已借入", "Borrowed"), Enabled = false };
            _ = (rentedTabButton, borrowedTabButton);

            _ = new MirLabel { Parent = this, Location = new Point(c.X + 8, c.Y + 30), Size = new Size(128, 18), Text = UiKit.L("物品名称", "Item"), ForeColour = UiKit.GoldTitleColour, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), OutLine = true, DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, NotControl = true };
            _ = new MirLabel { Parent = this, Location = new Point(c.X + 138, c.Y + 30), Size = new Size(124, 18), Text = UiKit.L("承租人", "Player"), ForeColour = UiKit.GoldTitleColour, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), OutLine = true, DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, NotControl = true };
            _ = new MirLabel { Parent = this, Location = new Point(c.X + 264, c.Y + 30), Size = new Size(128, 18), Text = UiKit.L("归还时间", "Return Date"), ForeColour = UiKit.GoldTitleColour, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), OutLine = true, DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, NotControl = true };

            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 50),
                Size = new Size(c.Width - 8, c.Height - 54),
                NotControl = true
            };

            var rentItemButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.Right - 96, f.Y + 1), Size = new Size(88, 22), Text = UiKit.L("发起租赁", "Rent Item") };
            rentItemButton.Click += (o, e) => Network.Enqueue(new C.ItemRentalRequest());

            // Item Rows
            for (var i = 0; i < _itemRows.Length; i++)
            {
                _itemRows[i] = new ItemRow
                {
                    Parent = this,
                    Location = new Point(c.X + 8, c.Y + 54 + i * 22),
                    Size = new Size(c.Width - 16, 21)
                };
            }
        }

        public void Toggle()
        {
            Visible = !Visible;

            if (Visible)
                RequestRentedItems();
        }
        
        public void ReceiveRentedItems(List<ItemRentalInformation> rentedItems)
        {
            for (var i = 0; i < _itemRows.Length; i++)
            {
                _itemRows[i].Clear();

                if (i < rentedItems.Count && rentedItems[i] != null)
                    _itemRows[i].Update(rentedItems[i].ItemName,
                        rentedItems[i].RentingPlayerName,
                        rentedItems[i].ItemReturnDate.ToString(CultureInfo.InvariantCulture));
            }
        }

        private void RequestRentedItems()
        {
            if (_lastRequestTime > CMain.Now)
                return;
            
            _lastRequestTime = CMain.Now.AddSeconds(60);
            Network.Enqueue(new ClientPackets.GetRentedItems());
        }

        private sealed class ItemRow : MirControl
        {
            private readonly MirLabel _itemNameLabel, _rentingPlayerLabel, _returnDateLabel;

            public ItemRow()
            {
                _itemNameLabel = new MirLabel
                {
                    Size = new Size(128, 20),
                    Location = new Point(5, 0),
                    DrawFormat = TextFormatFlags.HorizontalCenter,
                    Parent = this,
                    NotControl = true,
                };

                _rentingPlayerLabel = new MirLabel
                {
                    Size = new Size(128, 20),
                    Location = new Point(137, 0),
                    DrawFormat = TextFormatFlags.HorizontalCenter,
                    Parent = this,
                    NotControl = true,
                };

                _returnDateLabel = new MirLabel
                {
                    Size = new Size(128, 20),
                    Location = new Point(264, 0),
                    DrawFormat = TextFormatFlags.HorizontalCenter,
                    Parent = this,
                    NotControl = true,
                };
            }

            public void Clear()
            {
                Visible = false;

                _itemNameLabel.Text = string.Empty;
                _rentingPlayerLabel.Text = string.Empty;
                _returnDateLabel.Text = string.Empty;
            }

            public void Update(string itemName, string rentingPlayerName, string returnDate)
            {
                _itemNameLabel.Text = itemName;
                _rentingPlayerLabel.Text = rentingPlayerName;
                _returnDateLabel.Text = returnDate;

                Visible = true;
            }
        }
    }
}
