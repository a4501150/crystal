using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirScenes;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirControls
{
    public sealed class GameShopCell : MirImageControl
    {
        public MirLabel nameLabel, typeLabel, goldLabel, gpLabel, stockLabel, StockLabel, countLabel;
        public GameShopItem Item;
        public UserItem ShowItem;
        Rectangle ItemDisplayArea;
        public MirSkinButton BuyItem, PreviewItem;
        public MirImageControl ViewerBackground;
        public byte Quantity = 1;
        public MirSkinButton quantityUp, quantityDown;
        public MirLabel quantity;
        public GameShopViewer Viewer;

        public GameShopCell()
        {
            Size = new Size(125, 146);
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiKit.DefaultTheme, "inset", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
                UiKit.DrawNineSlice(UiKit.DefaultTheme, "slot_bg", DisplayLocation.X + 9, DisplayLocation.Y + 34, 40, 36);
            };

            MouseLeave += (o, e) =>
            {
                GameScene.Scene?.DisposeItemLabel();
                GameScene.HoverItem = null;
                ShowItem = null;
            };

            nameLabel = new MirLabel
            {
                Size = new Size(117, 17),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Location = new Point(4, 8),
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKit.GoldTitleColour,
                OutLine = true,
            };

            gpLabel = new MirLabel
            {
                Size = new Size(110, 18),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Location = new Point(8, 78),
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKit.CreditValueColour,
                OutLine = true,
            };

            goldLabel = new MirLabel
            {
                Size = new Size(110, 18),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Location = new Point(8, 97),
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = UiKit.GoldValueColour,
                OutLine = true,
            };

            StockLabel = new MirLabel
            {
                Size = new Size(44, 16),
                Location = new Point(53, 35),
                Parent = this,
                NotControl = true,
                ForeColour = UiKit.MutedLabelColour,
                OutLine = true,
                Font = new Font(Settings.FontName, 7F),
                Text = UiKit.L("库存:", "Stock:")
            };

            stockLabel = new MirLabel
            {
                Size = new Size(26, 16),
                DrawFormat = TextFormatFlags.HorizontalCenter,
                Location = new Point(94, 35),
                Parent = this,
                NotControl = true,
                ForeColour = UiKit.WarmBodyColour,
                OutLine = true,
                Font = new Font(Settings.FontName, 7F),
            };

            countLabel = new MirLabel
            {
                Size = new Size(30, 16),
                DrawFormat = TextFormatFlags.Right,
                Location = new Point(16, 56),
                Parent = this,
                NotControl = true,
                ForeColour = UiKit.GoldValueColour,
                OutLine = true,
                Font = new Font(Settings.FontName, 7F, FontStyle.Bold),
            };

            BuyItem = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(46, 120), Size = new Size(72, 20), Text = UiKit.L("购 买", "Buy") };
            BuyItem.Click += (o, e) => BuyProduct();

            PreviewItem = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(6, 120), Size = new Size(36, 20), Text = UiKit.L("试", "Try"), Visible = false };
            PreviewItem.Click += (o, e) =>
            {
                GameScene.Scene.GameShopDialog.Viewer.Dispose();
                GameScene.Scene.GameShopDialog.Viewer = new GameShopViewer
                {
                    Parent = GameScene.Scene.GameShopDialog,
                    Visible = true,
                    Location = this.Location.X < 350 ? new Point(416, 115) : new Point(151, 115),
                };
                GameScene.Scene.GameShopDialog.Viewer.ViewerItem = Item;
                GameScene.Scene.GameShopDialog.Viewer.UpdateViewer();
            };

            quantityDown = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(53, 53), Size = new Size(18, 17), Text = "−" };
            quantityDown.Click += (o, e) =>
            {
                if (CMain.Shift) Quantity -= 10;
                else Quantity--;
                if (Quantity <= 1 || Quantity > 99) Quantity = 1;
            };

            quantityUp = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(99, 53), Size = new Size(18, 17), Text = "+" };
            quantityUp.Click += (o, e) =>
            {
                if (CMain.Shift) Quantity += 10;
                else Quantity++;
                if (((decimal)(Quantity * Item.Count) / Item.Info.StackSize) > 5) Quantity = ((5 * Item.Info.StackSize) / Item.Count) > 99 ? (byte)99 : (byte)((5 * Item.Info.StackSize) / Item.Count);
                if (Quantity >= 99) Quantity = 99;
                if (Item.Stock != 0 && Quantity > Item.Stock) Quantity = (byte)Item.Stock;
            };

            quantity = new MirLabel
            {
                Size = new Size(20, 13),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Location = new Point(74, 56),
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 8F),
            };



        }

        public void BuyProduct()
        {
            uint CreditCost;
            uint GoldCost;
            MirMessageBox messageBox;
            int pType = -1;
            if (GameScene.Scene.GameShopDialog.PaymentTypeCredit.Checked && Item.CanBuyCredit)
            {
                pType = 0;
            }
            else if (GameScene.Scene.GameShopDialog.PaymentTypeGold.Checked && Item.CanBuyGold)
            {
                pType = 1;
            }
            if (pType == -1)
            {
                GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouMustSelectPaymentType), ChatType.System);
                return;
            }
            switch (pType)
            {
                case 0: //  Credit
                    if (Item.CreditPrice * Quantity <= GameScene.Credit)
                    {
                        CreditCost = Item.CreditPrice * Quantity;
                        messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ConfirmBuyItemCredits), Item.Info.FriendlyName, Quantity, CreditCost, Item.Count), MirMessageBoxButtons.YesNo);
                        messageBox.YesButton.Click += (o, e) => Network.Enqueue(new C.GameshopBuy { GIndex = Item.GIndex, Quantity = Quantity, PType = pType });
                        messageBox.NoButton.Click += (o, e) => { };
                        messageBox.Show();
                    }
                    else
                        GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouCantAffordSelectedItem), ChatType.System);
                    break;
                case 1: //  Gold
                    if (Item.GoldPrice * Quantity <= GameScene.Gold)
                    {
                        GoldCost = Item.GoldPrice * Quantity;
                        messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ConfirmPurchaseItemGold), Item.Info.FriendlyName, Quantity, GoldCost, Item.Count), MirMessageBoxButtons.YesNo);
                        messageBox.YesButton.Click += (o, e) => Network.Enqueue(new C.GameshopBuy { GIndex = Item.GIndex, Quantity = Quantity, PType = pType });
                        messageBox.NoButton.Click += (o, e) => { };
                        messageBox.Show();
                    }
                    else
                        GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouCantAffordSelectedItem), ChatType.System);
                    break;
                default:

                    return;
            }
        }

        public override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (GameScene.HoverItem != null && (Item.Info.Index != GameScene.HoverItem.Info.Index))
            {
                GameScene.Scene.DisposeItemLabel();
                GameScene.HoverItem = null;
                ShowItem = null;
            }

            if (ShowItem == null && ItemDisplayArea.Contains(CMain.UiMPoint))
            {
                ShowItem = new UserItem(Item.Info) { MaxDura = Item.Info.Durability, CurrentDura = Item.Info.Durability, Count = Item.Count };
                GameScene.Scene.CreateItemLabel(ShowItem);
            }
            else if (ShowItem != null && !ItemDisplayArea.Contains(CMain.UiMPoint))
            {
                GameScene.Scene.DisposeItemLabel();
                GameScene.HoverItem = null;
                ShowItem = null;
            }
        }

        public void UpdateText()
        {
            nameLabel.Text = Item.Info.FriendlyName;
            nameLabel.Text = nameLabel.Text.Length > 17 ? nameLabel.Text.Substring(0, 17) : nameLabel.Text;
            nameLabel.ForeColour = GameScene.Scene.GradeNameColor(Item.Info.Grade);
            if (Item.CanBuyGold)
                goldLabel.Text = (Item.GoldPrice * Quantity).ToString("###,###,##0");
            if (Item.CanBuyCredit)
                gpLabel.Text = (Item.CreditPrice * Quantity).ToString("###,###,##0");
            if (Item.Stock >= 99) stockLabel.Text = "99+";
            if (Item.Stock == 0) stockLabel.Text = "∞";
            else stockLabel.Text = Item.Stock.ToString();
            countLabel.Text = Item.Count.ToString();

            if (Item.Info.Type == ItemType.Mount || Item.Info.Type == ItemType.Weapon || Item.Info.Type == ItemType.Armour || Item.Info.Type == ItemType.Transform)
            {
                PreviewItem.Visible = true;
                BuyItem.Location = new Point(75, 122);
            }
        }

        protected internal override void DrawControl()
        {
            
            base.DrawControl();

            if (Item == null) return;

            UpdateText();

            Size size = Libraries.Items.GetTrueSize(Item.Info.Image);
            Point offSet = new Point((32 - size.Width) / 2, (32 - size.Height) / 2);

            Libraries.Items.Draw(Item.Info.Image, offSet.X + DisplayLocation.X + 12, offSet.Y + DisplayLocation.Y + 40);
            ItemDisplayArea = new Rectangle(new Point(offSet.X + DisplayLocation.X + 12, offSet.Y + DisplayLocation.Y + 40), size);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            Item = null;
            GameScene.HoverItem = null;
            ShowItem = null;
        }

    }

    public sealed class GameShopViewer : MirWindowFrame
    {

        public MirAnimatedControl PreviewImage, WeaponImage, WeaponImage2, MountImage;

        public int StartIndex = 0;
        public int Direction = 6;
        public GameShopItem ViewerItem;

        public MirSkinButton RightDirection, LeftDirection, CloseButton;


        public GameShopViewer()
        {
            const int w = 262, h = 294;
            FooterStyle = WindowFooterStyle.HeavyBarClean;
            ShowHeader = true;
            ShowWatermark = false;
            ShowCloseButton = true;
            Title = UiKit.L("外观预览", "Preview");
            Size = new Size(w, h);
            Location = new Point(405, 108);
            CloseClicked += (o, e) => Visible = false;
            BeforeDraw += GameShopViewer_BeforeDraw;

            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            WeaponImage = new MirAnimatedControl
            {
                Animated = false,
                Location = new Point(105, 160),
                AnimationCount = 6,
                AnimationDelay = 150,
                Index = 0,
                Library = Libraries.Prguse,
                Loop = true,
                Parent = this,
                UseOffSet = true,
                NotControl = true,
            };
            WeaponImage2 = new MirAnimatedControl
            {
                Animated = false,
                Location = new Point(105, 160),
                AnimationCount = 6,
                AnimationDelay = 150,
                Index = 0,
                Library = Libraries.Prguse,
                Loop = true,
                Parent = this,
                UseOffSet = true,
                NotControl = true,
            };
            MountImage = new MirAnimatedControl
            {
                Animated = false,
                Location = new Point(105, 160),
                AnimationCount = 8,
                AnimationDelay = 150,
                Index = 0,
                Library = Libraries.Prguse,
                Loop = true,
                Parent = this,
                UseOffSet = true,
                NotControl = true,
            };

            PreviewImage = new MirAnimatedControl
            {
                Animated = false,
                Location = new Point(105, 160),
                AnimationCount = 6,
                AnimationDelay = 150,
                Index = 0,
                Library = Libraries.Prguse,
                Loop = true,
                Parent = this,
                UseOffSet = true,
                NotControl = true,
            };

            RightDirection = new MirSkinButton
            {
                Variant = MirButtonVariant.Slim,
                Parent = this,
                Location = new Point(156, 260),
                Size = new Size(34, 20),
                Text = "▶",
            };
            RightDirection.Click += (o, e) =>
            {
                Direction++;
                if (Direction > 8) Direction = 1;

                UpdateViewer();
            };

            LeftDirection = new MirSkinButton
            {
                Variant = MirButtonVariant.Slim,
                Parent = this,
                Location = new Point(72, 260),
                Size = new Size(34, 20),
                Text = "◀",
            };
            LeftDirection.Click += (o, e) =>
            {
                Direction--;
                if (Direction == 0) Direction = 8;

                UpdateViewer();
            };

        }

        public void UpdateViewer()
        {
            this.Visible = true;
            if (ViewerItem.Info.Type == ItemType.Weapon) DrawWeapon();
            if (ViewerItem.Info.Type == ItemType.Armour) DrawArmour();
            if (ViewerItem.Info.Type == ItemType.Mount) DrawMount();
            if (ViewerItem.Info.Type == ItemType.Transform) DrawTransform();
        }

        private void GameShopViewer_BeforeDraw(object sender, EventArgs e)
        {
            BringToFront();
        }

        private void DrawMount()
        {
            WeaponImage.Visible = false;
            WeaponImage2.Visible = false;
            if (GameScene.User.Equipment[(int)EquipmentSlot.Armour] != null)
                PreviewImage.Library = Libraries.CArmours[GameScene.User.Equipment[(int)EquipmentSlot.Armour].Info.Shape];
            else
                PreviewImage.Library = Libraries.CArmours[0];

            if (GameScene.User.Gender == MirGender.Male)
                PreviewImage.Index = 448 + (8 * (Direction - 1));
            else
                PreviewImage.Index = 1256 + (8 * (Direction - 1));

            PreviewImage.AnimationCount = 8;
            

            MountImage.Library = Libraries.Mounts[ViewerItem.Info.Shape];
            MountImage.Index = 32 + (8 * (Direction - 1));

            PreviewImage.Animated = true;
            MountImage.Animated = true;

            MountImage.Visible = true;
        }

        private void DrawWeapon()
        {
            MountImage.Visible = false;

            if (GameScene.User.Equipment[(int)EquipmentSlot.Armour] != null)
                PreviewImage.Library = Libraries.CArmours[GameScene.User.Equipment[(int)EquipmentSlot.Armour].Info.Shape];
            else
                PreviewImage.Library = Libraries.CArmours[0];

            if (GameScene.User.Gender == MirGender.Male)
                PreviewImage.Index = 32 + (6 * (Direction - 1));
            else
                PreviewImage.Index = 840 + (6 * (Direction - 1));




            if (Direction > 1 && Direction < 5)
                WeaponImage.BringToFront();
            else
                PreviewImage.BringToFront();


            if (ViewerItem.Info.Shape >= 100 && ViewerItem.Info.Shape <= 199)
            {
                WeaponImage.Library = Libraries.AWeaponsR[ViewerItem.Info.Shape - 100];
                WeaponImage2.Library = Libraries.AWeaponsL[ViewerItem.Info.Shape - 100];
                WeaponImage2.Visible = true;
                WeaponImage2.Index = 32 + (6 * (Direction - 1));

                if (Direction >= 2 && Direction <= 3)
                {
                    WeaponImage2.BringToFront();
                    PreviewImage.BringToFront();
                    WeaponImage.BringToFront();
                }
                else if (Direction == 8 || Direction == 7)
                {
                    WeaponImage.BringToFront();
                    PreviewImage.BringToFront();
                    WeaponImage2.BringToFront();
                }
                else
                {
                    WeaponImage.BringToFront();
                    PreviewImage.BringToFront();
                }

            }
            else
            {
                WeaponImage2.Visible = false;

            }
            if (ViewerItem.Info.Shape >= 200)
            {
                WeaponImage.Library = Libraries.ARWeapons[ViewerItem.Info.Shape - 200];
                if (Direction >= 6 && Direction <= 8)
                {
                    PreviewImage.BringToFront();
                    WeaponImage.BringToFront();
                }
                    
            }
            
            if (ViewerItem.Info.Shape < 100) WeaponImage.Library = Libraries.CWeapons[ViewerItem.Info.Shape];


            WeaponImage.Index = 32 + (6 * (Direction - 1));

            PreviewImage.AnimationCount = 6;
            PreviewImage.Animated = true;
            WeaponImage2.Animated = true;
            WeaponImage.Animated = true;

            WeaponImage.Visible = true;
        }

        private void DrawArmour()
        {
            WeaponImage.Visible = false;
            WeaponImage2.Visible = false;
            MountImage.Visible = false;

            if (ViewerItem.Info.RequiredGender == RequiredGender.Male)
                PreviewImage.Index = 32 + (6 * (Direction - 1));
            else
                PreviewImage.Index = 840 + (6 * (Direction - 1));

            PreviewImage.Library = Libraries.CArmours[ViewerItem.Info.Shape];
            PreviewImage.AnimationCount = 6;
            PreviewImage.Animated = true;
            
        }

        private void DrawTransform()
        {
            WeaponImage.Visible = false;
            WeaponImage2.Visible = false;
            MountImage.Visible = false;

            PreviewImage.Index = 32 + (6 * (Direction - 1));

            PreviewImage.Library = Libraries.Transform[ViewerItem.Info.Shape];
            PreviewImage.AnimationCount = 6;
            PreviewImage.Animated = true;

        }

        private void DrawMask()
        {


        }

    }
}
