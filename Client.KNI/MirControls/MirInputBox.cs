using Client.MirUi;

namespace Client.MirControls
{
    public sealed class MirInputBox : MirWindowFrame
    {
        public readonly MirLabel CaptionLabel;
        public readonly MirSkinButton OKButton, CancelButton;
        public readonly MirSkinInput InputTextBox;

        public MirInputBox(string message)
        {
            const int w = 340, h = 166;
            Modal = true;
            Movable = false;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowWatermark = true;
            ShowHeader = true;
            ShowCloseButton = true;
            Title = UiKit.L("输入内容", "Input");
            Size = new Size(w, h);
            Location = new Point((Settings.UiScreenWidth - w) / 2, (Settings.UiScreenHeight - h) / 2);
            CloseClicked += DisposeDialog;

            var c = ContentBounds;
            var f = FooterBounds;

            CaptionLabel = new MirLabel
            {
                DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Location = new Point(c.X + 8, c.Y + 6),
                Size = new Size(c.Width - 16, 42),
                Parent = this,
                BackColour = Color.Transparent,
                ForeColour = Color.FromArgb(232, 228, 218),
                Font = new Font(Settings.FontName, 8.5F),
                OutLine = true,
                NotControl = true,
                Text = message,
            };

            InputTextBox = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 12, c.Y + 54),
                Size = new Size(c.Width - 24, 26),
                MaxLength = 50,
                CanLoseFocus = false,
            };
            InputTextBox.TextBox.KeyPress += MirInputBox_KeyPress;

            OKButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(w / 2 - 96, f.Y + 1),
                Size = new Size(88, 22),
                Text = UiKit.L("确 定", "OK"),
                Variant = MirButtonVariant.Standard,
            };

            CancelButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(w / 2 + 8, f.Y + 1),
                Size = new Size(88, 22),
                Text = UiKit.L("取 消", "Cancel"),
                Variant = MirButtonVariant.Standard,
            };
            CancelButton.Click += DisposeDialog;
        }

        void MirInputBox_KeyPress(object sender, KeyPressEventArgs e)
        {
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
        void DisposeDialog(object sender, EventArgs e)
        {
            Dispose();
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
            {
                if (CancelButton != null && !CancelButton.IsDisposed)
                    CancelButton.InvokeMouseClick(EventArgs.Empty);
            }
            else if (e.KeyChar == (char)Keys.Enter)
            {
                if (OKButton != null && !OKButton.IsDisposed && OKButton.Enabled)
                    OKButton.InvokeMouseClick(EventArgs.Empty);
            }
            e.Handled = true;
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

            InputTextBox.SetFocus();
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
