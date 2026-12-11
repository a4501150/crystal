using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;
using Font = System.Drawing.Font;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// Trust Merchant Auction &amp; Consignment Market (<c>486x530</c> <see cref="MirWindowFrame"/>
    /// matching <c>BuildMarketDialogBlueprint</c> 1:1): top 3-tab bar (Global Market / My
    /// Consignments / Collect Proceeds, or Game Shop mode with 元宝), search + category/sort
    /// chips, 6-row highlight-card listing table, inline consign drawer, and pagination/gold bar.
    /// </summary>
    public sealed class TrustMerchantDialog : MirWindowFrame
    {
        public static bool UserMode = false;
        public static MarketPanelType MarketType;

        public uint Amount = 0,
            MinConsignAmount = Globals.MinConsignment, MaxConsignAmount = Globals.MaxConsignment,
            MinBidAmount = Globals.MinStartingBid, MaxBidAmount = Globals.MaxStartingBid;

        public static long SearchTime, MarketTime;

        public MirTextBox SearchTextBox => _searchInput.InnerTextBox;
        public MirTextBox PriceTextBox => _priceInput.InnerTextBox;
        public MirSkinButton FindButton, RefreshButton, MailButton, BuyButton, SellNowButton, CollectSoldButton, CloseButton, NextButton, BackButton;
        public MirImageControl TitleLabel;
        public MirLabel ItemLabel, PriceLabel, SellerLabel, PageLabel;
        public MirLabel DateLabel, ExpireLabel;
        public MirLabel NameLabel, TotalPriceLabel, SplitPriceLabel;
        public MirLabel HelpLabel;
        public MirLabel TitleSalePriceLabel, TitleSellLabel, TitleItemLabel, TitlePriceLabel, TitleExpiryLabel;

        public MirItemCell ItemCell, tempCell;
        public static UserItem SellItemSlot;
        public MirSkinButton SellItemButton;

        public List<ClientAuction> Listings = new List<ClientAuction>();
        public List<ClientAuction> GameShopListings = new List<ClientAuction>();

        public int Page, PageCount;
        public static AuctionRow Selected;
        public AuctionRow[] Rows = new AuctionRow[6];

        public MirSkinButton UpButton, DownButton, PositionBar;
        public MirSkinButton MarketButton, ConsignmentButton, AuctionButton, GameShopButton;

        private MarketPriceFilter PriceFilter = MarketPriceFilter.Normal;

        private readonly MirSkinTabBar _tabBar;
        private readonly MirSkinInput _searchInput;
        private readonly MirSkinButton _categoryBtn;
        private readonly MirSkinButton _sortBtn;
        private readonly MirSectionHeader _listHeader;
        private readonly MirInsetBox _listBox;
        private readonly MirSkinScrollBar _listScroll;
        private readonly MirInsetBox _consignPanel;
        private readonly MirSkinInput _priceInput;
        private readonly MirSkinButton _consignModeToggleBtn;
        private readonly MirSkinButton _consignFooterBtn;
        private readonly MirStatBadge _goldBadge;
        private readonly MirStatBadge _creditBadge;
        private MirLabel TotalGold;

        private int _categoryIndex;
        private bool _consignDrawerOpen;
        private bool _previewMode;
        private int _previewTotalCount;

        private static readonly (string Zh, string En, ItemType Type)[] Categories =
        {
            ("全部 ▾", "All ▾", ItemType.Nothing),
            ("武器 ▾", "Weapon ▾", ItemType.Weapon),
            ("防具 ▾", "Armour ▾", ItemType.Armour),
            ("首饰 ▾", "Jewelry ▾", ItemType.Ring),
            ("技能书 ▾", "Books ▾", ItemType.Book),
            ("消耗品 ▾", "Potions ▾", ItemType.Potion),
            ("矿石 ▾", "Ores ▾", ItemType.Ore),
        };

        private readonly string consignmentText = string.Format(
            GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConsignmentRules),
            Globals.ConsignmentCost,
            Globals.ConsignmentLength,
            Globals.MinConsignment,
            Globals.MaxConsignment
        );
        private readonly string auctionText = string.Format(
            GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AuctionRules),
            Globals.AuctionCost,
            Globals.MaxStartingBid,
            Globals.ConsignmentLength
        );

        private readonly NumberFormatInfo nfi = new NumberFormatInfo
        {
            NumberGroupSeparator = ",",
            NumberGroupSizes = new[] { 3 },
            NumberDecimalDigits = 0
        };

        public TrustMerchantDialog()
        {
            const int w = 486, h = 530;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Visible = false;
            Title = UiKit.L("玛法寄售行 · 全服拍卖", "Trust Merchant · Global Market");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            // Hidden legacy compatibility proxies
            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            MarketButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            ConsignmentButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            AuctionButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            GameShopButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            UpButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            DownButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            PositionBar = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            RefreshButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            MailButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            SellNowButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            CollectSoldButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            ItemLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            PriceLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            SellerLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            DateLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            ExpireLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            NameLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            TotalPriceLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            SplitPriceLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            TitleSalePriceLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            TitleSellLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            TitleItemLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            TitlePriceLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            TitleExpiryLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            TotalGold = new MirLabel { Parent = this, Visible = false, NotControl = true };

            // Top Tab Bar (1:1 BuildMarketDialogBlueprint)
            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            _tabBar.SetTabs(
                UiKit.L("全服竞拍", "Global Market"),
                UiKit.L("我的寄售 (0)", "My Listings"),
                UiKit.L("领取货款", "Collect Proceeds"));
            _tabBar.SelectedIndex = 0;
            _tabBar.SelectedChanged += (o, idx) =>
            {
                if (_previewMode || MarketType == MarketPanelType.GameShop) return;
                if (idx == 0)
                {
                    SetConsignDrawer(false);
                    TMerchantDialog(MarketPanelType.Market);
                }
                else if (idx == 1)
                {
                    SetConsignDrawer(true);
                    TMerchantDialog(MarketPanelType.Consign);
                }
                else if (idx == 2)
                {
                    SetConsignDrawer(false);
                    if (CMain.Time >= MarketTime)
                    {
                        MarketTime = CMain.Time + 2000;
                        Network.Enqueue(new C.MarketGetBack { Mode = MarketCollectionMode.Sold, AuctionID = 0 });
                    }
                    TMerchantDialog(MarketPanelType.Consign);
                }
            };

            // Search + Category + Sort + Search Button (1:1 BuildMarketDialogBlueprint)
            _searchInput = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 33),
                Size = new Size(228, 24),
                Placeholder = UiKit.L("搜索极品装备、技能书、矿石...", "Search gear, books, ores..."),
                MaxLength = 24,
            };
            _searchInput.KeyPress += SearchTextBox_KeyPress;
            _searchInput.KeyUp += SearchTextBox_KeyUp;
            _searchInput.KeyDown += SearchTextBox_KeyDown;

            _categoryBtn = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(c.X + 238, c.Y + 35),
                Size = new Size(58, 20),
                Text = UiKit.L(Categories[0].Zh, Categories[0].En),
            };
            _categoryBtn.Click += (o, e) =>
            {
                if (_previewMode) return;
                _categoryIndex = (_categoryIndex + 1) % Categories.Length;
                var cat = Categories[_categoryIndex];
                _categoryBtn.Text = UiKit.L(cat.Zh, cat.En);
                ExecuteSearch();
            };

            _sortBtn = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(c.X + 300, c.Y + 35),
                Size = new Size(68, 20),
                Text = UiKit.L("默认排序", "Sort"),
            };
            _sortBtn.Click += (o, e) => { if (!_previewMode) CyclePriceFilter(); };

            FindButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(c.Right - 72, c.Y + 33),
                Size = new Size(68, 24),
                Text = UiKit.L("搜 索", "Search"),
            };
            FindButton.Click += (o, e) => { if (!_previewMode) ExecuteSearch(); };

            // Section Header & 6-Row Listing Table (1:1 BuildMarketDialogBlueprint)
            int ly = c.Y + 63;
            _listHeader = new MirSectionHeader
            {
                Parent = this,
                Location = new Point(c.X + 4, ly),
                Size = new Size(c.Width - 8, 22),
                Text = UiKit.L("物品名称                  卖家             一口价", "Item                      Seller           Price"),
            };

            const int listH = 266;
            _listBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, ly + 26),
                Size = new Size(c.Width - 22, listH),
                NotControl = true,
            };
            _listScroll = new MirSkinScrollBar
            {
                Parent = this,
                Location = new Point(c.Right - 16, ly + 26),
                Size = new Size(12, listH),
                Maximum = 0,
                Value = 0,
            };
            _listScroll.ValueChanged += (o, val) =>
            {
                if (_previewMode) return;
                Page = val;
                UpdateInterface();
            };

            for (int i = 0; i < Rows.Length; i++)
            {
                Rows[i] = new AuctionRow
                {
                    Location = new Point(6, 6 + i * 42),
                    Size = new Size(_listBox.Size.Width - 12, 39),
                    Parent = _listBox,
                    Visible = false,
                };
                Rows[i].Click += (o, e) =>
                {
                    Selected = (AuctionRow)o;
                    UpdateInterface();
                };
            }

            // Inline Consign / Auction Listing Drawer (overlays _listBox cleanly when selling)
            _consignPanel = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, ly + 26),
                Size = new Size(c.Width - 8, listH),
                NotControl = true,
                Visible = false,
            };
            _ = new MirLabel
            {
                Parent = _consignPanel, AutoSize = false, Location = new Point(14, 14), Size = new Size(180, 18),
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold), ForeColour = UiKit.GoldTitleColour,
                OutLine = true, NotControl = true,
                Text = UiKit.L("放入寄售 / 竞拍物品：", "Drop Item to Consign:"),
            };
            ItemCell = new MirItemCell
            {
                GridType = MirGridType.TrustMerchant,
                Library = Libraries.Items,
                Parent = _consignPanel,
                Location = new Point(16, 40),
                Size = new Size(44, 38),
                ItemSlot = 0,
            };
            ItemCell.Click += (o, e) => ItemCell_Click();

            _ = new MirLabel
            {
                Parent = _consignPanel, AutoSize = false, Location = new Point(74, 40), Size = new Size(120, 18),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold), ForeColour = UiKit.WarmBodyColour,
                OutLine = true, NotControl = true,
                Text = UiKit.L("设定价格 (金币)：", "Listing Price (Gold):"),
            };
            _priceInput = new MirSkinInput
            {
                Parent = _consignPanel,
                Location = new Point(74, 58),
                Size = new Size(192, 24),
                Placeholder = UiKit.L("输入寄售价格...", "Enter price..."),
                MaxLength = 15,
            };
            _priceInput.TextChanged += TextBox_TextChanged;
            _priceInput.KeyPress += MirInputBox_KeyPress;

            _consignModeToggleBtn = new MirSkinButton
            {
                Parent = _consignPanel,
                Variant = MirButtonVariant.Slim,
                Location = new Point(276, 59),
                Size = new Size(76, 22),
                Text = UiKit.L("一口价模式", "Fixed Price"),
            };
            _consignModeToggleBtn.Click += (o, e) =>
            {
                MarketType = MarketType == MarketPanelType.Auction ? MarketPanelType.Consign : MarketPanelType.Auction;
                _consignModeToggleBtn.Text = MarketType == MarketPanelType.Auction ? UiKit.L("竞拍起价", "Auction Bid") : UiKit.L("一口价模式", "Fixed Price");
                HelpLabel.Text = MarketType == MarketPanelType.Auction ? auctionText : consignmentText;
                TextBox_TextChanged(this, EventArgs.Empty);
            };

            SellItemButton = new MirSkinButton
            {
                Parent = _consignPanel,
                Variant = MirButtonVariant.Accent,
                Location = new Point(358, 58),
                Size = new Size(80, 24),
                Text = UiKit.L("确认上架", "List Item"),
                Enabled = false,
            };
            SellItemButton.Click += (o, e) =>
            {
                if (SellItemSlot == null) return;
                Network.Enqueue(new C.ConsignItem { UniqueID = SellItemSlot.UniqueID, Price = Amount, Type = MarketType });
                SellItemSlot = null;
                _priceInput.Text = string.Empty;
                SellItemButton.Enabled = false;
                SetConsignDrawer(false);
                TMerchantDialog(MarketType);
            };

            HelpLabel = new MirLabel
            {
                Text = consignmentText,
                Parent = _consignPanel,
                AutoSize = false,
                Size = new Size(_consignPanel.Size.Width - 28, 152),
                Location = new Point(14, 100),
                DrawFormat = TextFormatFlags.WordBreak,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = UiKit.MutedLabelColour,
                OutLine = true,
                NotControl = true,
            };

            // Pagination + Currency Badge Row (1:1 BuildMarketDialogBlueprint)
            int py = ly + 26 + listH + 10;
            BackButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(c.X + 4, py + 2),
                Size = new Size(56, 20),
                Text = UiKit.L("◀ 上页", "◀ Prev"),
            };
            BackButton.Click += (o, e) =>
            {
                if (_previewMode || Page <= 0) return;
                Page--;
                UpdateInterface();
            };

            PageLabel = new MirLabel
            {
                Size = new Size(162, 20),
                Location = new Point(c.X + 66, py + 2),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(204, 204, 212),
                OutLine = true,
                Text = UiKit.L("第 1 / 1 页 (共 0 件在售)", "Page 1 / 1 (0 items)"),
                NotControl = true,
                Parent = this,
            };

            NextButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(c.X + 232, py + 2),
                Size = new Size(56, 20),
                Text = UiKit.L("下页 ▶", "Next ▶"),
            };
            NextButton.Click += (o, e) =>
            {
                if (_previewMode || Page >= Math.Max(0, PageCount - 1)) return;
                if (Page < Math.Max(0, (Listings.Count - 1) / Rows.Length))
                {
                    Page++;
                    UpdateInterface();
                    return;
                }
                Network.Enqueue(new C.MarketPage { Page = Page + 1 });
            };

            _goldBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(c.Right - 154, py + 1),
                Size = new Size(150, 22),
                PrimaryColour = UiKit.GoldValueColour,
                Bold = true,
                Text = "0",
                Visible = true,
            };
            _creditBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Credit,
                Location = new Point(c.Right - 154, py + 1),
                Size = new Size(150, 22),
                PrimaryColour = UiKit.CreditValueColour,
                Bold = true,
                Text = "0",
                Visible = false,
            };

            // Footer (1:1 BuildMarketDialogBlueprint)
            BuyButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Accent,
                Location = new Point(f.X + 4, f.Y + 1),
                Size = new Size(112, 22),
                Text = UiKit.L("立即购买", "Buy Now"),
            };
            BuyButton.Click += (o, e) => HandlePrimaryAction();

            _consignFooterBtn = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.X + 122, f.Y + 1),
                Size = new Size(102, 22),
                Text = UiKit.L("我要寄售", "Consign Item"),
            };
            _consignFooterBtn.Click += (o, e) =>
            {
                if (_previewMode || MarketType == MarketPanelType.GameShop) return;
                SetConsignDrawer(!_consignDrawerOpen);
            };

            var closeBtn = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.Right - 86, f.Y + 1),
                Size = new Size(82, 22),
                Text = UiKit.L("关 闭", "Close"),
            };
            closeBtn.Click += (o, e) => Hide();
        }

        private void SetConsignDrawer(bool open)
        {
            _consignDrawerOpen = open;
            _consignPanel.Visible = open;
            _listBox.Visible = !open;
            _listScroll.Visible = !open;
            _consignFooterBtn.Text = open ? UiKit.L("返回列表", "Back to List") : UiKit.L("我要寄售", "Consign Item");
            if (open)
            {
                if (MarketType != MarketPanelType.Auction) MarketType = MarketPanelType.Consign;
                _priceInput.Text = string.Empty;
                SellItemButton.Enabled = false;
            }
        }

        public void ApplyPreviewData(List<ClientAuction> demoListings, long playerGold, int totalPages, int totalCount)
        {
            _previewMode = true;
            Visible = true;
            Title = "玛法寄售行 · 全服拍卖";
            MarketType = MarketPanelType.Market;
            UserMode = false;
            SetConsignDrawer(false);

            _tabBar.SetTabs("全服竞拍", "我的寄售 (2)", "领取货款");
            _tabBar.SelectedIndex = 0;
            _categoryBtn.Text = "武器 ▾";
            _sortBtn.Text = "价格升序";

            Listings = demoListings ?? new List<ClientAuction>();
            Page = 0;
            PageCount = totalPages;
            _previewTotalCount = totalCount;
            _goldBadge.Visible = true;
            _goldBadge.Text = playerGold.ToString("###,###,##0");
            _creditBadge.Visible = false;

            UpdateInterface();
            if (Rows.Length > 0 && Rows[0].Visible)
            {
                Selected = Rows[0];
                for (int i = 0; i < Rows.Length; i++) Rows[i].Border = i == 0;
            }
            _listScroll.Maximum = 40;
            _listScroll.Value = 0;
            BuyButton.Enabled = true;
        }

        private void ExecuteSearch()
        {
            if (CMain.Time < SearchTime)
            {
                GameScene.Scene?.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SearchAgainAfterSeconds, Math.Ceiling((SearchTime - CMain.Time) / 1000D)), ChatType.System);
                return;
            }
            SearchTime = CMain.Time + Globals.SearchDelay;
            Network.Enqueue(new C.MarketSearch
            {
                Match = SearchTextBox.Text ?? string.Empty,
                Type = Categories[_categoryIndex].Type,
                Usermode = UserMode,
                MarketType = MarketType,
            });
        }

        private void HandlePrimaryAction()
        {
            if (_previewMode || Selected?.Listing == null || CMain.Time < MarketTime) return;

            if (UserMode)
            {
                var listing = Selected.Listing;
                if (listing.Seller == "For Sale" || listing.Seller == "No Bid")
                {
                    string prompt = listing.ItemType == MarketItemType.Auction
                        ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ItemNotSoldConfirmRetrieve, listing.Item.FriendlyName)
                        : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ItemNotSoldGetBack, listing.Item.FriendlyName);
                    MirMessageBox box = new MirMessageBox(prompt, MirMessageBoxButtons.YesNo);
                    box.YesButton.Click += (o1, e2) =>
                    {
                        MarketTime = CMain.Time + 3000;
                        Network.Enqueue(new C.MarketGetBack { AuctionID = listing.AuctionID });
                    };
                    box.Show();
                }
                else
                {
                    MarketTime = CMain.Time + 3000;
                    Network.Enqueue(new C.MarketGetBack { AuctionID = listing.AuctionID });
                }
                return;
            }

            switch (Selected.Listing.ItemType)
            {
                case MarketItemType.Consign:
                case MarketItemType.GameShop:
                    {
                        var listing = Selected.Listing;
                        string cur = MarketType == MarketPanelType.GameShop
                            ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Credits)
                            : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Gold);
                        MirMessageBox box = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConfirmBuyItemWithPrice, listing.Item.FriendlyName, listing.Price, cur), MirMessageBoxButtons.YesNo);
                        box.YesButton.Click += (o1, e2) =>
                        {
                            MarketTime = CMain.Time + 3000;
                            Network.Enqueue(new C.MarketBuy { AuctionID = listing.AuctionID });
                        };
                        box.Show();
                    }
                    break;
                case MarketItemType.Auction:
                    {
                        var listing = Selected.Listing;
                        MirAmountBox bidAmount = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BidAmount), listing.Item.Info.Image, uint.MaxValue, listing.Price + 1, listing.Price + 1);
                        bidAmount.OKButton.Click += (o1, e1) =>
                        {
                            MirMessageBox box = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConfirmBidGoldForItem, bidAmount.Amount, listing.Item.FriendlyName), MirMessageBoxButtons.YesNo);
                            box.YesButton.Click += (o2, e2) =>
                            {
                                MarketTime = CMain.Time + 3000;
                                Network.Enqueue(new C.MarketBuy { AuctionID = listing.AuctionID, BidPrice = bidAmount.Amount });
                            };
                            box.Show();
                        };
                        bidAmount.Show();
                    }
                    break;
            }
        }

        private void CyclePriceFilter()
        {
            PriceFilter = PriceFilter switch
            {
                MarketPriceFilter.Normal => MarketPriceFilter.Low,
                MarketPriceFilter.Low => MarketPriceFilter.High,
                _ => MarketPriceFilter.Normal,
            };
            _sortBtn.Text = PriceFilter switch
            {
                MarketPriceFilter.Low => UiKit.L("价格升序", "Price ↑"),
                MarketPriceFilter.High => UiKit.L("价格降序", "Price ↓"),
                _ => UiKit.L("默认排序", "Sort"),
            };
            UpdateInterface();
        }

        private List<ClientAuction> GetOrderedListings()
        {
            return PriceFilter switch
            {
                MarketPriceFilter.High => Listings.OrderByDescending(x => x?.Price ?? 0).ToList(),
                MarketPriceFilter.Low => Listings.OrderBy(x => x?.Price ?? 0).ToList(),
                _ => Listings,
            };
        }

        public void UpdateInterface()
        {
            var orderedListings = GetOrderedListings();

            int totalPages = Math.Max(1, PageCount);
            int totalItems = _previewMode ? _previewTotalCount : orderedListings.Count;
            PageLabel.Text = UiKit.L($"第 {Page + 1} / {totalPages} 页 (共 {totalItems} 件在售)", $"Page {Page + 1} / {totalPages} ({totalItems} items)");

            bool isGameShop = MarketType == MarketPanelType.GameShop;
            if (!_previewMode)
            {
                string amountText = isGameShop ? GameScene.Credit.ToString("###,###,##0") : GameScene.Gold.ToString("###,###,##0");
                TotalGold.Text = amountText;
                _creditBadge.Visible = isGameShop;
                _creditBadge.Text = amountText;
                _goldBadge.Visible = !isGameShop;
                _goldBadge.Text = amountText;
            }

            _listScroll.Maximum = Math.Max(0, totalPages - 1);
            if (_listScroll.Value != Page) _listScroll.Value = Math.Clamp(Page, 0, _listScroll.Maximum);

            for (int i = 0; i < Rows.Length; i++)
            {
                int idx = i + Page * Rows.Length;
                if (idx >= orderedListings.Count)
                {
                    Rows[i].Clear();
                    if (Rows[i] == Selected) Selected = null;
                }
                else
                {
                    if (Rows[i] == Selected && Selected.Listing != orderedListings[idx])
                    {
                        Selected.Border = false;
                        Selected = null;
                    }
                    Rows[i].Update(orderedListings[idx]);
                }
            }

            for (int i = 0; i < Rows.Length; i++)
                Rows[i].Border = Rows[i] == Selected;

            BuyButton.Enabled = Selected != null;
        }

        private void SearchTextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter)
            {
                e.Handled = true;
                ExecuteSearch();
                if (Program.Form != null) Program.Form.ActiveControl = null;
            }
            else if (e.KeyChar == (char)Keys.Escape)
            {
                e.Handled = true;
            }
        }

        private void SearchTextBox_KeyUp(object sender, KeyEventArgs e)
        {
            CMain.Shift = e.Shift; CMain.Alt = e.Alt; CMain.Ctrl = e.Control;
            if ((e.KeyCode >= Keys.F1 && e.KeyCode <= Keys.F12) || e.KeyCode == Keys.Tab || e.KeyCode == Keys.Escape)
                CMain.CMain_KeyUp(sender, e);
        }

        private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            CMain.Shift = e.Shift; CMain.Alt = e.Alt; CMain.Ctrl = e.Control;
            if ((e.KeyCode >= Keys.F1 && e.KeyCode <= Keys.F12) || e.KeyCode == Keys.Tab || e.KeyCode == Keys.Escape)
                CMain.CMain_KeyDown(sender, e);
        }

        public void TMerchantDialog(MarketPanelType type)
        {
            MarketType = type;
            switch (type)
            {
                case MarketPanelType.Market:
                    Title = UiKit.L("玛法寄售行 · 全服拍卖", "Trust Merchant · Global Market");
                    BuyButton.Text = UiKit.L("立即购买", "Buy Now");
                    _consignFooterBtn.Visible = true;
                    UserMode = false;
                    Network.Enqueue(new C.MarketSearch { Match = "", Type = ItemType.Nothing, Usermode = false, MarketType = MarketType });
                    break;
                case MarketPanelType.Consign:
                    Title = UiKit.L("玛法寄售行 · 我的寄售", "Trust Merchant · My Listings");
                    BuyButton.Text = UiKit.L("取回物品", "Retrieve");
                    _consignFooterBtn.Visible = true;
                    UserMode = true;
                    Network.Enqueue(new C.MarketSearch { Match = "", Type = ItemType.Nothing, Usermode = true, MarketType = MarketType });
                    break;
                case MarketPanelType.Auction:
                    Title = UiKit.L("玛法寄售行 · 竞拍管理", "Trust Merchant · Auctions");
                    BuyButton.Text = UiKit.L("取回物品", "Retrieve");
                    _consignFooterBtn.Visible = true;
                    UserMode = true;
                    Network.Enqueue(new C.MarketSearch { Match = "", Type = ItemType.Nothing, Usermode = true, MarketType = MarketType });
                    break;
                case MarketPanelType.GameShop:
                    Title = UiKit.L("元宝商城", "Game Shop");
                    BuyButton.Text = UiKit.L("元宝购买", "Buy");
                    _consignFooterBtn.Visible = false;
                    SetConsignDrawer(false);
                    UserMode = false;
                    Network.Enqueue(new C.MarketSearch { Match = "", Type = ItemType.Nothing, Usermode = false, MarketType = MarketType });
                    break;
            }
            UpdateInterface();
        }

        private void TextBox_TextChanged(object sender, EventArgs e)
        {
            string price = Regex.Replace(_priceInput.Text ?? string.Empty, @"[^\d]", "");
            if (uint.TryParse(price, NumberStyles.AllowThousands, nfi, out Amount))
            {
                uint min = MarketType == MarketPanelType.Auction ? MinBidAmount : MinConsignAmount;
                uint max = MarketType == MarketPanelType.Auction ? MaxBidAmount : MaxConsignAmount;
                if (Amount > max) Amount = max;
                SellItemButton.Enabled = SellItemSlot != null && Amount >= min;

                string formatted = string.Format(nfi, "{0:N0}", Amount);
                if (_priceInput.Text != formatted)
                {
                    _priceInput.Text = formatted;
                    _priceInput.TextBox.SelectionStart = formatted.Length;
                }
            }
            else
            {
                Amount = 0;
                SellItemButton.Enabled = false;
            }
        }

        private void MirInputBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                e.Handled = true;
        }

        private void ItemCell_Click()
        {
            if (tempCell != null)
            {
                tempCell.Locked = false;
                SellItemSlot = null;
                tempCell = null;
            }

            if (GameScene.SelectedCell == null || GameScene.SelectedCell.GridType != MirGridType.Inventory ||
                (GameScene.SelectedCell.Item != null && GameScene.SelectedCell.Item.Info.Durability < 0))
                return;

            SellItemSlot = GameScene.SelectedCell.Item;
            tempCell = GameScene.SelectedCell;
            tempCell.Locked = true;
            GameScene.SelectedCell = null;
            _priceInput.SetFocus();
            TextBox_TextChanged(this, EventArgs.Empty);
        }

        public override void Hide()
        {
            if (!Visible) return;
            Visible = false;
            Listings.Clear();

            if (tempCell != null)
            {
                tempCell.Locked = false;
                SellItemSlot = null;
                tempCell = null;
            }
            if (GameScene.Scene?.InventoryDialog != null)
                GameScene.Scene.InventoryDialog.Location = new Point(0, 0);
        }

        public void Show(bool gameshop = false)
        {
            if (Visible) return;
            Visible = true;
            SetConsignDrawer(false);

            if (gameshop)
            {
                _tabBar.SetTabs(UiKit.L("元宝商城", "Game Shop"));
                _tabBar.SelectedIndex = 0;
                TMerchantDialog(MarketPanelType.GameShop);
            }
            else
            {
                _tabBar.SetTabs(UiKit.L("全服竞拍", "Global Market"), UiKit.L("我的寄售", "My Listings"), UiKit.L("领取货款", "Collect Proceeds"));
                _tabBar.SelectedIndex = 0;
                TMerchantDialog(MarketPanelType.Market);
            }

            if (GameScene.Scene?.InventoryDialog != null)
            {
                GameScene.Scene.InventoryDialog.Location = new Point(Math.Min(Settings.ScreenWidth - GameScene.Scene.InventoryDialog.Size.Width - 10, Location.X + Size.Width + 8), Location.Y);
                GameScene.Scene.InventoryDialog.Show();
            }
        }

        public sealed class AuctionRow : MirControl
        {
            public ClientAuction Listing = null;
            public MirLabel NameLabel, AttrLabel, PriceLabel, SellerLabel, ExpireLabel;
            public MirImageControl IconImage, SelectedImage;
            public bool Selected = false;

            private static readonly Size IconArea = new Size(36, 34);

            public AuctionRow()
            {
                Size = new Size(422, 39);
                Sound = SoundList.ButtonA;
                BackColour = Color.Transparent;
                DrawControlTexture = false;
                BorderColour = Color.FromArgb(255, 224, 184, 96);
                BeforeDraw += AuctionRow_BeforeDraw;

                NameLabel = new MirLabel
                {
                    AutoSize = false, Size = new Size(156, 17), Location = new Point(46, 3),
                    Font = new Font(Settings.FontName, 8.2F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(236, 236, 240),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    OutLine = true, NotControl = true, Parent = this,
                };

                AttrLabel = new MirLabel
                {
                    AutoSize = false, Size = new Size(160, 15), Location = new Point(46, 21),
                    Font = new Font(Settings.FontName, 7F),
                    ForeColour = Color.FromArgb(164, 174, 188),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    OutLine = true, NotControl = true, Parent = this,
                };

                SellerLabel = new MirLabel
                {
                    AutoSize = false, Size = new Size(96, 18), Location = new Point(206, 10),
                    Font = new Font(Settings.FontName, 8F),
                    ForeColour = Color.FromArgb(198, 202, 212),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    OutLine = true, NotControl = true, Parent = this,
                };

                PriceLabel = new MirLabel
                {
                    AutoSize = false, Size = new Size(96, 18), Location = new Point(Size.Width - 104, 10),
                    Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(255, 222, 112),
                    DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                    OutLine = true, NotControl = true, Parent = this,
                };

                IconImage = new MirImageControl
                {
                    Index = 0, Library = Libraries.Items, Location = new Point(4, 2),
                    Parent = this, Visible = false, NotControl = true,
                };

                SelectedImage = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
                ExpireLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            }

            protected override void OnSizeChanged()
            {
                base.OnSizeChanged();
                if (PriceLabel != null) PriceLabel.Location = new Point(Math.Max(220, Size.Width - 104), 10);
            }

            protected internal override void DrawControl()
            {
                if (!Visible) return;
                var r = DisplayRectangle;
                UiKit.DrawNineSlice(UiKit.DefaultTheme, Border ? "input_focus" : "inset", r.X, r.Y, r.Width, r.Height);
                if (Border)
                    DXManager.FillRect(new Rectangle(r.X + 3, r.Y + 3, Math.Max(1, r.Width - 6), Math.Max(1, r.Height - 6)), Color.FromArgb(62, 168, 124, 46));
                else if (MouseControl == this)
                    DXManager.FillRect(new Rectangle(r.X + 3, r.Y + 3, Math.Max(1, r.Width - 6), Math.Max(1, r.Height - 6)), Color.FromArgb(34, 152, 118, 56));
                UiKit.DrawNineSlice(UiKit.DefaultTheme, Border ? "slot_selected" : "slot_bg", r.X + 4, r.Y + 2, IconArea.Width, IconArea.Height);
                base.DrawControl();
            }

            private void AuctionRow_BeforeDraw(object sender, EventArgs e)
            {
                UpdateInterface();
            }

            public void UpdateInterface()
            {
                if (Listing?.Item?.Info == null)
                {
                    IconImage.Visible = false;
                    return;
                }

                IconImage.Visible = true;
                IconImage.Index = Listing.Item.Count > 0 ? Listing.Item.Info.Image : 540;
                IconImage.Library = Listing.Item.Count > 0 ? Libraries.Items : Libraries.Prguse;
                var sz = IconImage.Library.GetTrueSize(IconImage.Index);
                IconImage.Location = new Point(4 + (IconArea.Width - sz.Width) / 2, 2 + (IconArea.Height - sz.Height) / 2);

                NameLabel.ForeColour = Border ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240);
                SellerLabel.Visible = Listing.ItemType == MarketItemType.Consign || Listing.ItemType == MarketItemType.Auction;
            }

            public void Clear()
            {
                Listing = null;
                Visible = false;
                NameLabel.Text = string.Empty;
                AttrLabel.Text = string.Empty;
                PriceLabel.Text = string.Empty;
                SellerLabel.Text = string.Empty;
            }

            public void Update(ClientAuction listing)
            {
                Listing = listing;
                Visible = listing != null;
                if (listing?.Item?.Info == null) return;

                var info = listing.Item.Info;
                NameLabel.Text = listing.Item.FriendlyName;

                var parts = new List<string>(2);
                if (info.Stats[Stat.MaxDC] > 0) parts.Add(UiKit.L($"攻击 {info.Stats[Stat.MinDC]}-{info.Stats[Stat.MaxDC]}", $"DC {info.Stats[Stat.MinDC]}-{info.Stats[Stat.MaxDC]}"));
                if (info.Stats[Stat.MaxMC] > 0) parts.Add(UiKit.L($"魔法 {info.Stats[Stat.MinMC]}-{info.Stats[Stat.MaxMC]}", $"MC {info.Stats[Stat.MinMC]}-{info.Stats[Stat.MaxMC]}"));
                if (info.Stats[Stat.MaxAC] > 0) parts.Add(UiKit.L($"防御 {info.Stats[Stat.MinAC]}-{info.Stats[Stat.MaxAC]}", $"AC {info.Stats[Stat.MinAC]}-{info.Stats[Stat.MaxAC]}"));
                if (info.Stats[Stat.Luck] > 0 && parts.Count < 2) parts.Add(UiKit.L($"幸运 +{info.Stats[Stat.Luck]}", $"Luck +{info.Stats[Stat.Luck]}"));
                if (parts.Count == 0) parts.Add(info.Type.ToLocalizedString());
                AttrLabel.Text = string.Join(" · ", parts.Take(2));

                SellerLabel.Text = listing.Seller;
                PriceLabel.Text = listing.ItemType == MarketItemType.Auction
                    ? $"{listing.Price:###,###,##0} {GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Bid)}"
                    : listing.Price.ToString("###,###,##0");
                PriceLabel.ForeColour = Color.FromArgb(255, 222, 112);

                UpdateInterface();
            }

            protected override void OnMouseEnter()
            {
                base.OnMouseEnter();
                if (Listing?.Item != null)
                    GameScene.Scene?.CreateItemLabel(Listing.Item);
            }

            protected override void OnMouseLeave()
            {
                base.OnMouseLeave();
                GameScene.Scene?.DisposeItemLabel();
                GameScene.HoverItem = null;
            }
        }
    }
}
