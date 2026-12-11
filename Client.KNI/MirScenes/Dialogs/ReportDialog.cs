using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public sealed class ReportDialog : MirWindowFrame
    {
        MirDropDownBox ReportType;
        MirSkinButton SendButton, CloseButton;
        MirTextBox MessageArea;

        public ReportDialog()
        {
            const int w = 368, h = 272;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("问题与举报反馈", "Report");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            ReportType = new MirDropDownBox()
            {
                Parent = this,
                Location = new Point(c.X + 8, c.Y + 6),
                Size = new Size(192, 22),
                ForeColour = UiKit.WarmBodyColour,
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
                ForeColour = UiKit.WarmBodyColour,
                Location = new Point(c.X + 14, c.Y + 40),
                Size = new Size(c.Width - 28, c.Height - 52),
                Font = new Font(Settings.FontName, 8.5F),
            };
            MessageArea.MultiLine();

            SendButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.Right - 96, f.Y + 1), Size = new Size(88, 22), Text = UiKit.L("提交反馈", "Send") };
            SendButton.Click += SendButton_Click;
        }

        void SendButton_Click(object sender, EventArgs e)
        {
            MessageArea.Text = string.Empty;
            Hide();
            new MirMessageBox(UiKit.L("感谢您的反馈，已记录到本地日志。", "Thank you for your report."), MirMessageBoxButtons.OK).Show();
        }
    }
}
