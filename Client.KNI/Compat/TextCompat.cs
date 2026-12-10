// GDI+ text rendering compatibility backed by SixLabors.Fonts + ImageSharp.
// Replaces System.Drawing.Font / Graphics / TextRenderer / Bitmap for the
// label-and-text paths the client uses, producing XNA textures directly.

using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using ImageSharpImage = SixLabors.ImageSharp.Image;

namespace System.Drawing
{
    public enum FontStyle { Regular, Bold, Italic, Underline, Strikeout }

    public class Font : IDisposable
    {
        public string FontFamily { get; }
        public string Name => FontFamily;
        public float Size { get; }
        public FontStyle Style { get; }

        public Font(string fontFamily, float size) : this(fontFamily, size, FontStyle.Regular) { }

        public Font(string fontFamily, float size, FontStyle style)
        {
            FontFamily = fontFamily;
            Size = size;
            Style = style;
        }

        // line height in pixels at 96 dpi
        public int Height => TextRenderer.MeasureText("Ag", this).Height - 1;

        public void Dispose() { }
    }

    public class Pen : IDisposable
    {
        public Color Colour;
        public float Width = 1F;

        public Pen(Color colour) { Colour = colour; }
        public Pen(Color colour, float width) { Colour = colour; Width = width; }

        public void Dispose() { }
    }

    [Flags]
    public enum TextFormatFlags
    {
        Default = 0,
        Left = 0,
        HorizontalCenter = 1,
        Right = 2,
        Top = 0,
        VerticalCenter = 4,
        Bottom = 8,
        WordBreak = 16,
        SingleLine = 32,
        ExpandTabs = 64,
        TextBoxControl = 0x1000,
        NoPrefix = 0x800,
        NoPadding = 0x100000,
        RightToLeft = 0x200000,
    }

    // pixel-surface facade the ported controls draw into
    public class Graphics : IDisposable
    {
        internal Image<Rgba32> Image;
        public int Width => Image.Width;
        public int Height => Image.Height;
        public float DpiX => 96f;

        public Graphics(int width, int height)
        {
            Image = new Image<Rgba32>(Math.Max(1, width), Math.Max(1, height));
        }

        public void Clear(Color colour)
        {
            Image.Mutate(ctx => ctx.Fill(new Rgba32(colour.R, colour.G, colour.B, colour.A)));
        }

        public void FillRectangle(Color colour, int x, int y, int width, int height)
        {
            Image.Mutate(ctx => ctx.Fill(new Rgba32(colour.R, colour.G, colour.B, colour.A),
                new SixLabors.ImageSharp.RectangleF(x, y, width, height)));
        }

        public void Dispose() { Image.Dispose(); }

        // upload to an XNA texture
        public Microsoft.Xna.Framework.Graphics.Texture2D ToTexture(Microsoft.Xna.Framework.Graphics.GraphicsDevice device)
        {
            int width = Image.Width, height = Image.Height;
            var pixels = new byte[width * height * 4];
            Image.CopyPixelDataTo(pixels);

            var texture = new Microsoft.Xna.Framework.Graphics.Texture2D(device, width, height);
            texture.SetData(pixels);
            return texture;
        }
    }

    public static class TextRenderer
    {
        static FontCollection _collection;
        static FontFamily? _family;

        static TextRenderer()
        {
            _collection = new FontCollection();
            TryLoadFont();
        }

        static void TryLoadFont()
        {
            // candidates: client-bundled font first, then system fonts (macOS)
            string[] candidates =
            {
                Path.Combine(AppContext.BaseDirectory, "Fonts", "Client.ttf"),
                "/System/Library/Fonts/Supplemental/Arial Unicode.ttf",
                "/System/Library/Fonts/Helvetica.ttc",
                "/System/Library/Fonts/SFNS.ttf",
            };

            foreach (var path in candidates)
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    _family = _collection.Add(path);
                    return;
                }
                catch { }
            }

            // last resort: let the OS resolve any installed family by name
            try
            {
                _family = SystemFonts.Get("Arial");
            }
            catch
            {
                foreach (var family in SystemFonts.Families)
                {
                    _family = family;
                    return;
                }
            }
        }

        static SixLabors.Fonts.Font GetFont(Font font)
        {
            if (_family.HasValue)
                return _family.Value.CreateFont(font.Size);
            return SystemFonts.Get("Arial").CreateFont(font.Size);
        }

        // baseline-to-baseline distance in pixels (GDI+ Font.GetHeight equivalent),
        // derived from measurement so it works across SixLabors versions
        static float LineSpacingPx(SixLabors.Fonts.Font sixFont)
        {
            var options = new TextOptions(sixFont) { Dpi = 96 };
            var one = TextMeasurer.MeasureSize("Ag", options);
            var two = TextMeasurer.MeasureSize("Ag\nAg", options);
            return Math.Max(one.Height, two.Height - one.Height);
        }

        public static Size MeasureText(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return Size.Empty;

            var sixFont = GetFont(font);
            var options = new TextOptions(sixFont) { Dpi = 96 };
            var size = TextMeasurer.MeasureSize(text, options);

            // GDI+ compatibility: size containers with line-box metrics, not
            // tight ink bounds — ink bounds clip descenders (cut-off tooltips)
            // and stack consecutive lines on top of each other (NPC dialog
            // links drawn over body text)
            int explicitLines = 1;
            foreach (var ch in text)
                if (ch == '\n') explicitLines++;
            float lineSpacing = LineSpacingPx(sixFont);
            int wrappedLines = Math.Max(1, (int)Math.Round(size.Height / lineSpacing));
            int lines = Math.Max(explicitLines, wrappedLines);

            return new Size((int)Math.Ceiling(size.Width) + 2, (int)Math.Ceiling(lines * lineSpacing) + 1);
        }

        public static Size MeasureText(Graphics graphics, string text, Font font)
        {
            return MeasureText(text, font);
        }

        public static Size MeasureText(Graphics graphics, string text, Font font, Size proposedSize)
        {
            var size = MeasureText(text, font);
            if (proposedSize.Width > 0 && size.Width > proposedSize.Width)
                size = new Size(proposedSize.Width, size.Height);
            return size;
        }

        public static Size MeasureText(Graphics graphics, string text, Font font, Size proposedSize, TextFormatFlags flags)
        {
            if ((flags & TextFormatFlags.WordBreak) != 0 && proposedSize.Width > 0)
            {
                // wrap text at the proposed width and measure the wrapped block
                // with line-box metrics (see the 2-arg overload)
                var sixFont = GetFont(font);
                var options = new TextOptions(sixFont)
                {
                    Dpi = 96,
                    WrappingLength = proposedSize.Width,
                };
                var measured = TextMeasurer.MeasureSize(text, options);
                int lines = Math.Max(1, (int)Math.Round(measured.Height / LineSpacingPx(sixFont)));
                return new Size(proposedSize.Width, (int)Math.Ceiling(lines * LineSpacingPx(sixFont)) + 1);
            }

            return MeasureText(graphics, text, font, proposedSize);
        }

        // renders text exactly as DrawText does and returns the ink extents —
        // lets callers derive exact glyph advance positions (link offsets)
        public static System.Drawing.Rectangle RenderInkBounds(string text, Font font)
        {
            var sixFont = GetFont(font);
            var options = new TextOptions(sixFont) { Dpi = 96 };
            var approx = TextMeasurer.MeasureSize(text, options);
            int w = (int)Math.Ceiling(approx.Width) + 16;
            int h = (int)Math.Ceiling(approx.Height) + 16;
            if (w < 1) w = 1;
            if (h < 1) h = 1;

            using (var image = new SixLabors.ImageSharp.Image<Rgba32>(w, h))
            {
                image.Mutate(ctx => ctx.DrawText(new RichTextOptions(sixFont) { Dpi = 96 }, text,
                    new Rgba32(255, 255, 255, 255)));

                int minX = w, maxX = -1, minY = h, maxY = -1;
                image.ProcessPixelRows(accessor =>
                {
                    for (int yy = 0; yy < accessor.Height; yy++)
                    {
                        var row = accessor.GetRowSpan(yy);
                        for (int xx = 0; xx < accessor.Width; xx++)
                        {
                            if (row[xx].A > 8)
                            {
                                if (xx < minX) minX = xx;
                                if (xx > maxX) maxX = xx;
                                if (yy < minY) minY = yy;
                                if (yy > maxY) maxY = yy;
                            }
                        }
                    }
                });

                if (maxX < minX)
                    return System.Drawing.Rectangle.Empty;
                return new System.Drawing.Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
            }
        }

        public static void DrawText(Graphics graphics, string text, Font font, Rectangle bounds, Color colour, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text)) return;

            var sixFont = GetFont(font);

            // reproduce GDI+ rect semantics: alignment anchors INSIDE the rect.
            // SixLabors aligns relative to the Origin point (no layout rect in
            // 2.x), so compute the draw origin from the measured text block —
            // anchoring on Origin drew centered labels half outside their box
            // (the minimap map-name rode above its header band).
            Size textSize = MeasureTextForDraw(text, font, bounds, flags);

            var origin = new SixLabors.ImageSharp.PointF(bounds.X, bounds.Y);
            if ((flags & TextFormatFlags.HorizontalCenter) != 0)
                origin.X = bounds.X + Math.Max(0, (bounds.Width - textSize.Width) / 2f);
            else if ((flags & TextFormatFlags.Right) != 0)
                origin.X = Math.Max(bounds.X, bounds.Right - textSize.Width);
            if ((flags & TextFormatFlags.VerticalCenter) != 0)
                origin.Y = bounds.Y + Math.Max(0, (bounds.Height - textSize.Height) / 2f);
            else if ((flags & TextFormatFlags.Bottom) != 0)
                origin.Y = bounds.Bottom - textSize.Height;

            // WordBreak labels: only apply a wrapping length when the box
            // is genuinely multi-line. Single-line AutoSize boxes must NOT
            // re-wrap: ImageSharp's wrapped layout accumulates advance
            // rounding and breaks the tail onto a clipped second line even
            // when the natural width fits the box (CJK item tooltips were
            // cut mid-sentence).
            float wrappingLength = float.PositiveInfinity;
            if ((flags & TextFormatFlags.WordBreak) != 0 && bounds.Height > LineSpacingPx(sixFont) + 4)
                wrappingLength = bounds.Width + 3;

            var options = new SixLabors.ImageSharp.Drawing.Processing.RichTextOptions(sixFont)
            {
                Origin = origin,
                Dpi = 96,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                WrappingLength = wrappingLength,
            };

            graphics.Image.Mutate(ctx => ctx.DrawText(options, text,
                new Rgba32(colour.R, colour.G, colour.B, colour.A)));
        }

        // the text-block size DrawText centers with: same metrics MeasureText
        // returns, but wrapping measured against the draw bounds
        static Size MeasureTextForDraw(string text, Font font, Rectangle bounds, TextFormatFlags flags)
        {
            if ((flags & TextFormatFlags.WordBreak) != 0 && bounds.Width > 0
                && bounds.Height > LineSpacingPx(GetFont(font)) + 4)
            {
                var sixFont = GetFont(font);
                var options = new TextOptions(sixFont) { Dpi = 96, WrappingLength = bounds.Width };
                var measured = TextMeasurer.MeasureSize(text, options);
                int lines = Math.Max(1, (int)Math.Round(measured.Height / LineSpacingPx(sixFont)));
                return new Size(bounds.Width, (int)Math.Ceiling(lines * LineSpacingPx(sixFont)) + 1);
            }
            return MeasureText(text, font);
        }
    }

    // KNI's System.Drawing.Color.FromName has no colour-name table and returns
    // empty (invisible) for every name, so NPC {Colour/Text} markers rendered
    // black-on-black. Name lookup lives here instead.
    public static class ColorCompat
    {
        private static readonly System.Collections.Generic.Dictionary<string, Color> Named =
            new(System.StringComparer.OrdinalIgnoreCase);

        static ColorCompat()
        {
            // standard .NET/web named colours used by NPC scripts
            foreach (var entry in new[]
            {
                "AliceBlue=240,248,255", "AntiqueWhite=250,235,215", "Aqua=0,255,255",
                "Aquamarine=127,255,212", "Azure=240,255,255", "Beige=245,245,220",
                "Bisque=255,228,196", "Black=0,0,0", "BlanchedAlmond=255,235,205",
                "Blue=0,0,255", "BlueViolet=138,43,226", "Brown=165,42,42",
                "BurlyWood=222,184,135", "CadetBlue=95,158,160", "Chartreuse=127,255,0",
                "Chocolate=210,105,30", "Coral=255,127,80", "CornflowerBlue=100,149,237",
                "Cornsilk=255,248,220", "Crimson=220,20,60", "Cyan=0,255,255",
                "DarkBlue=0,0,139", "DarkCyan=0,139,139", "DarkGoldenrod=184,134,11",
                "DarkGray=169,169,169", "DarkGreen=0,100,0", "DarkKhaki=189,183,107",
                "DarkMagenta=139,0,139", "DarkOliveGreen=85,107,47", "DarkOrange=255,140,0",
                "DarkOrchid=153,50,204", "DarkRed=139,0,0", "DarkSalmon=233,150,122",
                "DarkSeaGreen=143,188,143", "DarkSlateBlue=72,61,139",
                "DarkSlateGray=47,79,79", "DarkTurquoise=0,206,209", "DarkViolet=148,0,211",
                "DeepPink=255,20,147", "DeepSkyBlue=0,191,255", "DimGray=105,105,105",
                "DodgerBlue=30,144,255", "Firebrick=178,34,34", "FloralWhite=255,250,240",
                "ForestGreen=34,139,34", "Fuchsia=255,0,255", "Gainsboro=220,220,220",
                "GhostWhite=248,248,255", "Gold=255,215,0", "Goldenrod=218,165,32",
                "Gray=128,128,128", "Green=0,128,0", "GreenYellow=173,255,47",
                "Honeydew=240,255,240", "HotPink=255,105,180", "IndianRed=205,92,92",
                "Indigo=75,0,130", "Ivory=255,255,240", "Khaki=240,230,140",
                "Lavender=230,230,250", "LavenderBlush=255,240,245", "LawnGreen=124,252,0",
                "LemonChiffon=255,250,205", "LightBlue=173,216,230", "LightCoral=240,128,128",
                "LightCyan=224,255,255", "LightGoldenrodYellow=250,250,210",
                "LightGray=211,211,211", "LightGreen=144,238,144", "LightPink=255,182,193",
                "LightSalmon=255,160,122", "LightSeaGreen=32,178,170",
                "LightSkyBlue=135,206,250", "LightSlateGray=119,136,153",
                "LightSteelBlue=176,196,222", "LightYellow=255,255,224", "Lime=0,255,0",
                "LimeGreen=50,205,50", "Linen=250,240,230", "Magenta=255,0,255",
                "Maroon=128,0,0", "MediumAquamarine=102,205,170",
                "MediumBlue=0,0,205", "MediumOrchid=186,85,211",
                "MediumPurple=147,112,219", "MediumSeaGreen=60,179,113",
                "MediumSlateBlue=123,104,238", "MediumSpringGreen=0,250,154",
                "MediumTurquoise=72,209,204", "MediumVioletRed=199,21,133",
                "MidnightBlue=25,25,112", "MintCream=245,255,250", "MistyRose=255,228,225",
                "Moccasin=255,228,181", "NavajoWhite=255,222,173", "Navy=0,0,128",
                "OldLace=253,245,230", "Olive=128,128,0", "OliveDrab=107,142,35",
                "Orange=255,165,0", "OrangeRed=255,69,0", "Orchid=218,112,214",
                "PaleGoldenrod=238,232,170", "PaleGreen=152,251,152",
                "PaleTurquoise=175,238,238", "PaleVioletRed=219,112,147",
                "PapayaWhip=255,239,213", "PeachPuff=255,218,185", "Peru=205,133,63",
                "Pink=255,192,203", "Plum=221,160,221", "PowderBlue=176,224,230",
                "Purple=128,0,128", "Red=255,0,0", "RosyBrown=188,143,143",
                "RoyalBlue=65,105,225", "SaddleBrown=139,69,19", "Salmon=250,128,114",
                "SandyBrown=244,164,96", "SeaGreen=46,139,87", "SeaShell=255,245,238",
                "Sienna=160,82,45", "Silver=192,192,192", "SkyBlue=135,206,235",
                "SlateBlue=106,90,205", "SlateGray=112,128,144", "Snow=255,250,250",
                "SpringGreen=0,255,127", "SteelBlue=70,130,180", "Tan=210,180,140",
                "Teal=0,128,128", "Thistle=216,191,216", "Tomato=255,99,71",
                "Turquoise=64,224,208", "Violet=238,130,238", "Wheat=245,222,179",
                "White=255,255,255", "WhiteSmoke=245,245,245", "Yellow=255,255,0",
                "YellowGreen=154,205,50",
            })
            {
                var split = entry.Split('=');
                var rgb = split[1].Split(',');
                Named[split[0]] = Color.FromArgb(255,
                    byte.Parse(rgb[0]), byte.Parse(rgb[1]), byte.Parse(rgb[2]));
            }
        }

        public static Color FromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return Color.White;
            return Named.TryGetValue(name.Trim(), out var colour) ? colour : Color.White;
        }
    }
}
