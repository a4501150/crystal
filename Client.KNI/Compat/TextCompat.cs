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

    // pixel-surface facade the ported controls draw into (supports Retina scale > 1x)
    public class Graphics : IDisposable
    {
        internal Image<Rgba32> Image;
        public float Scale { get; }
        public int LogicalWidth { get; }
        public int LogicalHeight { get; }
        public int Width => LogicalWidth;
        public int Height => LogicalHeight;
        public float DpiX => 96f;

        public Graphics(int width, int height, float scale = 1f)
        {
            Scale = MathF.Max(1f, scale);
            LogicalWidth = Math.Max(1, width);
            LogicalHeight = Math.Max(1, height);
            int pw = Math.Max(1, (int)MathF.Round(LogicalWidth * Scale));
            int ph = Math.Max(1, (int)MathF.Round(LogicalHeight * Scale));
            Image = new Image<Rgba32>(pw, ph);
        }

        public void Clear(Color colour)
        {
            Image.Mutate(ctx => ctx.Fill(new Rgba32(colour.R, colour.G, colour.B, colour.A)));
        }

        public void FillRectangle(Color colour, int x, int y, int width, int height)
        {
            Image.Mutate(ctx => ctx.Fill(new Rgba32(colour.R, colour.G, colour.B, colour.A),
                new SixLabors.ImageSharp.RectangleF(x * Scale, y * Scale, width * Scale, height * Scale)));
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
        static FontFamily[] _fallbacks = Array.Empty<FontFamily>();

        static TextRenderer()
        {
            _collection = new FontCollection();
            TryLoadFont();
        }

        static bool SupportsCjk(FontFamily family)
        {
            try
            {
                var probe = family.CreateFont(14f);
                return probe.TryGetGlyphs(new SixLabors.Fonts.Unicode.CodePoint('传'), out var glyphs) && glyphs.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        static float _visualSizeScale = 1f;

        static void TryLoadFont()
        {
            // Load crisp macOS CJK + Latin fonts first, with full fallback chain so zero tofu boxes appear.
            string[] candidates =
            {
                Path.Combine(AppContext.BaseDirectory, "Fonts", "Client.ttf"),
                "/System/Library/Fonts/Hiragino Sans GB.ttc",
                "/System/Library/Fonts/STHeiti Medium.ttc",
                "/System/Library/Fonts/Supplemental/Arial Unicode.ttf",
                "/System/Library/Fonts/Helvetica.ttc",
                "/System/Library/Fonts/SFNS.ttf",
            };

            var loaded = new System.Collections.Generic.List<FontFamily>();
            var seenNames = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var path in candidates)
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    if (path.EndsWith(".ttc", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var fam in _collection.AddCollection(path))
                        {
                            if (seenNames.Add(fam.Name))
                                loaded.Add(fam);
                        }
                    }
                    else
                    {
                        var fam = _collection.Add(path);
                        if (seenNames.Add(fam.Name))
                            loaded.Add(fam);
                    }
                }
                catch { }
            }

            // Pick the first crisp CJK-capable family as primary, keep the rest as fallbacks.
            foreach (var fam in loaded)
            {
                if (SupportsCjk(fam))
                {
                    _family = fam;
                    break;
                }
            }

            if (!_family.HasValue && loaded.Count > 0)
                _family = loaded[0];

            if (_family.HasValue)
            {
                var fb = new System.Collections.Generic.List<FontFamily>();
                foreach (var fam in loaded)
                {
                    if (!string.Equals(fam.Name, _family.Value.Name, StringComparison.OrdinalIgnoreCase))
                        fb.Add(fam);
                }
                _fallbacks = fb.ToArray();

                // Hiragino Sans GB / STHeiti render ~13% taller than the Windows Tahoma / Arial metrics
                // that Mir2's fixed 14-18px label boxes were authored for; normalize so glyphs fit
                // comfortably inside every fixed-height container without clipping.
                if (_family.Value.Name.IndexOf("Hiragino", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    _family.Value.Name.IndexOf("Heiti", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _visualSizeScale = 0.87f;
                }

                Console.WriteLine($"[TextRenderer] Primary font: {_family.Value.Name} (scale={_visualSizeScale:0.00}, +{_fallbacks.Length} fallbacks)");
                return;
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
            var family = _family ?? SystemFonts.Get("Arial");
            var sixStyle = SixLabors.Fonts.FontStyle.Regular;
            if (font != null)
            {
                if (font.Style == FontStyle.Bold) sixStyle = SixLabors.Fonts.FontStyle.Bold;
                else if (font.Style == FontStyle.Italic) sixStyle = SixLabors.Fonts.FontStyle.Italic;
            }
            float rawSize = font?.Size > 0f ? font.Size : 8f;
            float size = MathF.Max(5.5f, rawSize * _visualSizeScale);
            try
            {
                return family.CreateFont(size, sixStyle);
            }
            catch
            {
                return family.CreateFont(size, SixLabors.Fonts.FontStyle.Regular);
            }
        }

        // baseline-to-baseline distance in pixels (GDI+ Font.GetHeight equivalent),
        // derived from measurement with both Latin and CJK probe glyphs so CJK AutoSize
        // boxes never under-size and clip the top strokes of tall Chinese characters.
        static float LineSpacingPx(SixLabors.Fonts.Font sixFont)
        {
            var options = new TextOptions(sixFont) { Dpi = 96, FallbackFontFamilies = _fallbacks };
            var one = TextMeasurer.MeasureSize("Ag传", options);
            var two = TextMeasurer.MeasureSize("Ag传\nAg传", options);
            var ink = TextMeasurer.MeasureBounds("Ag传", options);
            return MathF.Max(MathF.Max(one.Height, two.Height - one.Height), ink.Height + 2f);
        }

        public static Size MeasureText(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return Size.Empty;

            var sixFont = GetFont(font);
            var options = new TextOptions(sixFont) { Dpi = 96, FallbackFontFamilies = _fallbacks };
            var size = TextMeasurer.MeasureSize(text, options);
            var ink = TextMeasurer.MeasureBounds(text, options);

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

            float h = MathF.Max(lines * lineSpacing, ink.Height + 2f);
            float w = MathF.Max(size.Width, ink.Width + MathF.Max(0f, ink.X));
            return new Size((int)Math.Ceiling(w) + 2, (int)Math.Ceiling(h) + 2);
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
                    FallbackFontFamilies = _fallbacks,
                };
                var measured = TextMeasurer.MeasureSize(text, options);
                float spacing = LineSpacingPx(sixFont);
                int lines = Math.Max(1, (int)Math.Round(measured.Height / spacing));
                return new Size(proposedSize.Width, (int)Math.Ceiling(lines * spacing) + 1);
            }

            return MeasureText(graphics, text, font, proposedSize);
        }

        // renders text exactly as DrawText does and returns the ink extents —
        // lets callers derive exact glyph advance positions (link offsets)
        public static System.Drawing.Rectangle RenderInkBounds(string text, Font font)
        {
            var sixFont = GetFont(font);
            var options = new TextOptions(sixFont) { Dpi = 96, FallbackFontFamilies = _fallbacks };
            var approx = TextMeasurer.MeasureSize(text, options);
            int w = (int)Math.Ceiling(approx.Width) + 16;
            int h = (int)Math.Ceiling(approx.Height) + 16;
            if (w < 1) w = 1;
            if (h < 1) h = 1;

            using (var image = new SixLabors.ImageSharp.Image<Rgba32>(w, h))
            {
                image.Mutate(ctx => ctx.DrawText(new RichTextOptions(sixFont) { Dpi = 96, FallbackFontFamilies = _fallbacks }, text,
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

        /// <summary>
        /// Exact typographic advance width of a span (preserving leading and trailing spaces)
        /// for single-pass inline rich-text layout and accurate text-input caret positioning.
        /// </summary>
        public static float MeasureAdvance(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0f;

            var sixFont = GetFont(font);
            var options = new TextOptions(sixFont) { Dpi = 96f, FallbackFontFamilies = _fallbacks };

            // SixLabors may trim trailing whitespace in MeasureAdvance; bracket with '|' when
            // whitespace is present at the start/end so trailing spaces keep full advance width.
            if (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[text.Length - 1]))
            {
                float withProbes = TextMeasurer.MeasureAdvance("|" + text + "|", options).Width;
                float probes = TextMeasurer.MeasureAdvance("||", options).Width;
                return MathF.Max(0f, withProbes - probes);
            }

            float adv = TextMeasurer.MeasureAdvance(text, options).Width;
            if (adv > 0f) return adv;

            float fbProbes = TextMeasurer.MeasureAdvance("|" + text + "|", options).Width;
            float fbEmpty = TextMeasurer.MeasureAdvance("||", options).Width;
            return MathF.Max(0f, fbProbes - fbEmpty);
        }

        /// <summary>
        /// Returns the vertically centered caret top Y and height matching <see cref="GetLineOriginY"/>
        /// so single-line text inputs draw a steady, optically centered caret regardless of glyph height.
        /// </summary>
        public static void GetCaretVerticalMetrics(Font font, int boundsHeight, out int caretY, out int caretHeight)
        {
            var sixFont = GetFont(font);
            var options = new TextOptions(sixFont) { Dpi = 96f, FallbackFontFamilies = _fallbacks };
            FontRectangle probe = TextMeasurer.MeasureBounds("Ag传", options);
            float originY = GetLineOriginY(font, boundsHeight, out _);

            if (probe.Height > 0f)
            {
                int top = Math.Max(0, (int)MathF.Floor(originY + probe.Y) - 1);
                int bot = Math.Min(boundsHeight, (int)MathF.Ceiling(originY + probe.Bottom) + 1);
                caretY = top;
                caretHeight = Math.Max(8, Math.Min(boundsHeight - top, bot - top));
            }
            else
            {
                caretHeight = Math.Max(8, Math.Min(boundsHeight, font?.Height ?? 12));
                caretY = Math.Max(0, (boundsHeight - caretHeight) / 2);
            }
        }

        /// <summary>
        /// Computes one shared vertical draw origin (and underline Y) for all inline spans on a
        /// rich-text line so plain, coloured, and hyperlink spans share the exact same baseline.
        /// </summary>
        public static float GetLineOriginY(Font font, int boundsHeight, out float underlineY)
        {
            var sixFont = GetFont(font);
            var options = new TextOptions(sixFont) { Dpi = 96f, FallbackFontFamilies = _fallbacks };
            FontRectangle probe = TextMeasurer.MeasureBounds("Ag传", options);

            float originY = probe.Height > 0f && probe.Height <= boundsHeight
                ? (boundsHeight - probe.Height) / 2f - probe.Y
                : MathF.Max(0f, -probe.Y);

            if (probe.Height > 0f && originY + probe.Y < 0.5f)
                originY = 0.5f - probe.Y;

            underlineY = probe.Height > 0f
                ? MathF.Min(boundsHeight - 1f, originY + probe.Bottom + 0.5f)
                : MathF.Max(1f, boundsHeight - 2f);

            return originY;
        }

        /// <summary>
        /// Draws a single inline rich-text span at exact logical coordinates (x, y) into a
        /// Retina-scaled Graphics surface.
        /// </summary>
        public static void DrawSpan(Graphics graphics, string text, Font font, float x, float y, Color colour)
        {
            if (string.IsNullOrEmpty(text) || graphics == null) return;

            var sixFont = GetFont(font);
            float scale = graphics.Scale;
            var options = new SixLabors.ImageSharp.Drawing.Processing.RichTextOptions(sixFont)
            {
                Origin = new SixLabors.ImageSharp.PointF(x * scale, y * scale),
                Dpi = 96f * scale,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                WrappingLength = float.PositiveInfinity,
                FallbackFontFamilies = _fallbacks,
            };

            graphics.Image.Mutate(ctx => ctx.DrawText(options, text,
                new Rgba32(colour.R, colour.G, colour.B, colour.A)));
        }

        public static void DrawText(Graphics graphics, string text, Font font, Rectangle bounds, Color colour, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text)) return;

            var sixFont = GetFont(font);
            float scale = graphics?.Scale ?? 1f;

            // reproduce GDI+ rect semantics: alignment anchors INSIDE the rect.
            // SixLabors aligns relative to the Origin point (no layout rect in
            // 2.x), so compute the draw origin from the measured text block —
            // anchoring on Origin drew centered labels half outside their box
            // (the minimap map-name rode above its header band).
            Size textSize = MeasureTextForDraw(text, font, bounds, flags);

            // WordBreak labels: only apply a wrapping length when the box
            // is genuinely multi-line. Single-line AutoSize boxes must NOT
            // re-wrap: ImageSharp's wrapped layout accumulates advance
            // rounding and breaks the tail onto a clipped second line even
            // when the natural width fits the box (CJK item tooltips were
            // cut mid-sentence).
            bool multiLineWrap = (flags & TextFormatFlags.WordBreak) != 0 && bounds.Height > LineSpacingPx(sixFont) + 4;
            float logicalWrap = multiLineWrap ? bounds.Width + 3 : float.PositiveInfinity;

            // Measure actual glyph ink bounds so macOS CJK ascenders never clip above y=0
            // and vertically-centered labels align optically rather than by em-box top.
            var probeOpts = new TextOptions(sixFont)
            {
                Dpi = 96f,
                WrappingLength = logicalWrap,
                FallbackFontFamilies = _fallbacks,
            };
            FontRectangle ink = TextMeasurer.MeasureBounds(text, probeOpts);

            var origin = new SixLabors.ImageSharp.PointF(bounds.X, bounds.Y);
            if ((flags & TextFormatFlags.HorizontalCenter) != 0)
            {
                if (ink.Width > 0f)
                {
                    float padX = Math.Max(0f, (bounds.Width - ink.Width) / 2f);
                    origin.X = bounds.X + padX - ink.X;
                }
                else
                {
                    origin.X = bounds.X + Math.Max(0f, (bounds.Width - textSize.Width) / 2f);
                }
            }
            else if ((flags & TextFormatFlags.Right) != 0)
            {
                origin.X = Math.Max(bounds.X, bounds.Right - textSize.Width);
            }

            bool singleLine = !multiLineWrap && !text.Contains('\n');

            if ((flags & TextFormatFlags.VerticalCenter) != 0)
            {
                if (ink.Height > 0f && ink.Height <= bounds.Height)
                    origin.Y = bounds.Y + (bounds.Height - ink.Height) / 2f - ink.Y;
                else
                    origin.Y = bounds.Y + Math.Max(0f, (bounds.Height - textSize.Height) / 2f);
            }
            else if ((flags & TextFormatFlags.Bottom) != 0)
            {
                origin.Y = ink.Height > 0f ? bounds.Bottom - ink.Bottom : bounds.Bottom - textSize.Height;
            }
            else if (singleLine && ink.Height > 0f && ink.Height <= bounds.Height)
            {
                // Single-line top-aligned labels (e.g. AutoSize HUD labels): place ink cleanly
                // inside bounds with balanced top/bottom margin so ascenders and outlines never clip.
                origin.Y = bounds.Y + (bounds.Height - ink.Height) / 2f - ink.Y;
            }

            // Guarantee the topmost glyph ink pixel never extends above bounds.Y (prevents
            // the top pixels of CJK/ascender glyphs from getting cut off inside tight containers).
            if (ink.Height > 0f && origin.Y + ink.Y < bounds.Y + 0.5f)
                origin.Y = bounds.Y + 0.5f - ink.Y;

            // Keep the bottommost ink pixel inside the container when the text fits,
            // without ever pushing the top edge back above bounds.Y.
            if (ink.Height > 0f && ink.Height + 1f <= bounds.Height && origin.Y + ink.Bottom > bounds.Bottom)
                origin.Y = Math.Max(bounds.Y + 0.5f - ink.Y, bounds.Bottom - ink.Bottom);

            float wrappingLength = float.IsPositiveInfinity(logicalWrap) ? float.PositiveInfinity : logicalWrap * scale;

            var options = new SixLabors.ImageSharp.Drawing.Processing.RichTextOptions(sixFont)
            {
                Origin = new SixLabors.ImageSharp.PointF(origin.X * scale, origin.Y * scale),
                Dpi = 96f * scale,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                WrappingLength = wrappingLength,
                FallbackFontFamilies = _fallbacks,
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
                var options = new TextOptions(sixFont) { Dpi = 96, WrappingLength = bounds.Width, FallbackFontFamilies = _fallbacks };
                var measured = TextMeasurer.MeasureSize(text, options);
                float spacing = LineSpacingPx(sixFont);
                int lines = Math.Max(1, (int)Math.Round(measured.Height / spacing));
                return new Size(bounds.Width, (int)Math.Ceiling(lines * spacing) + 1);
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
