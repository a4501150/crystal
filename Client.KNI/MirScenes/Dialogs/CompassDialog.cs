using Client.MirControls;
using Client.MirGraphics;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public class CompassDialog : MirControl
    {
        public Point Destination = Point.Empty;

        private readonly MirImageControl _image;
        private readonly MirLabel _coordLabel;

        public CompassDialog()
        {
            Location = new Point((Settings.ScreenWidth / 2) - 44, (Settings.ScreenHeight / 2) - 128);
            NotControl = true;
            Size = new Size(88, 66);
            Movable = false;
            Sort = true;

            BeforeDraw += (o, e) =>
            {
                if (!Visible) return;
                UiKit.DrawNineSlice(UiThemeKind.OrnateBronze, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            };

            _image = new MirImageControl
            {
                Parent = this,
                Index = 0,
                Library = Libraries.Prguse2,
                NotControl = true,
                UseOffSet = true,
                Location = new Point(22, 4),
                Visible = true
            };

            _coordLabel = new MirLabel
            {
                Parent = this,
                Location = new Point(4, 46),
                Size = new Size(80, 16),
                Font = new Font(Settings.FontName, 7.5F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                NotControl = true,
            };
        }

        public void ClearPoint()
        {
            Destination = Point.Empty;
        }

        public void SetPoint(Point point)
        {
            Destination = point;
        }

        public void Process()
        {
            if (Destination == Point.Empty || (Destination.X == GameScene.User.CurrentLocation.X && Destination.Y == GameScene.User.CurrentLocation.Y))
            {
                Visible = false;
                return;
            }

            Visible = true;

            float xDiff = GameScene.User.CurrentLocation.X - Destination.X;
            float yDiff = GameScene.User.CurrentLocation.Y - Destination.Y;

            var angle = Math.Atan2(xDiff * -1, yDiff) * 180 / Math.PI;
            var degree = (angle + 360) % 360;
            var offset = (double)40 / 360 * degree;

            _image.Index = (int)(1470 + Math.Floor(offset));
            _coordLabel.Text = $"({Destination.X},{Destination.Y})";
        }
    }
}
