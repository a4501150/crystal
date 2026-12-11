using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirControls
{
    public sealed class MirAmountBox : MirImageControl
    {
        public MirLabel TitleLabel, TextLabel;
        public MirButton OKButton, CancelButton, CloseButton;
        public MirTextBox InputTextBox;
        public MirControl ItemImage;
        public int ImageIndex;
        public uint Amount, MinAmount, MaxAmount;

        public MirAmountBox(string title, int image, uint max, uint min = 0, uint defaultAmount = 0)
        {
            ImageIndex = image;
            MaxAmount = max;
            MinAmount = min;
            Amount = max;
            Modal = true;
            Movable = false;

            const int w = 280, h = 148;
            var layout = UiKitSkin.ApplyWindow(this, w, h, title, out TitleLabel, WindowFooterStyle.HeavyBar, showWatermark: false, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);

            var c = layout.Content;
            var f = layout.Footer;

            CloseButton = UiKitSkin.CreateCloseButton(this, w, Dispose);

            ItemImage = new MirControl
            {
                Location = new Point(c.X + 12, c.Y + 18),
                Size = new Size(40, 36),
                Parent = this,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
            };
            ItemImage.BeforeDraw += (o, e) => UiKit.DrawNineSlice(UiKit.DefaultTheme, "slot_bg", ItemImage.DisplayLocation.X, ItemImage.DisplayLocation.Y, ItemImage.Size.Width, ItemImage.Size.Height);
            ItemImage.AfterDraw += (o, e) => DrawItem();

            InputTextBox = UiKitSkin.CreateInputBox(this, new Point(c.X + 62, c.Y + 23), new Size(c.Width - 74, 26), out _, maxLength: 16, password: false);
            InputTextBox.SetFocus();
            InputTextBox.TextBox.KeyPress += MirInputBox_KeyPress;
            InputTextBox.TextBox.TextChanged += TextBox_TextChanged;
            InputTextBox.Text = (defaultAmount > 0 && defaultAmount <= MaxAmount) ? defaultAmount.ToString() : MaxAmount.ToString();
            InputTextBox.TextBox.SelectionStart = 0;
            InputTextBox.TextBox.SelectionLength = InputTextBox.Text.Length;

            OKButton = UiKitSkin.CreateButton(this, new Point(w / 2 - 90, f.Y + 1), new Size(84, 22), UiKitSkin.L("确 定", "OK"), MirButtonVariant.Standard, Dispose);
            CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 6, f.Y + 1), new Size(84, 22), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard, Dispose);
        }
        public MirAmountBox(string title, int image, string message)
        {
            ImageIndex = image;
            Modal = true;
            Movable = false;

            const int w = 280, h = 148;
            var layout = UiKitSkin.ApplyWindow(this, w, h, title, out TitleLabel, WindowFooterStyle.HeavyBar, showWatermark: false, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);

            var c = layout.Content;
            var f = layout.Footer;

            CloseButton = UiKitSkin.CreateCloseButton(this, w, Dispose);

            ItemImage = new MirControl
            {
                Location = new Point(c.X + 12, c.Y + 18),
                Size = new Size(40, 36),
                Parent = this,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
            };
            ItemImage.BeforeDraw += (o, e) => UiKit.DrawNineSlice(UiKit.DefaultTheme, "slot_bg", ItemImage.DisplayLocation.X, ItemImage.DisplayLocation.Y, ItemImage.Size.Width, ItemImage.Size.Height);
            ItemImage.AfterDraw += (o, e) => DrawItem();

            TextLabel = new MirLabel
            {
                AutoSize = false,
                Location = new Point(c.X + 62, c.Y + 16),
                Size = new Size(c.Width - 74, 42),
                DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter,
                ForeColour = UiKitSkin.GoldValueColour,
                OutLine = true,
                Parent = this,
                NotControl = true,
                Text = message
            };

            OKButton = UiKitSkin.CreateButton(this, new Point(w / 2 - 90, f.Y + 1), new Size(84, 22), UiKitSkin.L("确 定", "OK"), MirButtonVariant.Standard, Dispose);
            CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 6, f.Y + 1), new Size(84, 22), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard, Dispose);
        }

        void TextBox_TextChanged(object sender, EventArgs e)
        {
            if (uint.TryParse(InputTextBox.Text, out Amount) && Amount >= MinAmount)
            {
                InputTextBox.BorderColour = Color.Lime;

                OKButton.Visible = true;
                if (Amount > MaxAmount)
                {
                    Amount = MaxAmount;
                    InputTextBox.Text = MaxAmount.ToString();
                    InputTextBox.TextBox.SelectionStart = InputTextBox.Text.Length;
                }

                if (Amount == MaxAmount)
                    InputTextBox.BorderColour = Color.Orange;
            }
            else
            {
                InputTextBox.BorderColour = Color.Red;
                OKButton.Visible = false;
            }
        }

        void MirInputBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar)
                && !char.IsDigit(e.KeyChar))
            {
                e.Handled = true;
            }

            if (e.KeyChar == (char)Keys.Enter)
            {
                if (OKButton != null && !OKButton.IsDisposed)
                    OKButton.InvokeMouseClick(EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyChar == (char)Keys.Escape)
            {
                if (CancelButton != null && !CancelButton.IsDisposed)
                    CancelButton.InvokeMouseClick(EventArgs.Empty);
                e.Handled = true;
            }
        }

        void DrawItem()
        {
            int x = ItemImage.DisplayLocation.X, y = ItemImage.DisplayLocation.Y;

            Size s = Libraries.Items.GetTrueSize(ImageIndex);

            x += (ItemImage.Size.Width - s.Width) / 2;
            y += (ItemImage.Size.Height - s.Height) / 2;

            Libraries.Items.Draw(ImageIndex, x, y);
        }

        public override void Show()
        {
            if (Parent != null) return;

            Parent = MirScene.ActiveScene;

            Highlight();

            for (int i = 0; i < Program.Form.Controls.Count; i++)
            {
                TextBox T = Program.Form.Controls[i] as TextBox;
                if (T != null && T.Tag != null && T.Tag != null)
                    ((MirTextBox)T.Tag).DialogChanged();
            }
            
            /*
            CMain.Shift = false;
            CMain.Ctrl = false;
            CMain.Alt = false;

            Parent = MirScene.ActiveScene;
            Activate();
            Highlight();

            for (int i = 0; i < Main.This.Controls.Count; i++)
            {
                TextBox T = (TextBox)Main.This.Controls[i];
                if (T != null && T.Tag != null && T.Tag != null)
                    ((MirTextBox)T.Tag).DialogChanged();
            }*/
        }
        public override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            e.Handled = true;
        }
        public override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            e.Handled = true;
        }
        public override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);

            if (e.KeyChar == (char)Keys.Escape)
                CancelButton.InvokeMouseClick(EventArgs.Empty);
            else if (e.KeyChar == (char)Keys.Enter)
                OKButton.InvokeMouseClick(EventArgs.Empty);
            e.Handled = true;
        }

        #region Disposable

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (!disposing) return;

            for (int i = 0; i < Program.Form.Controls.Count; i++)
            {
                TextBox T = (TextBox)Program.Form.Controls[i];
                if (T != null && T.Tag != null && T.Tag != null)
                    ((MirTextBox)T.Tag).DialogChanged();
            }
        }

        #endregion
    }
}
