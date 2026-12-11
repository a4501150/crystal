using Client.MirGraphics;
using Client.MirUi;

namespace Client.MirControls
{
    public enum MirMessageBoxButtons { OK, OKCancel, YesNo, YesNoCancel, Cancel }

    public sealed class MirMessageBox : MirImageControl
    {
        public MirLabel Label;
        public MirButton OKButton, CancelButton, NoButton, YesButton;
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
            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("系统提示", "Notice"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);

            var c = layout.Content;
            var f = layout.Footer;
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
                ForeColour = UiKitSkin.WarmBodyColour,
                Font = new Font(Settings.FontName, 9F),
                OutLine = true,
                NotControl = true,
                Text = message
            };

            int by = f.Y + 1;
            const int bw = 88, bh = 22;

            switch (Buttons)
            {
                case MirMessageBoxButtons.OK:
                    OKButton = UiKitSkin.CreateButton(this, new Point((w - bw) / 2, by), new Size(bw, bh), UiKitSkin.L("确 定", "OK"), MirButtonVariant.Standard, Dispose);
                    break;
                case MirMessageBoxButtons.OKCancel:
                    OKButton = UiKitSkin.CreateButton(this, new Point(w / 2 - bw - 8, by), new Size(bw, bh), UiKitSkin.L("确 定", "OK"), MirButtonVariant.Standard, Dispose);
                    CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 8, by), new Size(bw, bh), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard, Dispose);
                    break;
                case MirMessageBoxButtons.YesNo:
                    YesButton = UiKitSkin.CreateButton(this, new Point(w / 2 - bw - 8, by), new Size(bw, bh), UiKitSkin.L("是", "Yes"), MirButtonVariant.Accent, Dispose);
                    NoButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 8, by), new Size(bw, bh), UiKitSkin.L("否", "No"), MirButtonVariant.Standard, Dispose);
                    break;
                case MirMessageBoxButtons.YesNoCancel:
                    YesButton = UiKitSkin.CreateButton(this, new Point(w / 2 - bw - bw / 2 - 12, by), new Size(bw, bh), UiKitSkin.L("是", "Yes"), MirButtonVariant.Accent, Dispose);
                    NoButton = UiKitSkin.CreateButton(this, new Point((w - bw) / 2, by), new Size(bw, bh), UiKitSkin.L("否", "No"), MirButtonVariant.Standard, Dispose);
                    CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + bw / 2 + 12, by), new Size(bw, bh), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard, Dispose);
                    break;
                case MirMessageBoxButtons.Cancel:
                    CancelButton = UiKitSkin.CreateButton(this, new Point((w - bw) / 2, by), new Size(bw, bh), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard, Dispose);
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
                if (T != null && T.Tag != null && T.Tag != null)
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
                TextBox T = (TextBox) Program.Form.Controls[i];
                if (T != null && T.Tag != null)
                    ((MirTextBox) T.Tag).DialogChanged();
            }
        }

        #endregion
    }
}
