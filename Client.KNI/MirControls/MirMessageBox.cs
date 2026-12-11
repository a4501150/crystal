using Client.MirUi;

namespace Client.MirControls
{
    public enum MirMessageBoxButtons { OK, OKCancel, YesNo, YesNoCancel, Cancel }

    public sealed class MirMessageBox : MirWindowFrame
    {
        public MirLabel Label;
        public MirSkinButton OKButton, CancelButton, NoButton, YesButton;
        public MirMessageBoxButtons Buttons;
        public bool AllowKeyPress = true;

        public MirMessageBox(string message, MirMessageBoxButtons b = MirMessageBoxButtons.OK, bool allowKeys = true)
        {
            ForeColour = Color.White;
            Buttons = b;
            Modal = true;
            Movable = false;
            AllowKeyPress = allowKeys;

            const int w = 420, h = 196;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowWatermark = true;
            ShowHeader = true;
            ShowCloseButton = false;
            Title = UiKit.L("系统提示", "Notice");
            Size = new Size(w, h);
            Location = new Point((Settings.UiScreenWidth - w) / 2, (Settings.UiScreenHeight - h) / 2);

            var c = ContentBounds;
            var f = FooterBounds;
            var bodyWell = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, c.Height - 8),
                NotControl = true,
            };

            Label = new MirLabel
            {
                AutoSize = false,
                DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Location = new Point(12, 8),
                Size = new Size(bodyWell.Size.Width - 24, bodyWell.Size.Height - 16),
                Parent = bodyWell,
                BackColour = Color.Transparent,
                ForeColour = Color.FromArgb(232, 228, 218),
                Font = new Font(Settings.FontName, 9F),
                OutLine = true,
                NotControl = true,
                Text = message,
            };

            int by = f.Y + 1;
            const int bw = 88, bh = 22;

            MirSkinButton MakeBtn(int bx, string text, MirButtonVariant variant)
            {
                var btn = new MirSkinButton
                {
                    Parent = this,
                    Location = new Point(bx, by),
                    Size = new Size(bw, bh),
                    Text = text,
                    Variant = variant,
                };
                btn.Click += (o, e) => Dispose();
                return btn;
            }

            switch (Buttons)
            {
                case MirMessageBoxButtons.OK:
                    OKButton = MakeBtn((w - bw) / 2, UiKit.L("确 定", "OK"), MirButtonVariant.Standard);
                    break;
                case MirMessageBoxButtons.OKCancel:
                    OKButton = MakeBtn(w / 2 - bw - 8, UiKit.L("确 定", "OK"), MirButtonVariant.Standard);
                    CancelButton = MakeBtn(w / 2 + 8, UiKit.L("取 消", "Cancel"), MirButtonVariant.Standard);
                    break;
                case MirMessageBoxButtons.YesNo:
                    YesButton = MakeBtn(w / 2 - bw - 8, UiKit.L("是", "Yes"), MirButtonVariant.Accent);
                    NoButton = MakeBtn(w / 2 + 8, UiKit.L("否", "No"), MirButtonVariant.Standard);
                    break;
                case MirMessageBoxButtons.YesNoCancel:
                    YesButton = MakeBtn(w / 2 - bw - bw / 2 - 12, UiKit.L("是", "Yes"), MirButtonVariant.Accent);
                    NoButton = MakeBtn((w - bw) / 2, UiKit.L("否", "No"), MirButtonVariant.Standard);
                    CancelButton = MakeBtn(w / 2 + bw / 2 + 12, UiKit.L("取 消", "Cancel"), MirButtonVariant.Standard);
                    break;
                case MirMessageBoxButtons.Cancel:
                    CancelButton = MakeBtn((w - bw) / 2, UiKit.L("取 消", "Cancel"), MirButtonVariant.Standard);
                    break;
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
        }


        public override void OnKeyDown(KeyEventArgs e)
        {
            if (AllowKeyPress)
            {
                base.OnKeyDown(e);
                e.Handled = true;
            }
        }
        public override void OnKeyUp(KeyEventArgs e)
        {
            if (AllowKeyPress)
            {
                base.OnKeyUp(e);
                e.Handled = true;
            }
        }
        public override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);

            if (AllowKeyPress)
            {
                if (e.KeyChar == (char)Keys.Escape)
                {
                    switch (Buttons)
                    {
                        case MirMessageBoxButtons.OK:
                            if (OKButton != null && !OKButton.IsDisposed) OKButton.InvokeMouseClick(null);
                            break;
                        case MirMessageBoxButtons.OKCancel:
                        case MirMessageBoxButtons.YesNoCancel:
                            if (CancelButton != null && !CancelButton.IsDisposed) CancelButton.InvokeMouseClick(null);
                            break;
                        case MirMessageBoxButtons.YesNo:
                            if (NoButton != null && !NoButton.IsDisposed) NoButton.InvokeMouseClick(null);
                            break;
                    }
                }
                else if (e.KeyChar == (char)Keys.Enter)
                {
                    switch (Buttons)
                    {
                        case MirMessageBoxButtons.OK:
                        case MirMessageBoxButtons.OKCancel:
                            if (OKButton != null && !OKButton.IsDisposed) OKButton.InvokeMouseClick(null);
                            break;
                        case MirMessageBoxButtons.YesNoCancel:
                        case MirMessageBoxButtons.YesNo:
                            if (YesButton != null && !YesButton.IsDisposed) YesButton.InvokeMouseClick(null);
                            break;
                    }
                }
                e.Handled = true;
            }
        }


        public static void Show(string message, bool close = false)
        {
            MirMessageBox box = new MirMessageBox(message);

            if (close) box.OKButton.Click += (o, e) => Program.Form.Close();

            box.Show();
        }

        #region Disposable

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (!disposing) return;

            Label = null;
            OKButton = null;
            CancelButton = null;
            NoButton = null;
            YesButton = null;
            Buttons = 0;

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
