using Client.MirGraphics;
using Client.MirUi;

namespace Client.MirControls
{
    public sealed class MirAmountBox : MirWindowFrame
    {
        public MirLabel TextLabel;
        public MirSkinButton OKButton, CancelButton;
        public MirSkinInput InputTextBox;
        public MirItemSlot ItemImage;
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
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowWatermark = false;
            ShowHeader = true;
            ShowCloseButton = true;
            Title = title;
            Size = new Size(w, h);
            Location = new Point((Settings.UiScreenWidth - w) / 2, (Settings.UiScreenHeight - h) / 2);
            CloseClicked += (o, e) => Dispose();

            var c = ContentBounds;
            var f = FooterBounds;

            ItemImage = new MirItemSlot
            {
                Parent = this,
                Location = new Point(c.X + 12, c.Y + 18),
                Size = new Size(40, 36),
                ItemImageIndex = image,
                NotControl = true,
            };

            OKButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(w / 2 - 90, f.Y + 1),
                Size = new Size(84, 22),
                Text = UiKit.L("确 定", "OK"),
                Variant = MirButtonVariant.Standard,
            };
            OKButton.Click += (o, e) => Dispose();

            CancelButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(w / 2 + 6, f.Y + 1),
                Size = new Size(84, 22),
                Text = UiKit.L("取 消", "Cancel"),
                Variant = MirButtonVariant.Standard,
            };
            CancelButton.Click += (o, e) => Dispose();

            InputTextBox = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 62, c.Y + 23),
                Size = new Size(c.Width - 74, 26),
                MaxLength = 16,
                CanLoseFocus = false,
            };
            InputTextBox.TextBox.KeyPress += MirInputBox_KeyPress;
            InputTextBox.TextBox.TextChanged += TextBox_TextChanged;
            InputTextBox.Text = (defaultAmount > 0 && defaultAmount <= MaxAmount) ? defaultAmount.ToString() : MaxAmount.ToString();
            InputTextBox.TextBox.SelectionStart = 0;
            InputTextBox.TextBox.SelectionLength = InputTextBox.Text.Length;
        }

        public MirAmountBox(string title, int image, string message)
        {
            ImageIndex = image;
            Modal = true;
            Movable = false;

            const int w = 280, h = 148;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowWatermark = false;
            ShowHeader = true;
            ShowCloseButton = true;
            Title = title;
            Size = new Size(w, h);
            Location = new Point((Settings.UiScreenWidth - w) / 2, (Settings.UiScreenHeight - h) / 2);
            CloseClicked += (o, e) => Dispose();

            var c = ContentBounds;
            var f = FooterBounds;

            ItemImage = new MirItemSlot
            {
                Parent = this,
                Location = new Point(c.X + 12, c.Y + 18),
                Size = new Size(40, 36),
                ItemImageIndex = image,
                NotControl = true,
            };

            TextLabel = new MirLabel
            {
                AutoSize = false,
                Location = new Point(c.X + 62, c.Y + 16),
                Size = new Size(c.Width - 74, 42),
                DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter,
                ForeColour = Color.FromArgb(255, 224, 118),
                OutLine = true,
                Parent = this,
                NotControl = true,
                Text = message,
            };

            OKButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(w / 2 - 90, f.Y + 1),
                Size = new Size(84, 22),
                Text = UiKit.L("确 定", "OK"),
                Variant = MirButtonVariant.Standard,
            };
            OKButton.Click += (o, e) => Dispose();

            CancelButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(w / 2 + 6, f.Y + 1),
                Size = new Size(84, 22),
                Text = UiKit.L("取 消", "Cancel"),
                Variant = MirButtonVariant.Standard,
            };
            CancelButton.Click += (o, e) => Dispose();
        }

        void TextBox_TextChanged(object sender, EventArgs e)
        {
            if (uint.TryParse(InputTextBox.Text, out Amount) && Amount >= MinAmount)
            {
                OKButton.Enabled = true;
                if (Amount > MaxAmount)
                {
                    Amount = MaxAmount;
                    InputTextBox.Text = MaxAmount.ToString();
                    InputTextBox.TextBox.SelectionStart = InputTextBox.Text.Length;
                }
            }
            else
            {
                OKButton.Enabled = false;
            }
        }

        void MirInputBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
            {
                e.Handled = true;
            }

            if (e.KeyChar == (char)Keys.Enter)
            {
                if (OKButton != null && !OKButton.IsDisposed && OKButton.Enabled)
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

        public override void Show()
        {
            if (Parent != null) return;

            Parent = MirScene.ActiveScene;
            Highlight();

            for (int i = 0; i < Program.Form.Controls.Count; i++)
            {
                TextBox T = Program.Form.Controls[i] as TextBox;
                if (T != null && T.Tag != null)
                    ((MirTextBox)T.Tag).DialogChanged();
            }

            InputTextBox?.SetFocus();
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
            else if (e.KeyChar == (char)Keys.Enter && OKButton.Enabled)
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
                TextBox T = Program.Form.Controls[i] as TextBox;
                if (T != null && T.Tag != null)
                    ((MirTextBox)T.Tag).DialogChanged();
            }
        }

        #endregion
    }
}
