using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using C = ClientPackets;


namespace Client.MirScenes.Dialogs
{
    public sealed class TrustMerchantDialog : MirImageControl
    {
        public static bool UserMode = false;
        public static MarketPanelType MarketType;

        public uint Amount = 0,
            MinConsignAmount = Globals.MinConsignment, MaxConsignAmount = Globals.MaxConsignment,
            MinBidAmount = Globals.MinStartingBid, MaxBidAmount = Globals.MaxStartingBid;

        public static long SearchTime, MarketTime;

        public MirTextBox SearchTextBox, PriceTextBox;
        public MirButton FindButton, RefreshButton, MailButton, BuyButton, SellNowButton, CollectSoldButton, CloseButton, NextButton, BackButton;
        public MirImageControl TitleLabel;
        public MirLabel ItemLabel, PriceLabel, SellerLabel, PageLabel;
        public MirLabel DateLabel, ExpireLabel;
        public MirLabel NameLabel, TotalPriceLabel, SplitPriceLabel;
        public MirLabel HelpLabel;
        public MirLabel TitleSalePriceLabel, TitleSellLabel, TitleItemLabel, TitlePriceLabel, TitleExpiryLabel;

        public MirItemCell ItemCell, tempCell;
        public static UserItem SellItemSlot;
        public MirButton SellItemButton;

        public List<ClientAuction> Listings = new List<ClientAuction>();
        public List<ClientAuction> GameShopListings = new List<ClientAuction>();

        public int Page, PageCount;
        public static AuctionRow Selected;
        public AuctionRow[] Rows = new AuctionRow[10];

        public MirButton UpButton, DownButton, PositionBar;
        public MirButton MarketButton, ConsignmentButton, AuctionButton, GameShopButton;

        public MirImageControl FilterBox, FilterBackground;

        private MarketPriceFilter PriceFilter = MarketPriceFilter.Normal;
        private MirImageControl PriceFilterIcon;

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
        private MirLabel TotalGold;

        public List<Filter> Filters = new List<Filter>();

        List<MirButton> FilterButtons = new List<MirButton>();
        List<MirLabel> FilterLabels = new List<MirLabel>();

        private int Skip = 0;
        private int MaxLines = 19;
        private int SelectedIndex = -1;
        private int SelectedSubIndex = -1;

        private int PossibleTotal = 0;
        private int PosX, PosMinY, PosMaxY;
        private int _filterStartX, _filterStartY;
        private MirLabel _windowTitle;
        private MirInsetBox _searchInputBox, _priceInputBox;
        private MirStatBadge _goldBadge, _creditBadge;
        private string _priceHeaderBase = "";

        NumberFormatInfo nfi = new NumberFormatInfo
        {
            NumberGroupSeparator = ",",
            NumberGroupSizes = new[] { 3 },
            NumberDecimalDigits = 0
        };
        public TrustMerchantDialog()
        {
            const int w = 548, h = 528;
            Sort = true;
            Movable = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("寄售拍卖行", "Trust Merchant"), out _windowTitle, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            #region TrustMerchant Tabs

            MarketButton = UiKitSkin.CreateButton(this, new Point(c.X + 4, c.Y + 4), new Size(88, 24), UiKitSkin.L("交易市场", "Market"), MirButtonVariant.Slim, () =>
            {
                TMerchantDialog(MarketPanelType.Market);
                if (tempCell != null)
                {
                    tempCell.Locked = false;
                    SellItemSlot = null;
                    tempCell = null;
                }
            });

            ConsignmentButton = UiKitSkin.CreateButton(this, new Point(c.X + 96, c.Y + 4), new Size(88, 24), UiKitSkin.L("物品寄售", "Consign"), MirButtonVariant.Slim, () =>
            {
                TMerchantDialog(MarketPanelType.Consign);
            });

            AuctionButton = UiKitSkin.CreateButton(this, new Point(c.X + 188, c.Y + 4), new Size(88, 24), UiKitSkin.L("竞拍行", "Auction"), MirButtonVariant.Slim, () =>
            {
                TMerchantDialog(MarketPanelType.Auction);
            });

            GameShopButton = UiKitSkin.CreateButton(this, new Point(c.X + 4, c.Y + 4), new Size(96, 24), UiKitSkin.L("元宝商城", "Game Shop"), MirButtonVariant.Slim, () =>
            {
                TMerchantDialog(MarketPanelType.GameShop);
            });

            #endregion

            // Left sidebar inset (filters or sell panel)
            int bodyY = c.Y + 32;
            int bodyH = c.Height - 66;
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, bodyY),
                Size = new Size(128, bodyH),
                NotControl = true
            };
            _filterStartX = c.X + 8;
            _filterStartY = bodyY + 4;

            // Right list inset
            int listX = c.X + 136;
            int listW = c.Width - 140;
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(listX, bodyY + 22),
                Size = new Size(listW, bodyH - 22),
                NotControl = true
            };

            #region Page Buttons & Scrollbar

            HelpLabel = new MirLabel
            {
                Text = consignmentText,
                Parent = this,
                Size = new Size(116, 178),
                Location = new Point(c.X + 10, bodyY + 184),
                Font = new Font(Settings.FontName, Settings.FontSize - 1),
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
                NotControl = true,
                Visible = false
            };

            int actionRowY = bodyY + bodyH + 6;
            BackButton = UiKitSkin.CreateButton(this, new Point(c.Right - 120, actionRowY), new Size(28, 22), "◀", MirButtonVariant.Slim, () =>
            {
                if (Page <= 0) return;
                Page--;
                UpdateInterface();
            });

            PageLabel = new MirLabel
            {
                Size = new Size(58, 22),
                Location = new Point(c.Right - 90, actionRowY),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                Text = "0/0",
                NotControl = true,
                Parent = this,
            };

            NextButton = UiKitSkin.CreateButton(this, new Point(c.Right - 30, actionRowY), new Size(28, 22), "▶", MirButtonVariant.Slim, () =>
            {
                if (Page >= PageCount - 1) return;
                if (Page < (Listings.Count - 1) / 10)
                {
                    Page++;
                    UpdateInterface();
                    return;
                }
                Network.Enqueue(new C.MarketPage { Page = Page + 1 });
            });

            PosX = c.X + 114;
            PosMinY = bodyY + 20;
            PosMaxY = bodyY + bodyH - 36;

            UpButton = UiKitSkin.CreateButton(this, new Point(PosX, bodyY + 2), new Size(16, 16), "▲", MirButtonVariant.Slim, () =>
            {
                if (Skip <= 0) return;
                Skip--;
                UpdatePositionBar();
                DrawFilters(SelectedIndex, SelectedSubIndex);
            });

            DownButton = UiKitSkin.CreateButton(this, new Point(PosX, bodyY + bodyH - 18), new Size(16, 16), "▼", MirButtonVariant.Slim, () =>
            {
                if (Skip + MaxLines >= PossibleTotal) return;
                Skip++;
                UpdatePositionBar();
                DrawFilters(SelectedIndex, SelectedSubIndex);
            });

            PositionBar = UiKitSkin.CreateButton(this, new Point(PosX, PosMinY), new Size(16, 18), "", MirButtonVariant.Slim);
            PositionBar.Movable = true;
            PositionBar.Sound = SoundList.None;
            PositionBar.Visible = false;
            PositionBar.OnMoving += PositionBar_OnMoving;

            #endregion

            SetupFilters();

            #region Market Action Buttons (Footer Left)

            MailButton = UiKitSkin.CreateButton(this, new Point(f.X + 6, f.Y + 1), new Size(76, 22), UiKitSkin.L("私信卖家", "Mail"), MirButtonVariant.Slim, () =>
            {
                if (Selected == null || CMain.Time < MarketTime) return;
                string message = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.InterestedInPurchase), Selected.Listing.Item.FriendlyName, Selected.Listing.Price);
                GameScene.Scene.MailComposeLetterDialog.ComposeMail(Selected.Listing.Seller, message);
            });

            CollectSoldButton = UiKitSkin.CreateButton(this, new Point(f.X + 6, f.Y + 1), new Size(88, 22), UiKitSkin.L("收取货款", "Collect"), MirButtonVariant.Standard, () =>
            {
                if (CMain.Time < MarketTime) return;
                if (UserMode)
                {
                    MarketTime = CMain.Time + 3000;
                    Network.Enqueue(new C.MarketGetBack { Mode = MarketCollectionMode.Sold, AuctionID = 0 });
                    Network.Enqueue(new C.MarketRefresh());
                }
            });

            SellNowButton = UiKitSkin.CreateButton(this, new Point(f.X + 6, f.Y + 1), new Size(88, 22), UiKitSkin.L("立刻成交", "Sell Now"), MirButtonVariant.Standard, () =>
            {
                if (Selected == null || CMain.Time < MarketTime) return;
                MarketTime = CMain.Time + 3000;
                Network.Enqueue(new C.MarketSellNow { AuctionID = Selected.Listing.AuctionID });
            });

            BuyButton = UiKitSkin.CreateButton(this, new Point(f.X + 100, f.Y + 1), new Size(88, 22), UiKitSkin.L("立即购买", "Buy"), MirButtonVariant.Accent, () =>
            {
                if (Selected == null || CMain.Time < MarketTime) return;

                if (UserMode)
                {
                    if (Selected.Listing.ItemType == MarketItemType.Consign)
                    {
                        if (Selected.Listing.Seller == "For Sale")
                        {
                            MirMessageBox box = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ItemNotSoldGetBack), Selected.Listing.Item.FriendlyName), MirMessageBoxButtons.YesNo);
                            box.YesButton.Click += (o1, e2) =>
                            {
                                MarketTime = CMain.Time + 3000;
                                Network.Enqueue(new C.MarketGetBack { AuctionID = Selected.Listing.AuctionID });
                            };
                            box.Show();
                        }
                        else
                        {
                            MarketTime = CMain.Time + 3000;
                            Network.Enqueue(new C.MarketGetBack { AuctionID = Selected.Listing.AuctionID });
                        }
                    }
                    else if (Selected.Listing.ItemType == MarketItemType.Auction)
                    {
                        if (Selected.Listing.Seller == "No Bid")
                        {
                            MirMessageBox box = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ItemNotSoldConfirmRetrieve), Selected.Listing.Item.FriendlyName), MirMessageBoxButtons.YesNo);
                            box.YesButton.Click += (o1, e2) =>
                            {
                                MarketTime = CMain.Time + 3000;
                                Network.Enqueue(new C.MarketGetBack { AuctionID = Selected.Listing.AuctionID });
                            };
                            box.Show();
                        }
                        else
                        {
                            MarketTime = CMain.Time + 3000;
                            Network.Enqueue(new C.MarketGetBack { AuctionID = Selected.Listing.AuctionID });
                        }
                    }
                }
                else
                {
                    switch (Selected.Listing.ItemType)
                    {
                        case MarketItemType.Consign:
                        case MarketItemType.GameShop:
                            {
                                MirMessageBox box = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ConfirmBuyItemWithPrice), Selected.Listing.Item.FriendlyName, Selected.Listing.Price, MarketType == MarketPanelType.GameShop ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Credits) : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Gold)), MirMessageBoxButtons.YesNo);
                                box.YesButton.Click += (o1, e2) =>
                                {
                                    MarketTime = CMain.Time + 3000;
                                    Network.Enqueue(new C.MarketBuy { AuctionID = Selected.Listing.AuctionID });
                                };
                                box.Show();
                            }
                            break;
                        case MarketItemType.Auction:
                            {
                                MirAmountBox bidAmount = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BidAmount), Selected.Listing.Item.Info.Image, uint.MaxValue, Selected.Listing.Price + 1, Selected.Listing.Price + 1);

                                bidAmount.OKButton.Click += (o1, e1) =>
                                {
                                    MirMessageBox box = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ConfirmBidGoldForItem), bidAmount.Amount, Selected.Listing.Item.FriendlyName), MirMessageBoxButtons.YesNo);
                                    box.YesButton.Click += (o2, e2) =>
                                    {
                                        MarketTime = CMain.Time + 3000;
                                        Network.Enqueue(new C.MarketBuy { AuctionID = Selected.Listing.AuctionID, BidPrice = bidAmount.Amount });
                                    };

                                    box.Show();
                                };

                                bidAmount.Show();
                            }
                            break;
                    }
                }
            });

            #endregion

            #region Search & Refresh (Bottom Action Row Left)

            _searchInputBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, actionRowY),
                Size = new Size(164, 22),
                NotControl = true
            };
            SearchTextBox = new MirTextBox
            {
                Location = new Point(c.X + 9, actionRowY + 2),
                Size = new Size(154, 18),
                MaxLength = 20,
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.WarmBodyColour,
                Parent = this,
                CanLoseFocus = true,
            };
            SearchTextBox.TextBox.KeyPress += SearchTextBox_KeyPress;
            SearchTextBox.TextBox.KeyUp += SearchTextBox_KeyUp;
            SearchTextBox.TextBox.KeyDown += SearchTextBox_KeyDown;

            FindButton = UiKitSkin.CreateButton(this, new Point(c.X + 174, actionRowY), new Size(58, 22), UiKitSkin.L("搜索", "Find"), MirButtonVariant.Standard, () =>
            {
                if (String.IsNullOrEmpty(SearchTextBox.Text)) return;
                if (CMain.Time < SearchTime)
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.SearchAgainAfterSeconds), Math.Ceiling((SearchTime - CMain.Time) / 1000D)), ChatType.System);
                    return;
                }

                SearchTime = CMain.Time + Globals.SearchDelay;
                Network.Enqueue(new C.MarketSearch
                {
                    Match = SearchTextBox.Text,
                    MarketType = MarketType
                });
            });

            RefreshButton = UiKitSkin.CreateButton(this, new Point(c.X + 236, actionRowY), new Size(58, 22), UiKitSkin.L("刷新", "Refresh"), MirButtonVariant.Slim, () =>
            {
                if (CMain.Time < SearchTime)
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.YouCanSearchAgain), Math.Ceiling((SearchTime - CMain.Time) / 1000D)), ChatType.System);
                    return;
                }
                SearchTime = CMain.Time + Globals.SearchDelay;
                SearchTextBox.Text = string.Empty;
                Network.Enqueue(new C.MarketRefresh());
            });

            #endregion

            #region Currency Badges (Footer Right: 元宝 in GameShop mode, 金币 otherwise)
            _goldBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(f.Right - 160, f.Y + 2),
                Size = new Size(154, 20),
                Text = UiKitSkin.L("金币  0", "Gold  0"),
                Visible = true
            };
            _creditBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Credit,
                Location = new Point(f.Right - 160, f.Y + 2),
                Size = new Size(154, 20),
                Text = UiKitSkin.L("元宝  0", "Credits  0"),
                Visible = false
            };

            TotalGold = new MirLabel
            {
                Size = new Size(120, 16),
                Location = new Point(f.Right - 160, f.Y + 2),
                Parent = this,
                NotControl = true,
                Visible = false
            };
            #endregion

            #region Consign / Auction Sell Panel (Left Sidebar)

            ItemCell = new MirItemCell
            {
                BorderColour = Color.Lime,
                GridType = MirGridType.TrustMerchant,
                Library = Libraries.Items,
                Parent = this,
                Location = new Point(c.X + 48, bodyY + 34),
                Size = new Size(38, 34),
                ItemSlot = 0,
                Visible = false
            };
            ItemCell.Click += (o, e) => ItemCell_Click();

            _priceInputBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 12, bodyY + 104),
                Size = new Size(112, 22),
                NotControl = true,
                Visible = false
            };
            PriceTextBox = new MirTextBox
            {
                Location = new Point(c.X + 17, bodyY + 106),
                Size = new Size(102, 18),
                MaxLength = 20,
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.WarmBodyColour,
                Parent = this,
                CanLoseFocus = true,
                Visible = false,
            };
            PriceTextBox.TextBox.TextChanged += TextBox_TextChanged;
            PriceTextBox.TextBox.KeyPress += MirInputBox_KeyPress;

            SellItemButton = UiKitSkin.CreateButton(this, new Point(c.X + 20, bodyY + 136), new Size(96, 24), UiKitSkin.L("确认上架", "List Item"), MirButtonVariant.Accent, () =>
            {
                Network.Enqueue(new C.ConsignItem { UniqueID = SellItemSlot.UniqueID, Price = Amount, Type = MarketType });
                SellItemSlot = null;
                PriceTextBox.Text = null;
                SellItemButton.Enabled = false;
                TMerchantDialog(MarketType);
            });
            SellItemButton.Visible = false;
            SellItemButton.Enabled = false;

            #endregion

            #region Auction Rows
            for (int i = 0; i < Rows.Length; i++)
            {
                Rows[i] = new AuctionRow
                {
                    Location = new Point(listX + 4, bodyY + 26 + i * 33),
                    Size = new Size(listW - 8, 32),
                    Parent = this,
                    Visible = false,
                };
                Rows[i].Click += (o, e) =>
                {
                    Selected = (AuctionRow)o;
                    UpdateInterface();
                };
            }
            #endregion

            #region Labels

            TitleSalePriceLabel = new MirLabel
            {
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SalePrice),
                Parent = this,
                Font = new Font(Settings.FontName, Settings.FontSize - 1, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
                Size = new Size(112, 20),
                Location = new Point(c.X + 12, bodyY + 80),
                NotControl = true,
            };

            TitleSellLabel = new MirLabel
            {
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SellItem),
                Parent = this,
                Font = new Font(Settings.FontName, Settings.FontSize - 1, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
                Size = new Size(112, 20),
                Location = new Point(c.X + 12, bodyY + 8),
                NotControl = true,
            };

            TitleItemLabel = new MirLabel
            {
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Item),
                Parent = this,
                Font = new Font(Settings.FontName, Settings.FontSize - 1, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
                Size = new Size(168, 20),
                Location = new Point(listX + 4, bodyY + 1),
                NotControl = true,
            };

            TitlePriceLabel = new MirLabel
            {
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Price),
                Parent = this,
                Font = new Font(Settings.FontName, Settings.FontSize - 1, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
                Size = new Size(96, 20),
                Location = new Point(listX + 174, bodyY + 1),
            };
            TitlePriceLabel.Click += (o, e) => CyclePriceFilter();
            _priceHeaderBase = TitlePriceLabel.Text;

            PriceFilterIcon = new MirImageControl
            {
                Parent = this,
                DrawImage = false,
                Visible = false,
                NotControl = true
            };

            TitleExpiryLabel = new MirLabel
            {
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Expiry),
                Parent = this,
                Font = new Font(Settings.FontName, Settings.FontSize - 1, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
                Size = new Size(110, 20),
                Location = new Point(listX + 272, bodyY + 1),
                NotControl = true,
            };

            #endregion

            UpdatePriceFilterIcon();
        }

        private void SetupFilters()
        {
            var all = new Filter { Index = 0, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ShowAllItems), Type = ItemType.Nothing };
            var weapon = new Filter { Index = 1, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.WeaponItems), Type = ItemType.Weapon };
            var drapery = new Filter { Index = 2, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.DraperyItems), Type = null };
            var accessory = new Filter { Index = 3, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AccessoryItems), Type = null };
            var consumable = new Filter { Index = 4, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConsumableItems), Type = null };
            var enhancement = new Filter { Index = 5, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Enhancement), Type = null };
            var book = new Filter { Index = 6, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Books), Type = null };
            var crafting = new Filter { Index = 7, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CraftItems), Type = null };

            Filters.Add(all);
            Filters.Add(weapon);
            Filters.Add(drapery);
            Filters.Add(accessory);
            Filters.Add(consumable);
            Filters.Add(enhancement);
            Filters.Add(book);
            Filters.Add(crafting);

            drapery.SubFilters.Add(new Filter { Index = 201, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Armour), Type = ItemType.Armour });
            drapery.SubFilters.Add(new Filter { Index = 202, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Helmet), Type = ItemType.Helmet });
            drapery.SubFilters.Add(new Filter { Index = 203, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Belt), Type = ItemType.Belt });
            drapery.SubFilters.Add(new Filter { Index = 204, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Boots), Type = ItemType.Boots });
            drapery.SubFilters.Add(new Filter { Index = 205, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Stone), Type = ItemType.Stone });

            accessory.SubFilters.Add(new Filter { Index = 301, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Necklaces), Type = ItemType.Necklace });
            accessory.SubFilters.Add(new Filter { Index = 302, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Bracelets), Type = ItemType.Bracelet });
            accessory.SubFilters.Add(new Filter { Index = 303, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Rings), Type = ItemType.Ring });

            consumable.SubFilters.Add(new Filter { Index = 401, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RecoveryPots), Type = ItemType.Potion, MaxShape = 2 });
            consumable.SubFilters.Add(new Filter { Index = 402, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BuffPots), Type = ItemType.Potion, MinShape = 3, MaxShape = 4 });
            consumable.SubFilters.Add(new Filter { Index = 403, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ScrollsOils), Type = ItemType.Scroll });
            consumable.SubFilters.Add(new Filter { Index = 404, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MiscItems), Type = ItemType.Script });

            enhancement.SubFilters.Add(new Filter { Index = 501, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Gems), Type = ItemType.Potion, MinShape = 3, MaxShape = 3 });
            enhancement.SubFilters.Add(new Filter { Index = 502, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Orbs), Type = ItemType.Potion, MinShape = 4, MaxShape = 4 });

            book.SubFilters.Add(new Filter { Index = 601, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Warrior), Type = ItemType.Book, MaxShape = 30 });
            book.SubFilters.Add(new Filter { Index = 602, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Wizard), Type = ItemType.Book, MinShape = 31, MaxShape = 60 });
            book.SubFilters.Add(new Filter { Index = 603, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Taoist), Type = ItemType.Book, MinShape = 61, MaxShape = 90 });
            book.SubFilters.Add(new Filter { Index = 604, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Assassin), Type = ItemType.Book, MinShape = 91, MaxShape = 120 });
            book.SubFilters.Add(new Filter { Index = 605, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Archer), Type = ItemType.Book, MinShape = 121, MaxShape = 150 });

            crafting.SubFilters.Add(new Filter { Index = 701, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Materials), Type = ItemType.CraftingMaterial });
            crafting.SubFilters.Add(new Filter { Index = 703, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Meat), Type = ItemType.Meat });
            crafting.SubFilters.Add(new Filter { Index = 704, Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Ore), Type = ItemType.Ore });
        }

        private void DrawFilters(int index, int subIndex)
        {
            SelectedIndex = index;
            SelectedSubIndex = subIndex;

            int btnx = _filterStartX;
            int btny = _filterStartY;

            int current = 0;
            int skipped = Skip;

            //Dispose all buttons and labels
            foreach (var item in FilterButtons)
                item.Dispose();

            foreach (var item in FilterLabels)
                item.Dispose();

            FilterButtons.Clear();
            FilterLabels.Clear();

            PossibleTotal = Filters.Count;

            foreach (var item in Filters)
            {
                if (skipped > 0)
                {
                    skipped--;
                    continue;
                }

                if (current >= MaxLines)
                {
                    break;
                }

                current++;

                var btn = UiKitSkin.CreateButton(this, new Point(btnx, btny), new Size(102, 18), item.Title, MirButtonVariant.Slim);
                btn.UiKitSelected = item.Index == index && subIndex == -1;
                btn.Click += (o, e) =>
                {
                    if (item.SubFilters.Any())
                    {
                        DrawFilters(item.Index, -1);
                    }
                    else
                    {
                        DrawFilters(item.Index, -1);

                        if (item.Type.HasValue)
                        {
                            Network.Enqueue(new C.MarketSearch { Match = SearchTextBox.Text, Type = item.Type.Value, Usermode = false, MinShape = item.MinShape, MaxShape = item.MaxShape, MarketType = MarketType });
                        }
                    }
                };

                btny += 19;

                FilterButtons.Add(btn);

                if (item.Index == index)
                {
                    PossibleTotal += item.SubFilters.Count;
                    btn.UiKitSelected = true;

                    foreach (var subItem in item.SubFilters)
                    {
                        if (skipped > 0)
                        {
                            skipped--;
                            continue;
                        }

                        if (current >= MaxLines)
                        {
                            break;
                        }

                        current++;

                        var subBtn = UiKitSkin.CreateButton(this, new Point(btnx + 8, btny), new Size(94, 17), subItem.Title, MirButtonVariant.Slim);
                        subBtn.UiKitSelected = subItem.Index == subIndex;
                        subBtn.Click += (o, e) =>
                        {
                            DrawFilters(item.Index, subItem.Index);

                            if (subItem.Type.HasValue)
                            {
                                Network.Enqueue(new C.MarketSearch { Match = SearchTextBox.Text, Type = subItem.Type.Value, Usermode = false, MinShape = subItem.MinShape, MaxShape = subItem.MaxShape, MarketType = MarketType });
                            }
                        };

                        FilterButtons.Add(subBtn);

                        btny += 18;
                    }
                }

            }

            UpdatePositionBar();
        }

        private void PositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            int x = PosX;
            int y = PositionBar.Location.Y;

            if (y >= PosMaxY) y = PosMaxY;
            if (y <= PosMinY) y = PosMinY;

            int location = y - PosMinY;
            int interval = (PosMaxY - PosMinY) / (PossibleTotal - MaxLines);

            double yPoint = (double)location / interval;

            Skip = Convert.ToInt16(Math.Floor(yPoint));

            PositionBar.Location = new Point(x, y);

            DrawFilters(SelectedIndex, SelectedSubIndex);
        }

        private void UpdatePositionBar()
        {
            if (PossibleTotal <= MaxLines)
            {
                PositionBar.Visible = false;
                return;
            }

            PositionBar.Visible = true;

            int interval = (PosMaxY - PosMinY) / (PossibleTotal - MaxLines);

            int x = PosX;
            int y = PosMinY + (Skip * interval);

            if (y >= PosMaxY) y = PosMaxY;
            if (y <= PosMinY) y = PosMinY;


            PositionBar.Location = new Point(x, y);
        }

        private void UpdatePriceFilterIcon()
        {
            if (TitlePriceLabel == null) return;
            string suffix = PriceFilter switch
            {
                MarketPriceFilter.High => " ▼",
                MarketPriceFilter.Low => " ▲",
                _ => ""
            };
            TitlePriceLabel.Text = _priceHeaderBase + suffix;
        }

        private void CyclePriceFilter()
        {
            switch (PriceFilter)
            {
                case MarketPriceFilter.Normal:
                    PriceFilter = MarketPriceFilter.Low;
                    break;
                case MarketPriceFilter.Low:
                    PriceFilter = MarketPriceFilter.High;
                    break;
                default:
                    PriceFilter = MarketPriceFilter.Normal;
                    break;
            }

            UpdatePriceFilterIcon();
            UpdateInterface();
        }

        private List<ClientAuction> GetOrderedListings()
        {
            switch (PriceFilter)
            {
                case MarketPriceFilter.High:
                    return Listings.OrderByDescending(x => x?.Price ?? 0).ToList();
                case MarketPriceFilter.Low:
                    return Listings.OrderBy(x => x?.Price ?? 0).ToList();
                default:
                    return Listings;
            }
        }

        public void UpdateInterface()
        {
            var orderedListings = GetOrderedListings();

            PageLabel.Text = string.Format("{0}/{1}", Page + 1, PageCount);
            bool isGameShop = MarketType == MarketPanelType.GameShop;
            string amountText = isGameShop ? GameScene.Credit.ToString("###,###,##0") : GameScene.Gold.ToString("###,###,##0");
            TotalGold.Text = amountText;
            if (_creditBadge != null)
            {
                _creditBadge.Visible = isGameShop;
                _creditBadge.Text = UiKitSkin.L($"元宝  {amountText}", $"Credits  {amountText}");
            }
            if (_goldBadge != null)
            {
                _goldBadge.Visible = !isGameShop;
                _goldBadge.Text = UiKitSkin.L($"金币  {amountText}", $"Gold  {amountText}");
            }

            for (int i = 0; i < 10; i++)
            {
                if (i + Page * 10 >= orderedListings.Count)
                {
                    Rows[i].Clear();
                    if (Rows[i] == Selected) Selected = null;
                }
                else
                {
                    if (Rows[i] == Selected && Selected.Listing != orderedListings[i + Page * 10])
                    {
                        Selected.Border = false;
                        Selected = null;
                    }

                    Rows[i].Update(orderedListings[i + Page * 10]);
                }
            }

            for (int i = 0; i < Rows.Length; i++)
            {
                Rows[i].Border = Rows[i] == Selected;
            }

            if (Selected != null)
            {
                BuyButton.Enabled = true;
                BuyButton.GrayScale = false;
                CollectSoldButton.Enabled = false;
                CollectSoldButton.GrayScale = true;
                MailButton.Enabled = true;
                MailButton.GrayScale = false;
            }
            else
            {
                BuyButton.Enabled = false;
                BuyButton.GrayScale = true;
                CollectSoldButton.Enabled = true;
                CollectSoldButton.GrayScale = false;
                MailButton.Enabled = false;
                MailButton.GrayScale = true;
            }

            if (Selected != null && Selected.Listing.Seller == "Bid Met")
            {
                SellNowButton.Enabled = true;
                SellNowButton.GrayScale = false;
            }
            else
            {
                SellNowButton.Enabled = false;
                SellNowButton.GrayScale = true;
            }
        }

        private void SearchTextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (CMain.Time < SearchTime)
            {
                GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.YouCanSearchAfterSeconds), Math.Ceiling((SearchTime - CMain.Time) / 1000D)), ChatType.System);
                return;
            }

            switch (e.KeyChar)
            {
                case (char)Keys.Enter:
                    e.Handled = true;
                    if (string.IsNullOrEmpty(SearchTextBox.Text)) return;
                    SearchTime = CMain.Time + Globals.SearchDelay;
                    Network.Enqueue(new C.MarketSearch
                    {
                        Match = SearchTextBox.Text,
                        MarketType = MarketType
                    });
                    Program.Form.ActiveControl = null;
                    break;
                case (char)Keys.Escape:
                    e.Handled = true;
                    break;
            }
        }
        private void SearchTextBox_KeyUp(object sender, KeyEventArgs e)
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
                case Keys.Escape:
                    CMain.CMain_KeyUp(sender, e);
                    break;

            }
        }
        private void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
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
                case Keys.Escape:
                    CMain.CMain_KeyDown(sender, e);
                    break;

            }
        }

        public void TMerchantDialog(MarketPanelType type)
        {
            MarketButton.UiKitSelected = type == MarketPanelType.Market;
            ConsignmentButton.UiKitSelected = type == MarketPanelType.Consign;
            AuctionButton.UiKitSelected = type == MarketPanelType.Auction;
            GameShopButton.UiKitSelected = type == MarketPanelType.GameShop;

            switch (type)
            {
                case MarketPanelType.Market:
                    if (_windowTitle != null) _windowTitle.Text = UiKitSkin.L("寄售拍卖行 - 交易市场", "Trust Merchant - Market");
                    BuyButton.Text = UiKitSkin.L("立即购买", "Buy");
                    SellNowButton.Visible = false;
                    CollectSoldButton.Visible = false;
                    UpButton.Visible = true;
                    DownButton.Visible = true;
                    PositionBar.Visible = true;
                    DrawFilters(0, -1);

                    TitleSalePriceLabel.Visible = false;
                    TitleSellLabel.Visible = false;
                    TitleItemLabel.Visible = true;
                    TitlePriceLabel.Visible = true;
                    TitleExpiryLabel.Visible = true;
                    TitleSalePriceLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SalePrice);
                    TitleSellLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SellItem);
                    TitleItemLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Item);
                    _priceHeaderBase = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PriceBid);
                    UpdatePriceFilterIcon();
                    TitleExpiryLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SellerExpiry);

                    if (_priceInputBox != null) _priceInputBox.Visible = false;
                    if (_searchInputBox != null) _searchInputBox.Visible = true;
                    PriceTextBox.Visible = false;
                    ItemCell.Visible = false;
                    MailButton.Visible = true;
                    FindButton.Visible = true;
                    SellItemButton.Visible = false;
                    SearchTextBox.Visible = true;
                    RefreshButton.Visible = true;
                    HelpLabel.Visible = false;
                    MarketType = MarketPanelType.Market;
                    Network.Enqueue(new C.MarketSearch
                    {
                        Match = "",
                        Type = ItemType.Nothing,
                        Usermode = false,
                        MarketType = MarketType
                    });
                    break;
                case MarketPanelType.Consign:
                    if (_windowTitle != null) _windowTitle.Text = UiKitSkin.L("寄售拍卖行 - 物品寄售", "Trust Merchant - Consign");
                    MailButton.Visible = false;
                    BuyButton.Text = UiKitSkin.L("取回物品", "Retrieve");
                    SellNowButton.Visible = false;
                    CollectSoldButton.Visible = true;
                    UpButton.Visible = false;
                    DownButton.Visible = false;
                    PositionBar.Visible = false;
                    if (_priceInputBox != null) _priceInputBox.Visible = true;
                    if (_searchInputBox != null) _searchInputBox.Visible = false;
                    PriceTextBox.Visible = true;
                    PriceTextBox.Text = null;
                    ItemCell.Visible = true;
                    SellItemButton.Visible = true;
                    SellItemButton.Enabled = false;
                    FindButton.Visible = false;
                    SearchTextBox.Visible = false;
                    RefreshButton.Visible = false;
                    HelpLabel.Visible = true;
                    HelpLabel.Text = consignmentText;

                    TitleSalePriceLabel.Visible = true;
                    TitleSellLabel.Visible = true;
                    TitleItemLabel.Visible = true;
                    TitlePriceLabel.Visible = true;
                    TitleExpiryLabel.Visible = true;
                    TitleSalePriceLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SalePrice);
                    TitleSellLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SellItem);
                    TitleItemLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Item);
                    _priceHeaderBase = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Price);
                    UpdatePriceFilterIcon();
                    TitleExpiryLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Expiry);

                    foreach (var item in FilterButtons)
                    {
                        item.Visible = false;
                    }

                    MarketType = MarketPanelType.Consign;
                    Network.Enqueue(new C.MarketSearch
                    {
                        Match = "",
                        Type = ItemType.Nothing,
                        Usermode = true,
                        MarketType = MarketType
                    });
                    break;
                case MarketPanelType.Auction:
                    if (_windowTitle != null) _windowTitle.Text = UiKitSkin.L("寄售拍卖行 - 竞拍行", "Trust Merchant - Auction");
                    MailButton.Visible = false;
                    BuyButton.Text = UiKitSkin.L("取回物品", "Retrieve");
                    SellNowButton.Visible = true;
                    CollectSoldButton.Visible = false;
                    UpButton.Visible = false;
                    DownButton.Visible = false;
                    PositionBar.Visible = false;
                    if (_priceInputBox != null) _priceInputBox.Visible = true;
                    if (_searchInputBox != null) _searchInputBox.Visible = false;
                    PriceTextBox.Visible = true;
                    PriceTextBox.Text = null;
                    ItemCell.Visible = true;
                    SellItemButton.Visible = true;
                    SellItemButton.Enabled = false;
                    FindButton.Visible = false;
                    SearchTextBox.Visible = false;
                    RefreshButton.Visible = false;
                    HelpLabel.Visible = true;
                    HelpLabel.Text = auctionText;

                    TitleSalePriceLabel.Visible = true;
                    TitleSellLabel.Visible = true;
                    TitleItemLabel.Visible = true;
                    TitlePriceLabel.Visible = true;
                    TitleExpiryLabel.Visible = true;
                    TitleSalePriceLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StartingBid);
                    TitleSellLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SellItem);
                    TitleItemLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Item);
                    _priceHeaderBase = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.HighestBid);
                    UpdatePriceFilterIcon();
                    TitleExpiryLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EndDate);

                    foreach (var item in FilterButtons)
                    {
                        item.Visible = false;
                    }

                    MarketType = MarketPanelType.Auction;
                    Network.Enqueue(new C.MarketSearch
                    {
                        Match = "",
                        Type = ItemType.Nothing,
                        Usermode = true,
                        MarketType = MarketType
                    });
                    break;
                case MarketPanelType.GameShop:
                    if (_windowTitle != null) _windowTitle.Text = UiKitSkin.L("元宝商城", "Game Shop");
                    BuyButton.Text = UiKitSkin.L("元宝购买", "Buy");
                    SellNowButton.Visible = false;
                    CollectSoldButton.Visible = false;
                    UpButton.Visible = true;
                    DownButton.Visible = true;
                    PositionBar.Visible = true;
                    DrawFilters(0, -1);
                    if (_priceInputBox != null) _priceInputBox.Visible = false;
                    if (_searchInputBox != null) _searchInputBox.Visible = true;
                    PriceTextBox.Visible = false;
                    ItemCell.Visible = false;
                    MailButton.Visible = false;
                    FindButton.Visible = true;
                    SellItemButton.Visible = false;
                    SearchTextBox.Visible = true;
                    RefreshButton.Visible = false;
                    HelpLabel.Visible = false;

                    TitleSalePriceLabel.Visible = false;
                    TitleSellLabel.Visible = false;
                    TitleItemLabel.Visible = true;
                    TitlePriceLabel.Visible = true;
                    TitleExpiryLabel.Visible = true;
                    TitleSalePriceLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SalePrice);
                    TitleSellLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SellItem);
                    TitleItemLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Item);
                    _priceHeaderBase = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Price);
                    UpdatePriceFilterIcon();
                    TitleExpiryLabel.Text = "";

                    MarketType = MarketPanelType.GameShop;
                    Network.Enqueue(new C.MarketSearch
                    {
                        Match = "",
                        Type = ItemType.Nothing,
                        Usermode = false,
                        MarketType = MarketType
                    });
                    break;
            }

            UpdateInterface();
        }

        private void TextBox_TextChanged(object sender, EventArgs e)
        {
            string price = Regex.Replace(PriceTextBox.TextBox.Text, @"[^\d]", "");

            if (uint.TryParse(price, NumberStyles.AllowThousands, nfi, out Amount))
            {
                if (MarketType == MarketPanelType.Consign)
                {
                    if (Amount >= MinConsignAmount)
                    {
                        if (Amount > MaxConsignAmount)
                        {
                            Amount = MaxConsignAmount;
                        }

                        SellItemButton.Enabled = true;

                        PriceTextBox.BorderColour = (Amount == MaxConsignAmount) ? Color.Orange : Color.Lime;
                    }
                    else
                    {
                        PriceTextBox.BorderColour = Color.Red;
                        SellItemButton.Enabled = false;
                    }
                }
                else if (MarketType == MarketPanelType.Auction)
                {
                    if (Amount >= MinBidAmount)
                    {
                        PriceTextBox.BorderColour = Color.Lime;

                        if (Amount > MaxBidAmount)
                        {
                            Amount = MaxBidAmount;
                        }

                        SellItemButton.Enabled = true;

                        if (Amount == MaxBidAmount)
                            PriceTextBox.BorderColour = Color.Orange;
                    }
                    else
                    {
                        PriceTextBox.BorderColour = Color.Red;
                        SellItemButton.Enabled = false;
                    }
                }

                PriceTextBox.Text = string.Format(nfi, "{0:N0}", Amount);
                PriceTextBox.TextBox.SelectionStart = PriceTextBox.Text.Length;
            }
        }

        private void MirInputBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar)
                && !char.IsDigit(e.KeyChar))
            {
                e.Handled = true;
            }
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
                  GameScene.SelectedCell.Item != null && GameScene.SelectedCell.Item.Info.Durability < 0)
                return;

            SellItemSlot = GameScene.SelectedCell.Item;
            tempCell = GameScene.SelectedCell;
            tempCell.Locked = true;
            GameScene.SelectedCell = null;
            PriceTextBox.SetFocus();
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
            GameScene.Scene.InventoryDialog.Location = new Point(0, 0);
        }
        public void Show(bool gameshop = false)
        {
            if (Visible) return;
            Visible = true;

            if (gameshop)
            {
                MarketButton.Visible = false;
                ConsignmentButton.Visible = false;
                AuctionButton.Visible = false;
                GameShopButton.Visible = true;
                TMerchantDialog(MarketPanelType.GameShop);
            }
            else
            {
                MarketButton.Visible = true;
                ConsignmentButton.Visible = true;
                AuctionButton.Visible = true;
                GameShopButton.Visible = false;
                TMerchantDialog(MarketPanelType.Market);
            }

            GameScene.Scene.InventoryDialog.Location = new Point(Size.Width + 5, Location.Y);
            GameScene.Scene.InventoryDialog.Show();
        }

        #region AuctionRow
        public sealed class AuctionRow : MirControl
        {
            public ClientAuction Listing = null;

            public MirLabel NameLabel, PriceLabel, SellerLabel, ExpireLabel;
            public MirImageControl IconImage, SelectedImage;
            public bool Selected = false;

            Size IconArea = new Size(34, 30);

            public AuctionRow()
            {
                Size = new Size(376, 32);
                Sound = SoundList.ButtonA;
                BorderColour = Color.FromArgb(255, 224, 184, 96);
                BeforeDraw += AuctionRow_BeforeDraw;

                NameLabel = new MirLabel
                {
                    AutoSize = false,
                    Size = new Size(134, 20),
                    Location = new Point(38, 6),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    OutLine = true,
                    NotControl = true,
                    Parent = this,
                };

                PriceLabel = new MirLabel
                {
                    AutoSize = false,
                    Size = new Size(92, 20),
                    Location = new Point(174, 6),
                    DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                    OutLine = true,
                    NotControl = true,
                    Parent = this,
                };

                SellerLabel = new MirLabel
                {
                    AutoSize = false,
                    Size = new Size(102, 16),
                    Location = new Point(270, 1),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    OutLine = true,
                    NotControl = true,
                    Parent = this,
                };

                IconImage = new MirImageControl
                {
                    Index = 0,
                    Library = Libraries.Prguse,
                    Location = new Point(1, 1),
                    Parent = this,
                    Visible = false,
                };

                SelectedImage = new MirImageControl
                {
                    Parent = this,
                    DrawImage = false,
                    Visible = false,
                    NotControl = true
                };

                ExpireLabel = new MirLabel
                {
                    AutoSize = false,
                    Location = new Point(270, 16),
                    Size = new Size(104, 15),
                    Font = new Font(Settings.FontName, 7F),
                    ForeColour = UiKitSkin.MutedLabelColour,
                    OutLine = true,
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    Parent = this,
                    NotControl = true,
                };

                UpdateInterface();
            }

            protected internal override void DrawControl()
            {
                var r = DisplayRectangle;
                UiKit.DrawNineSlice(UiKit.DefaultTheme, Border ? "input_focus" : "inset", r.X, r.Y, r.Width, r.Height);
                if (Border)
                    DXManager.FillRect(new Rectangle(r.X + 3, r.Y + 3, Math.Max(1, r.Width - 6), Math.Max(1, r.Height - 6)), Color.FromArgb(62, 168, 124, 46));
                else if (MouseControl == this)
                    DXManager.FillRect(new Rectangle(r.X + 3, r.Y + 3, Math.Max(1, r.Width - 6), Math.Max(1, r.Height - 6)), Color.FromArgb(34, 152, 118, 56));
                UiKit.DrawNineSlice(UiThemeKind.OrnateBronze, Border ? "slot_selected" : "slot_bg", r.X + 2, r.Y + 1, IconArea.Width, IconArea.Height);
            }

            private void AuctionRow_BeforeDraw(object sender, EventArgs e)
            {
                UpdateInterface();
            }
            public void UpdateInterface()
            {
                if (Listing == null)
                {
                    IconImage.Visible = false;
                    return;
                }

                IconImage.Visible = true;

                if (Listing.Item.Count > 0)
                {
                    IconImage.Index = Listing.Item.Info.Image;
                    IconImage.Library = Libraries.Items;
                }
                else
                {
                    IconImage.Index = 540;
                    IconImage.Library = Libraries.Prguse;
                }

                IconImage.Location = new Point((IconArea.Width - IconImage.Size.Width) / 2, (IconArea.Height - IconImage.Size.Height) / 2);

                SellerLabel.Visible = Listing.ItemType == MarketItemType.Consign || Listing.ItemType == MarketItemType.Auction;
                ExpireLabel.Visible = Listing != null && (Listing.ItemType == MarketItemType.Consign || Listing.ItemType == MarketItemType.Auction);

                if (Listing == null) return;

                ExpireLabel.Text = string.Format("{0:dd/MM/yy HH:mm:ss}", Listing.ConsignmentDate.AddDays(Globals.ConsignmentLength));
            }
            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);

                SelectedImage = null;
                IconImage = null;

                Selected = false;
            }
            public void Clear()
            {
                Visible = false;
                NameLabel.Text = string.Empty;
                PriceLabel.Text = string.Empty;
                SellerLabel.Text = string.Empty;
            }
            public void Update(ClientAuction listing)
            {
                Listing = listing;
                Visible = true;
                NameLabel.Text = Listing.Item.FriendlyName;
                PriceLabel.Text = String.Format("{0:###,###,##0} {1}", Listing.Price, listing.ItemType == MarketItemType.Auction ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Bid) : "");

                NameLabel.ForeColour = GameScene.Scene.GradeNameColor(Listing.Item.Info.Grade);
                if (NameLabel.ForeColour == Color.Yellow)
                    NameLabel.ForeColour = Color.White;

                if (Listing.Price > 10000000) //10Mil
                    PriceLabel.ForeColour = Color.Red;
                else if (listing.Price > 1000000) //1Million
                    PriceLabel.ForeColour = Color.Orange;
                else if (listing.Price > 100000) //1Million
                    PriceLabel.ForeColour = Color.LawnGreen;
                else if (listing.Price > 10000) //1Million
                    PriceLabel.ForeColour = Color.DeepSkyBlue;
                else
                    PriceLabel.ForeColour = Color.White;


                SellerLabel.Text = Listing.Seller;
                SellerLabel.ForeColour = Color.White;

                if (UserMode)
                {
                    switch (Listing.Seller)
                    {
                        case "Sold":
                            SellerLabel.ForeColour = Color.Gold;
                            break;
                        case "Expired":
                            SellerLabel.ForeColour = Color.Red;
                            break;
                        case "Bid Met":
                            SellerLabel.ForeColour = Color.LawnGreen;
                            break;
                        default:
                            SellerLabel.ForeColour = Color.White;
                            break;
                    }
                }
                Visible = true;
            }
            protected override void OnMouseEnter()
            {
                if (Listing == null) return;

                base.OnMouseEnter();
                GameScene.Scene.CreateItemLabel(Listing.Item);
            }
            protected override void OnMouseLeave()
            {
                if (Listing == null) return;

                base.OnMouseLeave();
                GameScene.Scene.DisposeItemLabel();
                GameScene.HoverItem = null;
            }
        }
        #endregion

        public class Filter
        {
            public int Index { get; set; } = -1;
            public string Title { get; set; } = "";
            public ItemType? Type { get; set; } = ItemType.Nothing;
            public short MinShape { get; set; } = 0;
            public short MaxShape { get; set; } = short.MaxValue;

            public List<Filter> SubFilters = new List<Filter>();
        }
    }
}
