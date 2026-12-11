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

        public static void Draw(int x, int y, int width, int height)
        {
            if (width < Edge * 2 + 4 || height < Edge * 2 + 4) return;

            var whole = new Rectangle(x, y, width, height);
            DXManager.FillRect(whole, BandColour);
            DXManager.StrokeRect(whole, OuterEdgeColour, 1);
            DXManager.StrokeRect(new Rectangle(x + 1, y + 1, width - 2, height - 2), GoldLineColour, 2);
            DXManager.StrokeRect(new Rectangle(x + 15, y + 15, width - 30, height - 30), InnerLineColour, 1);
            DXManager.FillRect(new Rectangle(x + Edge, y + Edge, width - Edge * 2, height - Edge * 2), InteriorColour);
        }
    }
}
