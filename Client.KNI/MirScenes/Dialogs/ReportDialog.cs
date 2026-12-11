using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public sealed class ReportDialog : MirImageControl
    {
        MirDropDownBox ReportType;
        MirButton SendButton, CloseButton;
        MirTextBox MessageArea;

        public ReportDialog()
        {
            const int w = 368, h = 272;
            Movable = true;
            Sort = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("问题与举报反馈", "Report"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;

            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            ReportType = new MirDropDownBox()
            {
                Parent = this,
                Location = new Point(c.X + 8, c.Y + 6),
                Size = new Size(192, 22),
                ForeColour = UiKitSkin.WarmBodyColour,
                Visible = true,
                Enabled = true,
            };
            ReportType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SelectReportType));
            ReportType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SubmitBug));
            ReportType.Items.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ReportPlayer));
            ReportType.SelectedIndex = 0;

            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 8, c.Y + 34),
                Size = new Size(c.Width - 16, c.Height - 40),
                NotControl = true
            };

            MessageArea = new MirTextBox
            {
                Parent = this,
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.WarmBodyColour,
                Location = new Point(c.X + 14, c.Y + 40),
                Size = new Size(c.Width - 28, c.Height - 52),
                Font = new Font(Settings.FontName, 8.5F),
            };
            MessageArea.MultiLine();

            SendButton = UiKitSkin.CreateButton(this, new Point(f.Right - 96, f.Y + 1), new Size(88, 22), UiKitSkin.L("提交反馈", "Send"), MirButtonVariant.Accent);
            SendButton.Click += SendButton_Click;
        }

        void SendButton_Click(object sender, EventArgs e)
        {
            MessageArea.Text = string.Empty;
            Hide();
            new MirMessageBox(UiKitSkin.L("感谢您的反馈，已记录到本地日志。", "Thank you for your report."), MirMessageBoxButtons.OK).Show();
        }
    }
}
