using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public class ChatNoticeDialog : MirImageControl
    {
        public MirImageControl Layout;
        public MirLabel TextLabel1, TextLabel2;
        private long ViewTime = 10000;
        private long CurrentTime = 0;

        public ChatNoticeDialog()
        {
            const int w = 640, h = 42;
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Size = new Size(w, h);
            Movable = false;
            Sort = false;
            NotControl = true;
            Visible = false;
            Location = new Point((Settings.ScreenWidth - w) / 2, Settings.ScreenHeight / 6 - h / 2);

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiKit.DefaultTheme, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, opacity: 0.90f);
            };

            TextLabel1 = new MirLabel
            {
                Text = "",
                Font = new Font(Settings.FontName, 10F, FontStyle.Bold),
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
                Parent = this,
                NotControl = true,
                Location = new Point(12, 2),
                Size = new Size(w - 24, h - 4),
                ForeColour = UiKitSkin.GoldValueColour,
                OutLine = true,
                OutLineColour = Color.Black,
            };

            TextLabel2 = new MirLabel
            {
                Text = "",
                Font = new Font(Settings.FontName, 12.5F, FontStyle.Bold),
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
                Parent = this,
                NotControl = true,
                Location = new Point(12, 2),
                Size = new Size(w - 24, h - 4),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                OutLineColour = Color.Black,
            };

            Layout = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };

            AfterDraw += ChatNotice_AfterDraw;
        }

        private void ChatNotice_AfterDraw(object sender, EventArgs e)
        {
            if (CurrentTime < CMain.Time)
            {
                Hide();
            }
        }

        public void ShowNotice(string text, int type = 0)
        {
            TextLabel1.Text = TextLabel2.Text = text;
            TextLabel1.Visible = type == 0;
            TextLabel2.Visible = type == 1;

            Show();
            CurrentTime = CMain.Time + ViewTime;
        }
    }
}
