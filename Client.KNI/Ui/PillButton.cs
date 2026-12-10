using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;

namespace Client.MirUi
{
    /// <summary>
    /// Code-drawn pill button matching the ornate container style: dark
    /// leather fill, bright gold border, inner edge line, centered label.
    /// Used for the big-map LOCATION / 世界地图 buttons.
    /// </summary>
    public class PillButton : MirControl
    {
        private readonly MirLabel _label;
        private bool _hover;

        public string Text
        {
            get { return _label.Text; }
            set { _label.Text = value; }
        }

        public PillButton()
        {
            Size = new Size(80, 24);
            DrawControlTexture = false;

            _label = new MirLabel
            {
                AutoSize = false,
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 226, 180),
                NotControl = true,
                OutLine = true,
                Parent = this,
                Size = new Size(80, 24),
                Visible = true,
            };

            MouseEnter += (o, e) => { _hover = true; _label.ForeColour = Color.Gold; Redraw(); };
            MouseLeave += (o, e) => { _hover = false; _label.ForeColour = Color.FromArgb(255, 226, 180); Redraw(); };
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;

            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;

            // Mimics the big-map's textured GO TO button family (Title #821):
            // dark leather fill with a lifted centre, dark outer edge, bright
            // gold border and a darker inner accent line.
            DXManager.FillRect(new Rectangle(x, y, Size.Width, Size.Height), Color.FromArgb(255, 46, 34, 20));
            DXManager.FillRect(new Rectangle(x + 3, y + 3, Size.Width - 6, Size.Height - 6), Color.FromArgb(255, 64, 49, 29));
            DXManager.StrokeRect(new Rectangle(x, y, Size.Width, Size.Height), Color.FromArgb(255, 20, 14, 6), 1);
            DXManager.StrokeRect(new Rectangle(x + 1, y + 1, Size.Width - 2, Size.Height - 2), _hover ? Color.Gold : Color.FromArgb(255, 206, 170, 100), 1);
            DXManager.StrokeRect(new Rectangle(x + 4, y + 4, Size.Width - 8, Size.Height - 8), Color.FromArgb(255, 96, 76, 42), 1);

            base.DrawControl();
        }
    }
}
