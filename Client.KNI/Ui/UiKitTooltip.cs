using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;

namespace Client.MirUi
{
    /// <summary>
    /// Reusable 2x Retina floating tooltip box rendered directly via 9-slice <c>UiKit</c>
    /// <c>tooltip</c> chrome (<c>DrawControlTexture = false</c>) so dynamic resizing never
    /// allocates mid-Draw RenderTarget2Ds on macOS OpenGL (eliminating purple flashes).
    /// </summary>
    public class MirUiKitTooltipBox : MirControl
    {
        public UiThemeKind Theme { get; set; } = UiKit.DefaultTheme;
        public float BoxOpacity { get; set; } = 0.96f;
        public Color? AccentBorder { get; set; }

        public MirUiKitTooltipBox()
        {
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            Border = false;
            NotControl = true;
        }

        protected internal override void DrawControl()
        {
            if (!Visible || Size.Width <= 0 || Size.Height <= 0) return;

            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            UiKit.DrawNineSlice(Theme, "tooltip", x, y, Size.Width, Size.Height, opacity: BoxOpacity);

            if (AccentBorder.HasValue && Size.Width > 6 && Size.Height > 6)
            {
                DXManager.StrokeRect(new Rectangle(x + 2, y + 2, Size.Width - 4, Size.Height - 4), AccentBorder.Value, 1);
            }

            base.DrawControl();
        }
    }
}
