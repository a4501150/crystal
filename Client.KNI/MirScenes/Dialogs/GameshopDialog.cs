using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public sealed class GameShopDialog : MirImageControl
    {
        public GameShopViewer Viewer;
        public MirLabel PageNumberLabel, totalGold, totalCredits;
        public MirButton ALL, War, Sin, Tao, Wiz, Arch;
        public MirButton allItems, topItems, Deals, New;
        public MirButton CloseButton, PreviousButton, NextButton;
        public MirButton UpButton, DownButton, PositionBar;
        public MirCheckBox PaymentTypeGold, PaymentTypeCredit;


        public GameShopCell[] Grid;
        public MirLabel[] Filters = new MirLabel[22];
        List<String> CategoryList = new List<String>();
        List<GameShopItem> filteredShop = new List<GameShopItem>();
        List<GameShopItem> SearchResult = new List<GameShopItem>();
        public MirTextBox Search;
        public MirImageControl TitleLabel, FilterBackground;

        public string ClassFilter = "Show All";
        public string TypeFilter = "Show All";
        public string SectionFilter = "Show All";

        public int StartIndex = 0;
        public int Page = 0;
        public int CStartIndex = 0;
        public decimal maxPage;

        private MirStatBadge _creditBadge, _goldBadge;
        private int _gridBaseX, _gridBaseY;
        private int _catPosX, _catPosMinY, _catPosMaxY;

        public GameShopDialog()
        {
            GameScene.GameShopInfoList.Clear();
            const int w = 708, h = 492;
            Movable = true;
            Sort = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("元宝商城", "Game Shop"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            // Section filter tabs (row 1 left)
            allItems = UiKitSkin.CreateButton(this, new Point(c.X + 4, c.Y + 4), new Size(74, 24), UiKitSkin.L("全部商品", "All Items"), MirButtonVariant.Slim, () =>
            {
                SectionFilter = "Show All";
                ResetTabs();
                GetCategories();
            });
            topItems = UiKitSkin.CreateButton(this, new Point(c.X + 82, c.Y + 4), new Size(74, 24), UiKitSkin.L("热销推荐", "Top"), MirButtonVariant.Slim, () =>
            {
                SectionFilter = "TopItems";
                ResetTabs();
                GetCategories();
            });
            Deals = UiKitSkin.CreateButton(this, new Point(c.X + 160, c.Y + 4), new Size(74, 24), UiKitSkin.L("限时特惠", "Deals"), MirButtonVariant.Slim, () =>
            {
                SectionFilter = "DealItems";
                ResetTabs();
                GetCategories();
            });
            New = UiKitSkin.CreateButton(this, new Point(c.X + 238, c.Y + 4), new Size(74, 24), UiKitSkin.L("新品上架", "New"), MirButtonVariant.Slim, () =>
            {
                SectionFilter = "NewItems";
                ResetTabs();
                GetCategories();
            });

            // Search box (row 1 right)
            _ = new MirLabel
            {
                Parent = this,
                Location = new Point(c.Right - 224, c.Y + 7),
                Size = new Size(42, 18),
                Text = UiKitSkin.L("搜索:", "Find:"),
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
                NotControl = true,
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter
            };
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.Right - 178, c.Y + 5),
                Size = new Size(174, 22),
                NotControl = true
            };
            Search = new MirTextBox
            {
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.WarmBodyColour,
                Parent = this,
                Size = new Size(164, 18),
                Location = new Point(c.Right - 173, c.Y + 7),
                Font = new Font(Settings.FontName, 8.5F),
                MaxLength = 23,
                CanLoseFocus = true,
            };
            Search.TextBox.KeyUp += (o, e) => GetCategories();

            // Row 2: Category heading + Class filter tabs
            _ = new MirLabel
            {
                Parent = this,
                Location = new Point(c.X + 8, c.Y + 34),
                Size = new Size(124, 18),
                Text = UiKitSkin.L("商品分类", "Categories"),
                ForeColour = UiKitSkin.GoldTitleColour,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                OutLine = true,
                NotControl = true,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter
            };

            int cx = c.X + 142;
            int cy = c.Y + 32;
            ALL = UiKitSkin.CreateButton(this, new Point(cx, cy), new Size(56, 22), UiKitSkin.L("全职业", "All"), MirButtonVariant.Slim, () =>
            {
                ClassFilter = "Show All";
                TypeFilter = "Show All";
                GetCategories();
                ResetClass();
            });
            War = UiKitSkin.CreateButton(this, new Point(cx + 60, cy), new Size(52, 22), UiKitSkin.L("战士", "War"), MirButtonVariant.Slim, () =>
            {
                ClassFilter = "Warrior";
                TypeFilter = "Show All";
                GetCategories();
                ResetClass();
            });
            Wiz = UiKitSkin.CreateButton(this, new Point(cx + 116, cy), new Size(52, 22), UiKitSkin.L("法师", "Wiz"), MirButtonVariant.Slim, () =>
            {
                ClassFilter = "Wizard";
                TypeFilter = "Show All";
                GetCategories();
                ResetClass();
            });
            Tao = UiKitSkin.CreateButton(this, new Point(cx + 172, cy), new Size(52, 22), UiKitSkin.L("道士", "Tao"), MirButtonVariant.Slim, () =>
            {
                ClassFilter = "Taoist";
                TypeFilter = "Show All";
                GetCategories();
                ResetClass();
            });
            Sin = UiKitSkin.CreateButton(this, new Point(cx + 228, cy), new Size(52, 22), UiKitSkin.L("刺客", "Sin"), MirButtonVariant.Slim, () =>
            {
                ClassFilter = "Assassin";
                TypeFilter = "Show All";
                GetCategories();
                ResetClass();
            });
            Arch = UiKitSkin.CreateButton(this, new Point(cx + 284, cy), new Size(52, 22), UiKitSkin.L("弓手", "Arch"), MirButtonVariant.Slim, () =>
            {
                ClassFilter = "Archer";
                TypeFilter = "Show All";
                GetCategories();
                ResetClass();
            });

            // Pagination controls on Row 2 right
            PreviousButton = UiKitSkin.CreateButton(this, new Point(c.Right - 134, cy), new Size(28, 22), "◀", MirButtonVariant.Slim, () =>
            {
                Page--;
                if (Page < 0) Page = 0;
                StartIndex = Grid.Length * Page;
                UpdateShop();
            });
            PageNumberLabel = new MirLabel
            {
                Text = "1 / 1",
                Parent = this,
                Size = new Size(70, 22),
                Location = new Point(c.Right - 104, cy),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                NotControl = true,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
            };
            NextButton = UiKitSkin.CreateButton(this, new Point(c.Right - 32, cy), new Size(28, 22), "▶", MirButtonVariant.Slim, () =>
            {
                Page++;
                if ((Page + 1) > maxPage) Page--;
                StartIndex = Grid.Length * Page;
                UpdateShop();
            });

            // Left category list inset + scrollbar
            int bodyY = c.Y + 58;
            int bodyH = c.Height - 62;
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, bodyY),
                Size = new Size(132, bodyH),
                NotControl = true
            };
            FilterBackground = new MirImageControl
            {
                Parent = this,
                DrawImage = false,
                Location = new Point(c.X + 4, bodyY),
                Size = new Size(116, bodyH),
            };
            FilterBackground.MouseWheel += FilterScrolling;

            _catPosX = c.X + 118;
            _catPosMinY = bodyY + 20;
            _catPosMaxY = bodyY + bodyH - 36;

            UpButton = UiKitSkin.CreateButton(this, new Point(_catPosX, bodyY + 2), new Size(16, 16), "▲", MirButtonVariant.Slim, () =>
            {
                if (CStartIndex <= 0) return;
                CStartIndex--;
                SetCategories();
                UpdatePositionBar();
            });
            DownButton = UiKitSkin.CreateButton(this, new Point(_catPosX, bodyY + bodyH - 18), new Size(16, 16), "▼", MirButtonVariant.Slim, () =>
            {
                if (CStartIndex + 22 >= CategoryList.Count) return;
                CStartIndex++;
                SetCategories();
                UpdatePositionBar();
            });
            PositionBar = UiKitSkin.CreateButton(this, new Point(_catPosX, _catPosMinY), new Size(16, 18), "", MirButtonVariant.Slim);
            PositionBar.Movable = true;
            PositionBar.Sound = SoundList.None;
            PositionBar.OnMoving += PositionBar_OnMoving;

            // Right product grid container
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 140, bodyY),
                Size = new Size(c.Width - 144, bodyH),
                NotControl = true
            };
            _gridBaseX = c.X + 148;
            _gridBaseY = bodyY + 12;

            Grid = new GameShopCell[4 * 2];
            for (int x = 0; x < 4; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    int idx = 4 * y + x;
                    Grid[idx] = new GameShopCell
                    {
                        Size = new Size(125, 146),
                        Location = new Point(_gridBaseX + (x * 132), _gridBaseY + (y * 158)),
                        Visible = true,
                        Parent = this,
                    };
                }
            }

            // Category filter rows
            for (int i = 0; i < Filters.Length; i++)
            {
                Filters[i] = new MirLabel
                {
                    Parent = this,
                    Size = new Size(108, 16),
                    Location = new Point(c.X + 10, bodyY + 6 + (15 * i)),
                    Text = "",
                    ForeColour = UiKitSkin.MutedLabelColour,
                    OutLine = true,
                    Font = new Font(Settings.FontName, 7.5F),
                };
                Filters[i].Click += (o, e) =>
                {
                    MirLabel lab = (MirLabel)o;
                    if (string.IsNullOrEmpty(lab.Text)) return;
                    TypeFilter = lab.Text;
                    Page = 0;
                    StartIndex = 0;
                    UpdateShop();
                    for (int p = 0; p < Filters.Length; p++)
                    {
                        Filters[p].ForeColour = Filters[p].Text == lab.Text ? UiKitSkin.GoldTitleColour : UiKitSkin.MutedLabelColour;
                    }
                };
                Filters[i].MouseEnter += (o, e) =>
                {
                    MirLabel lab = (MirLabel)o;
                    for (int p = 0; p < Filters.Length; p++)
                    {
                        if (Filters[p].Text == lab.Text && Filters[p].ForeColour != UiKitSkin.GoldTitleColour)
                            Filters[p].ForeColour = UiKitSkin.WarmBodyColour;
                    }
                };
                Filters[i].MouseLeave += (o, e) =>
                {
                    MirLabel lab = (MirLabel)o;
                    for (int p = 0; p < Filters.Length; p++)
                    {
                        if (Filters[p].Text == lab.Text && Filters[p].ForeColour != UiKitSkin.GoldTitleColour)
                            Filters[p].ForeColour = UiKitSkin.MutedLabelColour;
                    }
                };
                Filters[i].MouseWheel += FilterScrolling;
            }

            // Footer: Payment toggles on left, Gold + 元宝 (account-bound Credit) badges in bottom-right
            PaymentTypeGold = UiKitSkin.CreateCheckBox(this, new Point(f.X + 8, f.Y + 3), new Size(108, 18),
                GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BuyWithGold), true);
            PaymentTypeGold.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BuyItemsWithGold);
            PaymentTypeGold.Click += PType_Clicked;

            PaymentTypeCredit = UiKitSkin.CreateCheckBox(this, new Point(f.X + 124, f.Y + 3), new Size(108, 18),
                GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BuyWithCredits), false);
            PaymentTypeCredit.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BuyItemsWithCredits);
            PaymentTypeCredit.Click += PType_Clicked;

            _goldBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(f.Right - 300, f.Y + 2),
                Size = new Size(144, 20),
                Text = UiKitSkin.L("金币  0", "Gold  0")
            };
            _creditBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Credit,
                Location = new Point(f.Right - 150, f.Y + 2),
                Size = new Size(144, 20),
                Text = UiKitSkin.L("元宝  0", "Credits  0")
            };

            // Hidden legacy label fields kept for compatibility
            totalGold = new MirLabel { Parent = this, Visible = false, NotControl = true };
            totalCredits = new MirLabel { Parent = this, Visible = false, NotControl = true };

            Viewer = new GameShopViewer();
        }

        private void PType_Clicked(object sender, EventArgs e)
        {
            if (sender == PaymentTypeCredit)
                RefreshPayType(0);
            else if (sender == PaymentTypeGold)
                RefreshPayType(1);
        }

        private void RefreshPayType(int idx)
        {
            switch (idx)
            {
                case 0: //  Credits
                    PaymentTypeCredit.Checked = true;
                    PaymentTypeGold.Checked = false;
                    break;
                case 1: //  Gold
                    PaymentTypeGold.Checked = true;
                    PaymentTypeCredit.Checked = false;
                    break;
            }
        }


        public override void Hide()
        {
            if (!Visible) return;
            Viewer.Visible = false;
            Visible = false;
        }
        public override void Show()
        {
            if (Visible) return;
            Visible = true;
            ClassFilter = GameScene.User.Class.ToString();
            SectionFilter = "Show All";
            ResetTabs();
            ResetClass();
            GetCategories();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            Search.Dispose();
            Search = null;

            PageNumberLabel = null;
            totalGold = null;
            totalCredits = null;
            ALL = null;
            War = null;
            Sin = null;
            Tao = null;
            Wiz = null;
            Arch = null;
            allItems = null;
            topItems = null;
            Deals = null;
            New = null;

            CloseButton = null;
            PreviousButton = null;
            NextButton = null;

            UpButton = null;
            DownButton = null;
            PositionBar = null;

            Grid = null;
            Filters = null;
            FilterBackground = null;

            Viewer.Dispose();

            CategoryList.Clear();
            filteredShop.Clear();
            SearchResult.Clear();
        }

        public void Process()
        {
            string credStr = GameScene.Credit.ToString("###,###,##0");
            string goldStr = GameScene.Gold.ToString("###,###,##0");
            totalCredits.Text = credStr;
            totalGold.Text = goldStr;
            if (_creditBadge != null) _creditBadge.Text = UiKitSkin.L($"元宝  {credStr}", $"Credits  {credStr}");
            if (_goldBadge != null) _goldBadge.Text = UiKitSkin.L($"金币  {goldStr}", $"Gold  {goldStr}");
        }


        public void FilterScrolling(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (CStartIndex == 0 && count >= 0) return;
            if (CStartIndex == CategoryList.Count - 1 && count <= 0) return;
            if (CategoryList.Count <= 22) return;

            CStartIndex -= count;

            if (CStartIndex < 0) CStartIndex = 0;
            if (CStartIndex + 22 > CategoryList.Count - 1) CStartIndex = CategoryList.Count - 22;

            SetCategories();

            UpdatePositionBar();

        }

        private void UpdatePositionBar()
        {
            if (CategoryList.Count <= 22)
            {
                PositionBar.Location = new Point(_catPosX, _catPosMinY);
                return;
            }

            int span = Math.Max(1, _catPosMaxY - _catPosMinY);
            int interval = Math.Max(1, span / (CategoryList.Count - 22));

            int y = _catPosMinY + (CStartIndex * interval);
            if (y >= _catPosMaxY) y = _catPosMaxY;
            if (y <= _catPosMinY) y = _catPosMinY;

            PositionBar.Location = new Point(_catPosX, y);
        }

        void PositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            int y = PositionBar.Location.Y;
            if (y >= _catPosMaxY) y = _catPosMaxY;
            if (y <= _catPosMinY) y = _catPosMinY;

            if (CategoryList.Count > 22)
            {
                int location = y - _catPosMinY;
                int interval = Math.Max(1, (_catPosMaxY - _catPosMinY) / (CategoryList.Count - 22));
                CStartIndex = Math.Max(0, Math.Min(CategoryList.Count - 22, (int)Math.Floor((double)location / interval)));
                SetCategories();
            }

            PositionBar.Location = new Point(_catPosX, y);
        }

        public void ResetTabs()
        {
            allItems.UiKitSelected = SectionFilter == "Show All";
            topItems.UiKitSelected = SectionFilter == "TopItems";
            Deals.UiKitSelected = SectionFilter == "DealItems";
            New.UiKitSelected = SectionFilter == "NewItems";
        }

        public void ResetClass()
        {
            ALL.UiKitSelected = ClassFilter == "Show All";
            War.UiKitSelected = ClassFilter == "Warrior";
            Sin.UiKitSelected = ClassFilter == "Assassin";
            Tao.UiKitSelected = ClassFilter == "Taoist";
            Wiz.UiKitSelected = ClassFilter == "Wizard";
            Arch.UiKitSelected = ClassFilter == "Archer";
        }

        public void GetCategories()
        {
            TypeFilter = "Show All";
            Page = 0;
            StartIndex = 0;
            List<GameShopItem> shopList;

            if (Search.TextBox.Text != "")
                shopList = GameScene.GameShopInfoList.Where(f => f.Info.FriendlyName.ToLower().Contains(Search.TextBox.Text.ToLower())).ToList();
            else
                shopList = GameScene.GameShopInfoList;

            CategoryList.Clear();
            PositionBar.Location = new Point(_catPosX, _catPosMinY);
            CategoryList.Add("Show All");

            for (int i = 0; i < shopList.Count; i++)
            {
                if (!CategoryList.Contains(shopList[i].Category) && shopList[i].Category != "")
                {
                    if (shopList[i].Class == ClassFilter || shopList[i].Class == "All" || ClassFilter == "Show All")
                    {
                        if (SectionFilter == "Show All" || SectionFilter == "TopItems" && shopList[i].TopItem || SectionFilter == "DealItems" && shopList[i].Deal || SectionFilter == "NewItems" && shopList[i].Date > CMain.Now.AddDays(-7))
                            CategoryList.Add(shopList[i].Category);
                    }

                }
            }
            Filters[0].ForeColour = Color.FromArgb(230, 200, 160);
            CStartIndex = 0;
            SetCategories();
            UpdateShop();
        }

        public void SetCategories()
        {
            for (int i = 0; i < Filters.Length; i++)
            {
                if (i < CategoryList.Count)
                {
                    Filters[i].Text = CategoryList[i + CStartIndex];
                    Filters[i].ForeColour = Filters[i].Text == TypeFilter ? Color.FromArgb(230, 200, 160) : Color.Gray;
                    Filters[i].NotControl = false;
                }
                else
                {
                    Filters[i].Text = "";
                    Filters[i].NotControl = true;
                }
            }

        }
        public void UpdateShop()
        {
            List<GameShopItem> ShopList;

            if (Search.TextBox.Text != "")
                ShopList = GameScene.GameShopInfoList.Where(f => f.Info.FriendlyName.ToLower().Contains(Search.TextBox.Text.ToLower())).ToList();
            else
                ShopList = GameScene.GameShopInfoList;

            for (int i = 0; i < Grid.Length; i++)
            {
                if (Grid[i] != null) Grid[i].Dispose();
                Grid[i].Item = null;
            };


            filteredShop.Clear();

            for (int i = 0; i < ShopList.Count; i++)
            {
                if (ShopList[i].Class == ClassFilter || ShopList[i].Class == "All" || ClassFilter == "Show All")
                    if (ShopList[i].Category == TypeFilter || TypeFilter == "Show All")
                    {
                        if (SectionFilter == "Show All" || SectionFilter == "TopItems" && ShopList[i].TopItem || SectionFilter == "DealItems" && ShopList[i].Deal || SectionFilter == "NewItems" && ShopList[i].Date > CMain.Now.AddDays(-7))
                            filteredShop.Add(ShopList[i]);
                    }
            }


            maxPage = ((decimal)filteredShop.Count / 8);
            maxPage = Math.Ceiling(maxPage);
            if (maxPage < 1) maxPage = 1;

            PageNumberLabel.Text = (Page + 1) + " / " + maxPage;

            int maxIndex = filteredShop.Count - 1;

            if (StartIndex > maxIndex) StartIndex = maxIndex;
            if (StartIndex < 0) StartIndex = 0;

            filteredShop = filteredShop.OrderBy(e => e.Info.FriendlyName).ToList();

            for (int i = 0; i < Grid.Length; i++)
            {
                if (i + StartIndex >= filteredShop.Count) break;

                if (Grid[i] != null) Grid[i].Dispose();

                Grid[i] = new GameShopCell
                {
                    Visible = true,
                    Item = filteredShop[i + StartIndex],
                    Size = new Size(125, 146),
                    Location = i < 4 ? new Point(_gridBaseX + (i * 132), _gridBaseY) : new Point(_gridBaseX + ((i - 4) * 132), _gridBaseY + 158),
                    Parent = this,
                };
            }

            GameScene.Scene.GameShopDialog.Viewer.Visible = false;

        }

    }
}
