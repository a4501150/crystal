using Client.MirGraphics;
using Client.MirScenes;
using Client.MirUi;
using SlimDX;

namespace Client.MirControls
{
    public sealed class MirGoodsCell : MirControl
    {
        public UserItem Item;

        public MirLabel NameLabel, StatLabel, PriceLabel, CountLabel;
        public bool UsePearls = false;
        public bool Recipe = false;

        public bool MultipleAvailable = false;
        public MirImageControl NewIcon;

        public MirGoodsCell()
        {
            Size = new Size(422, 39);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            BorderColour = Color.FromArgb(230, 218, 178, 92);

            NameLabel = new MirLabel
            {
                AutoSize = false,
                Parent = this,
                NotControl = true,
                Location = new Point(48, 3),
                Size = new Size(210, 17),
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(236, 236, 240),
                OutLine = true,
            };

            StatLabel = new MirLabel
            {
                AutoSize = false,
                Parent = this,
                NotControl = true,
                Location = new Point(48, 21),
                Size = new Size(240, 15),
                Font = new Font(Settings.FontName, 7.2F),
                ForeColour = Color.FromArgb(174, 178, 188),
                OutLine = true,
            };

            CountLabel = new MirLabel
            {
                AutoSize = false,
                Parent = this,
                NotControl = true,
                DrawControlTexture = false,
                Location = new Point(6, 20),
                Size = new Size(32, 14),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.Bottom,
                Font = new Font(Settings.FontName, 7F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 240, 168),
                OutLine = true,
            };

            PriceLabel = new MirLabel
            {
                AutoSize = false,
                Parent = this,
                NotControl = true,
                Location = new Point(Size.Width - 122, 10),
                Size = new Size(112, 18),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 216, 112),
                OutLine = true,
            };

            NewIcon = new MirImageControl
            {
                Index = 550,
                Library = Libraries.Prguse,
                Parent = this,
                Location = new Point(Size.Width - 138, 10),
                NotControl = true,
                Visible = false
            };

            BeforeDraw += (o, e) => Update();
            AfterDraw += (o, e) => DrawItem();
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            if (PriceLabel != null)
                PriceLabel.Location = new Point(Math.Max(140, Size.Width - 122), 10);
            if (NameLabel != null)
                NameLabel.Size = new Size(Math.Max(90, Size.Width - 178), 17);
            if (StatLabel != null)
                StatLabel.Size = new Size(Math.Max(90, Size.Width - 178), 15);
            if (NewIcon != null)
                NewIcon.Location = new Point(Math.Max(120, Size.Width - 138), 10);
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X, y = DisplayLocation.Y;
            bool hovered = MouseControl == this || (MouseControl != null && MouseControl.Parent == this);
            UiKit.DrawNineSlice(UiKit.DefaultTheme, Border ? "input_focus" : "inset", x, y, Size.Width, Size.Height);
            if (Border)
            {
                DXManager.FillRect(new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)), Color.FromArgb(62, 168, 124, 46));
            }
            else if (hovered)
            {
                DXManager.FillRect(new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)), Color.FromArgb(34, 152, 118, 56));
            }
            UiKit.DrawNineSlice(UiKit.DefaultTheme, "slot_bg", x + 4, y + 2, 36, Math.Max(30, Size.Height - 4));
            base.DrawControl();
        }

        private static string BuildStatSummary(UserItem item)
        {
            var info = item?.Info;
            if (info == null) return string.Empty;

            var parts = new List<string>(3);
            if (info.Stats[Stat.MaxDC] > 0) parts.Add(UiKit.L($"攻击 {info.Stats[Stat.MinDC]}-{info.Stats[Stat.MaxDC]}", $"DC {info.Stats[Stat.MinDC]}-{info.Stats[Stat.MaxDC]}"));
            if (info.Stats[Stat.MaxMC] > 0) parts.Add(UiKit.L($"魔法 {info.Stats[Stat.MinMC]}-{info.Stats[Stat.MaxMC]}", $"MC {info.Stats[Stat.MinMC]}-{info.Stats[Stat.MaxMC]}"));
            if (info.Stats[Stat.MaxSC] > 0) parts.Add(UiKit.L($"道术 {info.Stats[Stat.MinSC]}-{info.Stats[Stat.MaxSC]}", $"SC {info.Stats[Stat.MinSC]}-{info.Stats[Stat.MaxSC]}"));
            if (info.Stats[Stat.MaxAC] > 0) parts.Add(UiKit.L($"防御 {info.Stats[Stat.MinAC]}-{info.Stats[Stat.MaxAC]}", $"AC {info.Stats[Stat.MinAC]}-{info.Stats[Stat.MaxAC]}"));
            if (info.Stats[Stat.MaxMAC] > 0) parts.Add(UiKit.L($"魔御 {info.Stats[Stat.MinMAC]}-{info.Stats[Stat.MaxMAC]}", $"MAC {info.Stats[Stat.MinMAC]}-{info.Stats[Stat.MaxMAC]}"));
            if (info.Stats[Stat.HP] > 0 && parts.Count < 2) parts.Add($"HP +{info.Stats[Stat.HP]}");
            if (info.Stats[Stat.MP] > 0 && parts.Count < 2) parts.Add($"MP +{info.Stats[Stat.MP]}");

            if (info.RequiredType == RequiredType.Level && info.RequiredAmount > 0 && parts.Count < 2)
                parts.Add(UiKit.L($"需要等级 {info.RequiredAmount}", $"Req Lv.{info.RequiredAmount}"));
            if (parts.Count == 0 && info.Weight > 0)
                parts.Add(UiKit.L($"重量 {info.Weight}", $"Weight {info.Weight}"));
            if (parts.Count == 0)
                parts.Add(info.Type.ToLocalizedString());

            return string.Join(" · ", parts.Take(2));
        }

        private void Update()
        {
            NewIcon.Visible = false;

            if (Item == null || Item.Info == null) return;
            NameLabel.Text = Item.Info.FriendlyName;
            NameLabel.ForeColour = Border ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240);
            StatLabel.Text = BuildStatSummary(Item);
            CountLabel.Text = (Item.Count <= 1) ? "" : Item.Count.ToString();

            NewIcon.Visible = !Item.IsShopItem || MultipleAvailable;

            float rate = GameScene.NPCRate > 0F ? GameScene.NPCRate : 1F;
            if (UsePearls)
            {
                PriceLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PricePearl), (uint)(Item.Price() * rate), Item.Price() > 1 ? "s" : "");
            }
            else if (Recipe)
            {
                ClientRecipeInfo recipe = GameScene.RecipeInfoList.SingleOrDefault(x => x.Item.ItemIndex == Item.ItemIndex);
                uint gold = recipe != null ? (uint)(recipe.Gold * rate) : 0;
                PriceLabel.Text = UiKit.L($"{gold:###,###,##0} 金币", $"{gold:###,###,##0} Gold");
            }
            else
            {
                uint gold = (uint)(Item.Price() * rate);
                PriceLabel.Text = UiKit.L($"{gold:###,###,##0} 金币", $"{gold:###,###,##0} Gold");
            }
        }

        protected override Vector2[] BorderInfo => null;

        protected override void OnMouseEnter()
        {
            base.OnMouseEnter();

            GameScene.Scene?.CreateItemLabel(Item, hideAdded: GameScene.HideAddedStoreStats);
        }

        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            GameScene.Scene?.DisposeItemLabel();
            GameScene.HoverItem = null;
        }

        private void DrawItem()
        {
            if (Item == null || Item.Info == null) return;

            Size size = Libraries.Items.GetTrueSize(Item.Image);
            Point offSet = new Point(4 + (36 - size.Width) / 2, 2 + (Math.Max(30, Size.Height - 4) - size.Height) / 2);
            Libraries.Items.Draw(Item.Image, offSet.X + DisplayLocation.X, offSet.Y + DisplayLocation.Y);

            CountLabel.Draw();
        }
    }
}
