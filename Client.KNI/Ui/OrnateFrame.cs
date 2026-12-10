using System.Drawing;
using Client.MirGraphics;

namespace Client.MirUi
{
    /// <summary>
    /// Fully code-drawn ornate container in the spirit of the big-map dialog
    /// frame: dark leather band, bright gold border line, inner frame line,
    /// near-black interior. No texture sampling — resolution-independent and
    /// free of the source frame's baked UI (NPC list, search box) and vignette.
    /// Header text of hosted panels should start at y+HeaderInset so it sits
    /// inside the dark interior.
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

        public static void Draw(int x, int y, int width, int height, int footerHeight = 0)
        {
            if (width < Edge * 2 + 4 || height < Edge * 2 + 4) return;

            var whole = new Rectangle(x, y, width, height);
            DXManager.FillRect(whole, BandColour);
            DXManager.StrokeRect(whole, OuterEdgeColour, 1);
            DXManager.StrokeRect(new Rectangle(x + 1, y + 1, width - 2, height - 2), GoldLineColour, 2);
            DXManager.StrokeRect(new Rectangle(x + 15, y + 15, width - 30, height - 30), InnerLineColour, 1);
            DXManager.FillRect(new Rectangle(x + Edge, y + Edge, width - Edge * 2, height - Edge * 2), InteriorColour);

            DrawCorners(x, y, width, height);

            if (footerHeight > 0)
            {
                // bottom band that hosts footer buttons: leather fill inside the
                // border, separated from the interior by a gold divider line
                var footer = new Rectangle(x + 4, y + height - footerHeight - 2, width - 8, footerHeight);
                DXManager.FillRect(footer, BandColour);
                DXManager.StrokeRect(footer, InnerLineColour, 1);
                DXManager.FillRect(new Rectangle(x + 4, y + height - footerHeight - 2, width - 8, 2), GoldLineColour);
                DrawCorners(x, y, width, height);
            }
        }

        // carved corner ornaments echoing the textured frames' curled corners:
        // a solid gold block, stepped L-arms along both edges and a dark accent
        static void DrawCorners(int x, int y, int width, int height)
        {
            const int Arm = 22;   // arm length along each edge
            const int Block = 7;  // solid corner block

            for (int cx = 0; cx < 2; cx++)
            {
                for (int cy = 0; cy < 2; cy++)
                {
                    int px = cx == 0 ? x : x + width;  // corner point
                    int py = cy == 0 ? y : y + height;
                    int dx = cx == 0 ? 1 : -1;         // step direction into the frame
                    int dy = cy == 0 ? 1 : -1;

                    // solid corner block sitting on the border
                    DXManager.FillRect(new Rectangle(
                        dx > 0 ? px : px - Block, dy > 0 ? py : py - Block, Block, Block), GoldLineColour);

                    // stepped arms inside the border, running along both edges
                    for (int i = 0; i < 3; i++)
                    {
                        int off = 4 + i * 4;
                        int len = Arm - i * 7;
                        if (len < 6) break;
                        Color c = i == 0 ? GoldLineColour : InnerLineColour;

                        DXManager.FillRect(new Rectangle(
                            dx > 0 ? px + off : px - off - len,
                            dy > 0 ? py + off : py - off - 2, len, 2), c);
                        DXManager.FillRect(new Rectangle(
                            dx > 0 ? px + off : px - off - 2,
                            dy > 0 ? py + off : py - off - len, 2, len), c);
                    }

                    // dark accent at the block centre
                    DXManager.FillRect(new Rectangle(
                        dx > 0 ? px + 2 : px - 5, dy > 0 ? py + 2 : py - 5, 3, 3), OuterEdgeColour);
                }
            }
        }
    }
}
