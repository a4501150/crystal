using System.Drawing;
using Client.MirGraphics;
using XnaRectangle = Microsoft.Xna.Framework.Rectangle;

namespace Client.MirUi
{
    /// <summary>
    /// Hybrid ornate container — the shared visual language of the framed
    /// dialogs, drawn as a resizable surface: code-drawn band, gold border,
    /// inner line and interior provide the stretchable middle, while the
    /// four carved corner pieces come straight from the original texture
    /// atlas frame so the corners look exactly like the baked frames.
    /// Pass <paramref name="cornerLibrary"/>/<paramref name="cornerIndex"/>
    /// to source the corners (e.g. Libraries.Prguse frame 950 for the quest
    /// family, Libraries.Title frame 820 for the big map). Edge profile
    /// mirrors the texture frames: outer 2px dark, 2-7 gold, 7-15 band,
    /// 15-17 inner line, interior from 18. Header text of hosted panels
    /// should start at y+HeaderInset so it sits inside the dark interior.
    /// </summary>
    public static class OrnateFrame
    {
        public const int Edge = 18;        // border profile thickness
        public const int HeaderInset = 20; // min top inset for panel header text

        static readonly Color BandColour = Color.FromArgb(255, 58, 47, 28);
        static readonly Color InteriorColour = Color.FromArgb(255, 16, 12, 0);
        static readonly Color OuterEdgeColour = Color.FromArgb(255, 12, 6, 0);
        static readonly Color GoldLineColour = Color.FromArgb(255, 222, 184, 116);
        static readonly Color InnerLineColour = Color.FromArgb(255, 96, 78, 44);

        public static void Draw(int x, int y, int width, int height, int footerHeight = 0,
            MLibrary cornerLibrary = null, int cornerIndex = 0, int cornerSize = 26)
        {
            if (width < Edge * 2 + 4 || height < Edge * 2 + 4) return;

            var whole = new Rectangle(x, y, width, height);
            DXManager.FillRect(whole, BandColour);
            // edge profile matching the texture frames so the pasted corner
            // pieces blend seamlessly into the code-drawn edges
            DXManager.StrokeRect(whole, OuterEdgeColour, 2);
            DXManager.StrokeRect(new Rectangle(x + 2, y + 2, width - 4, height - 4), GoldLineColour, 5);
            DXManager.StrokeRect(new Rectangle(x + 15, y + 15, width - 30, height - 30), InnerLineColour, 2);
            DXManager.FillRect(new Rectangle(x + Edge, y + Edge, width - Edge * 2, height - Edge * 2), InteriorColour);

            if (footerHeight > 0)
            {
                // bottom band that hosts footer buttons: leather fill inside the
                // border, separated from the interior by a gold divider line
                var footer = new Rectangle(x + 4, y + height - footerHeight - 2, width - 8, footerHeight);
                DXManager.FillRect(footer, BandColour);
                DXManager.StrokeRect(footer, InnerLineColour, 1);
                DXManager.FillRect(new Rectangle(x + 4, y + height - footerHeight - 2, width - 8, 2), GoldLineColour);
            }

            if (cornerLibrary != null)
                DrawTextureCorners(cornerLibrary, cornerIndex, x, y, width, height, cornerSize);
        }

        // pastes the four corner regions of the source atlas frame onto this
        // frame's corners — authentic carved corners, any panel size
        static void DrawTextureCorners(MLibrary library, int index, int x, int y, int width, int height, int cornerSize)
        {
            if (!library.TryGetAtlasFrameRegion(index, out var texture, out XnaRectangle frame, out float scale))
                return;

            int cs = (int)(cornerSize * scale);
            if (cs <= 0 || frame.Width < cs * 2 || frame.Height < cs * 2) return;

            var src = new XnaRectangle[4]
            {
                new XnaRectangle(frame.X, frame.Y, cs, cs),                                          // top-left
                new XnaRectangle(frame.X + frame.Width - cs, frame.Y, cs, cs),                       // top-right
                new XnaRectangle(frame.X, frame.Y + frame.Height - cs, cs, cs),                      // bottom-left
                new XnaRectangle(frame.X + frame.Width - cs, frame.Y + frame.Height - cs, cs, cs),   // bottom-right
            };
            var dest = new XnaRectangle[4]
            {
                new XnaRectangle(x, y, cornerSize, cornerSize),
                new XnaRectangle(x + width - cornerSize, y, cornerSize, cornerSize),
                new XnaRectangle(x, y + height - cornerSize, cornerSize, cornerSize),
                new XnaRectangle(x + width - cornerSize, y + height - cornerSize, cornerSize, cornerSize),
            };

            for (int i = 0; i < 4; i++)
                DXManager.DrawAtlas(texture, src[i], dest[i], System.Drawing.Color.White);
        }
    }
}
