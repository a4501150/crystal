using System;
using System.Drawing;
using System.IO;
using System.Text.Json;
using Client.MirGraphics;
using Microsoft.Xna.Framework.Graphics;
using Shared.Assets;
using XnaRectangle = Microsoft.Xna.Framework.Rectangle;

namespace Client.MirUi
{
    public enum UiThemeKind
    {
        /// <summary>Authentic painted Mir2 ornate bronze/gold filigree + jade footer + dark floral watermark.</summary>
        OrnateBronze,
    }

    public enum WindowFooterStyle
    {
        /// <summary>Tall stone/metallic footer bar (36px) with ornate bottom-corner gold filigree.</summary>
        HeavyBar,
        /// <summary>Tall stone/metallic footer bar (36px) without bottom-corner gold filigree triangles, ideal for compact sidebars and utility panels.</summary>
        HeavyBarClean,
        /// <summary>Compact ornate bottom bevel (14px) for tight panels and HUD widgets.</summary>
        Slim,
    }

    public readonly struct WindowLayoutRects
    {
        public readonly Rectangle Header;
        public readonly Rectangle Content;
        public readonly Rectangle Footer;

        public WindowLayoutRects(Rectangle header, Rectangle content, Rectangle footer)
        {
            Header = header;
            Content = content;
            Footer = footer;
        }
    }

    /// <summary>
    /// Runtime loader and low-level drawing engine for the compiled 2x Retina <c>UiKit</c> atlas
    /// (<c>GameData/AssetsCompiled/atlases/UiKit/</c>).
    ///
    /// All parts of both themes live on a single lossless 2x WebP atlas page, so an entire
    /// multi-section dialog renders in one GPU texture bind with crisp Retina bevels and zero seams.
    /// </summary>
    public static class UiKit
    {
        private static readonly object InitLock = new object();
        private static AtlasLibrary _atlas;
        private static UiKitManifest _manifest;
        private static bool _initialized;

        public static UiThemeKind DefaultTheme { get; set; } = UiThemeKind.OrnateBronze;

        public static readonly Color GoldTitleColour = Color.FromArgb(245, 224, 174);
        public static readonly Color WarmBodyColour = Color.FromArgb(232, 228, 218);
        public static readonly Color MutedLabelColour = Color.FromArgb(176, 178, 186);
        public static readonly Color GoldValueColour = Color.FromArgb(255, 224, 118);
        public static readonly Color CreditValueColour = Color.FromArgb(166, 226, 255);
        public static readonly Color PositiveColour = Color.FromArgb(132, 236, 152);
        public static readonly Color DangerColour = Color.FromArgb(255, 118, 108);

        public static bool IsChinese() =>
            string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);

        public static string L(string zh, string en) => IsChinese() ? zh : en;

        public static void DrawListRow(Rectangle rect, bool selected, bool hovered)
        {
            if (selected)
            {
                DXManager.FillRect(rect, Color.FromArgb(148, 86, 62, 24));
                DXManager.StrokeRect(rect, Color.FromArgb(230, 218, 178, 92), 1);
            }
            else if (hovered)
            {
                DXManager.FillRect(rect, Color.FromArgb(92, 54, 42, 22));
                DXManager.StrokeRect(rect, Color.FromArgb(160, 146, 118, 66), 1);
            }
        }

        public static string ThemeKey(UiThemeKind theme) => "bronze";

        private static void EnsureLoaded()
        {
            if (_initialized) return;
            lock (InitLock)
            {
                if (_initialized) return;
                _initialized = true;
                try
                {
                    string dir = Path.Combine(AssetLibraryResolver.AtlasRoot, "UiKit");
                    string kitJson = Path.Combine(dir, "uikit.json");
                    if (!File.Exists(kitJson)) return;
                    _manifest = JsonSerializer.Deserialize<UiKitManifest>(File.ReadAllText(kitJson));
                    if (_manifest == null) return;
                    _atlas = new AtlasLibrary("UiKit");
                }
                catch
                {
                    _manifest = null;
                    _atlas = null;
                }
            }
        }

        /// <summary>
        /// Pre-warms the UiKit GPU page during Update so macOS OpenGL never uploads a texture
        /// mid-Draw (avoiding the macOS backbuffer purple-flash hazard).
        /// </summary>
        public static void Prewarm()
        {
            EnsureLoaded();
            if (_atlas != null && _manifest != null && _manifest.Parts.Count > 0)
                _atlas.EnsureFrameLoaded(0);
        }

        public static bool IsAvailable
        {
            get
            {
                EnsureLoaded();
                return _atlas != null && _manifest != null;
            }
        }

        public static UiKitThemeMetrics GetMetrics(UiThemeKind theme)
        {
            EnsureLoaded();
            string key = ThemeKey(theme);
            if (_manifest?.Themes != null && _manifest.Themes.TryGetValue(key, out var m))
                return m;
            return new UiKitThemeMetrics();
        }

        public static bool TryGetPart(UiThemeKind theme, string partName,
            out Texture2D texture, out XnaRectangle sourceRect, out UiKitPartEntry part, out float scale)
        {
            EnsureLoaded();
            texture = null;
            sourceRect = XnaRectangle.Empty;
            part = null;
            scale = 1f;
            if (_atlas == null || _manifest == null) return false;

            string fullKey = ThemeKey(theme) + "/" + partName;
            if (!_manifest.Parts.TryGetValue(fullKey, out part)) return false;

            return _atlas.TryGetTextureRegion(part.Index, out texture, out sourceRect, out _, out scale);
        }

        private static bool IsHeavyFooter(WindowFooterStyle footer) =>
            footer == WindowFooterStyle.HeavyBar || footer == WindowFooterStyle.HeavyBarClean;

        public static WindowLayoutRects GetWindowLayout(UiThemeKind theme, int width, int height,
            WindowFooterStyle footer, bool showHeader = true)
        {
            var m = GetMetrics(theme);
            bool heavy = IsHeavyFooter(footer);
            int topH = showHeader ? m.HeaderHeight : m.SlimBottomHeight;
            int botH = heavy ? m.FooterHeight : m.SlimBottomHeight;
            int side = m.SideBorderWidth;

            var header = showHeader
                ? new Rectangle(side + 4, 4, Math.Max(0, width - (side + 4) * 2), Math.Max(18, topH - 12))
                : Rectangle.Empty;

            var content = new Rectangle(
                side + 2,
                topH + 2,
                Math.Max(0, width - (side + 2) * 2),
                Math.Max(0, height - topH - botH - 4));

            var footerRect = heavy
                ? new Rectangle(side + 4, height - botH + 6, Math.Max(0, width - (side + 4) * 2), Math.Max(0, botH - 11))
                : Rectangle.Empty;

            return new WindowLayoutRects(header, content, footerRect);
        }

        // ------------------------------------------------------------------
        // High-Level Composite Window Frame (15-slice / 3-band + watermark)
        // ------------------------------------------------------------------

        public static void DrawWindowFrame(UiThemeKind theme, int x, int y, int width, int height,
            WindowFooterStyle footer = WindowFooterStyle.HeavyBar,
            bool showWatermark = true,
            bool showHeader = true,
            float opacity = 1f)
        {
            if (width <= 0 || height <= 0) return;
            EnsureLoaded();
            if (_atlas == null || _manifest == null)
            {
                OrnateFrame.Draw(x, y, width, height);
                return;
            }

            var m = GetMetrics(theme);
            bool heavy = IsHeavyFooter(footer);
            int topH = showHeader ? m.HeaderHeight : m.SlimBottomHeight;
            int botH = heavy ? m.FooterHeight : m.SlimBottomHeight;
            int sideW = m.SideBorderWidth;

            // Clamp gracefully if caller requests a very tiny panel
            if (width < sideW * 2 + 4 || height < topH + botH + 2)
            {
                DrawNineSlice(theme, "tooltip", x, y, width, height, opacity: opacity);
                return;
            }

            // 1. Interior seamless 2D textured background (strictly inside outer bevels)
            int inX = x + Math.Max(2, sideW - 3);
            int inY = y + Math.Max(2, topH - 3);
            int inW = Math.Max(1, width - Math.Max(2, sideW - 3) * 2);
            int inH = Math.Max(1, height - Math.Max(2, topH - 3) - Math.Max(2, botH - 3));
            DrawTiled2D(theme, "win_bg", inX, inY, inW, inH, Color.White, opacity);

            // 2. Optional authentic organic watermark decals (anchored top & bottom, never tiled)
            if (showWatermark && inW >= 72 && inH >= 64)
            {
                DrawWatermarkAnchored(theme, "win_watermark_top", inX + 2, inY + 2, inW - 4, inH - 4, anchorBottom: false, opacity * 0.92f);
                if (inH >= 150)
                    DrawWatermarkAnchored(theme, "win_watermark_bot", inX + 2, inY + 2, inW - 4, inH - 4, anchorBottom: true, opacity * 0.92f);
            }

            // Subtle inner shadow rim right inside the border rails for tactile depth
            int innerX = x + sideW;
            int innerY = y + topH;
            int innerW = Math.Max(0, width - sideW * 2);
            int innerH = Math.Max(0, height - topH - botH);
            if (innerW > 6 && innerH > 6)
            {
                byte va = (byte)(64 * Math.Clamp(opacity, 0f, 1f));
                var vig = Color.FromArgb(va, 0, 0, 0);
                DXManager.FillRect(new Rectangle(innerX, innerY, innerW, 3), vig);
                DXManager.FillRect(new Rectangle(innerX, innerY + innerH - 3, innerW, 3), vig);
                DXManager.FillRect(new Rectangle(innerX, innerY, 3, innerH), vig);
                DXManager.FillRect(new Rectangle(innerX + innerW - 3, innerY, 3, innerH), vig);
            }

            // 3. Seamless left & right vertical gold/cobalt side rails
            int sideH = height - topH - botH;
            if (sideH > 0)
            {
                DrawTiledY(theme, "win_left", x, y + topH, sideW, sideH, Color.White, opacity);
                DrawTiledY(theme, "win_right", x + width - sideW, y + topH, sideW, sideH, Color.White, opacity);
            }

            // 4. Top header cap (corners + seamless horizontal header strip)
            if (showHeader)
            {
                int cw = Math.Min(m.HeaderCornerWidth, width / 2);
                int midW = width - cw * 2;
                if (midW > 0)
                    DrawTiledX(theme, "win_top", x + cw, y, midW, topH, Color.White, opacity);
                DrawPart(theme, "win_tl", x, y, cw, topH, Color.White, opacity);
                DrawPart(theme, "win_tr", x + width - cw, y, cw, topH, Color.White, opacity);
            }
            else
            {
                // Headerless compact top cap using vertically flipped slim bottom rail
                int cw = Math.Min(m.SlimCornerWidth, width / 2);
                int midW = width - cw * 2;
                if (midW > 0)
                    DrawTiledX(theme, "win_slim_mid", x + cw, y, midW, topH, Color.White, opacity, SpriteEffects.FlipVertically);
                DrawPart(theme, "win_slim_bl", x, y, cw, topH, Color.White, opacity, SpriteEffects.FlipVertically);
                DrawPart(theme, "win_slim_br", x + width - cw, y, cw, topH, Color.White, opacity, SpriteEffects.FlipVertically);
            }

            // 5. Bottom cap (HeavyBar / HeavyBarClean stone footer OR Slim ornate bevel)
            if (heavy)
            {
                bool clean = footer == WindowFooterStyle.HeavyBarClean;
                string blPart = clean ? "win_footer_clean_bl" : "win_footer_bl";
                string brPart = clean ? "win_footer_clean_br" : "win_footer_br";
                int cw = Math.Min(m.FooterCornerWidth, width / 2);
                int midW = width - cw * 2;
                if (midW > 0)
                    DrawTiledX(theme, "win_footer_mid", x + cw, y + height - botH, midW, botH, Color.White, opacity);
                DrawPart(theme, blPart, x, y + height - botH, cw, botH, Color.White, opacity);
                DrawPart(theme, brPart, x + width - cw, y + height - botH, cw, botH, Color.White, opacity);
            }
            else
            {
                int cw = Math.Min(m.SlimCornerWidth, width / 2);
                int midW = width - cw * 2;
                if (midW > 0)
                    DrawTiledX(theme, "win_slim_mid", x + cw, y + height - botH, midW, botH, Color.White, opacity);
                DrawPart(theme, "win_slim_bl", x, y + height - botH, cw, botH, Color.White, opacity);
                DrawPart(theme, "win_slim_br", x + width - cw, y + height - botH, cw, botH, Color.White, opacity);
            }
        }

        private static void DrawWatermarkAnchored(UiThemeKind theme, string partName,
            int areaX, int areaY, int areaW, int areaH, bool anchorBottom, float opacity)
        {
            if (!TryGetPart(theme, partName, out var tex, out var fr, out var entry, out float scale))
                return;

            // Keep native aspect ratio; gently scale down if panel is narrower than the decal
            float fit = Math.Min(1f, Math.Min((float)areaW / entry.LogicalW, (float)(areaH * 0.52f) / entry.LogicalH));
            if (fit <= 0.15f) return;

            int dw = Math.Max(1, (int)MathF.Round(entry.LogicalW * fit));
            int dh = Math.Max(1, (int)MathF.Round(entry.LogicalH * fit));
            int dx = areaX;
            int dy = anchorBottom ? areaY + areaH - dh : areaY;

            DXManager.DrawAtlas(tex, fr, new XnaRectangle(dx, dy, dw, dh), Color.White, opacity, useLinear: true);
        }

        // ------------------------------------------------------------------
        // Primitive Atlas Drawing Helpers (Clip-Safe, Retina-Exact)
        // ------------------------------------------------------------------

        public static void DrawPart(UiThemeKind theme, string partName, int x, int y, int w, int h,
            Color? colour = null, float opacity = 1f, SpriteEffects effects = SpriteEffects.None, bool useLinear = false)
        {
            if (w <= 0 || h <= 0) return;
            if (!TryGetPart(theme, partName, out var tex, out var fr, out var entry, out float scale))
                return;

            // If destination is narrower/shorter than natural sprite on a corner, clip cleanly rather than squash
            int srcW = fr.Width;
            int srcH = fr.Height;
            if (w < entry.LogicalW && h == entry.LogicalH)
            {
                srcW = Math.Clamp((int)MathF.Round(w * scale), 1, fr.Width);
            }
            var src = new XnaRectangle(fr.X, fr.Y, srcW, srcH);
            DXManager.DrawAtlas(tex, src, new XnaRectangle(x, y, w, h), colour ?? Color.White, opacity, useLinear, effects);
        }

        public static void DrawPartNative(UiThemeKind theme, string partName, int x, int y,
            Color? colour = null, float opacity = 1f, SpriteEffects effects = SpriteEffects.None)
        {
            if (!TryGetPart(theme, partName, out var tex, out var fr, out var entry, out _))
                return;
            DXManager.DrawAtlas(tex, fr, new XnaRectangle(x, y, entry.LogicalW, entry.LogicalH), colour ?? Color.White, opacity, false, effects);
        }

        public static void DrawTiledX(UiThemeKind theme, string partName, int x, int y, int width, int height,
            Color? colour = null, float opacity = 1f, SpriteEffects effects = SpriteEffects.None)
        {
            if (width <= 0 || height <= 0) return;
            if (!TryGetPart(theme, partName, out var tex, out var fr, out var entry, out float scale))
                return;

            int tileW = Math.Max(1, entry.LogicalW);
            var c = colour ?? Color.White;
            for (int cx = 0; cx < width; cx += tileW)
            {
                int dw = Math.Min(tileW, width - cx);
                int sw = Math.Clamp((int)MathF.Round(dw * scale), 1, fr.Width);
                var src = new XnaRectangle(fr.X, fr.Y, sw, fr.Height);
                DXManager.DrawAtlas(tex, src, new XnaRectangle(x + cx, y, dw, height), c, opacity, false, effects);
            }
        }

        public static void DrawTiledY(UiThemeKind theme, string partName, int x, int y, int width, int height,
            Color? colour = null, float opacity = 1f, SpriteEffects effects = SpriteEffects.None)
        {
            if (width <= 0 || height <= 0) return;
            if (!TryGetPart(theme, partName, out var tex, out var fr, out var entry, out float scale))
                return;

            int tileH = Math.Max(1, entry.LogicalH);
            var c = colour ?? Color.White;
            for (int cy = 0; cy < height; cy += tileH)
            {
                int dh = Math.Min(tileH, height - cy);
                int sh = Math.Clamp((int)MathF.Round(dh * scale), 1, fr.Height);
                var src = new XnaRectangle(fr.X, fr.Y, fr.Width, sh);
                DXManager.DrawAtlas(tex, src, new XnaRectangle(x, y + cy, width, dh), c, opacity, false, effects);
            }
        }

        public static void DrawTiled2D(UiThemeKind theme, string partName, int x, int y, int width, int height,
            Color? colour = null, float opacity = 1f)
        {
            if (width <= 0 || height <= 0) return;
            if (!TryGetPart(theme, partName, out var tex, out var fr, out var entry, out float scale))
                return;

            int tw = Math.Max(1, entry.LogicalW);
            int th = Math.Max(1, entry.LogicalH);
            var c = colour ?? Color.White;

            for (int cy = 0; cy < height; cy += th)
            {
                int dh = Math.Min(th, height - cy);
                int sh = Math.Clamp((int)MathF.Round(dh * scale), 1, fr.Height);
                for (int cx = 0; cx < width; cx += tw)
                {
                    int dw = Math.Min(tw, width - cx);
                    int sw = Math.Clamp((int)MathF.Round(dw * scale), 1, fr.Width);
                    var src = new XnaRectangle(fr.X, fr.Y, sw, sh);
                    DXManager.DrawAtlas(tex, src, new XnaRectangle(x + cx, y + cy, dw, dh), c, opacity, false);
                }
            }
        }

        /// <summary>
        /// Horizontal 3-slice: preserves crisp unstretched left &amp; right endcaps and stretches/tiles
        /// the center strip seamlessly to any target width.
        /// </summary>
        public static void DrawThreeSliceH(UiThemeKind theme, string partName, int x, int y, int width, int height,
            int? capLeftOverride = null, int? capRightOverride = null, Color? colour = null, float opacity = 1f)
        {
            if (width <= 0 || height <= 0) return;
            if (!TryGetPart(theme, partName, out var tex, out var fr, out var entry, out float scale))
                return;

            var c = colour ?? Color.White;
            int cl = capLeftOverride ?? (entry.SliceLeft > 0 ? entry.SliceLeft : Math.Min(12, entry.LogicalW / 3));
            int cr = capRightOverride ?? (entry.SliceRight > 0 ? entry.SliceRight : Math.Min(12, entry.LogicalW / 3));

            if (width <= cl + cr)
            {
                // Very narrow target: split cleanly into left half + right half without overlapping
                int lw = width / 2;
                int rw = width - lw;
                int lsw = Math.Clamp((int)MathF.Round(lw * scale), 1, fr.Width);
                int rsw = Math.Clamp((int)MathF.Round(rw * scale), 1, fr.Width);
                DXManager.DrawAtlas(tex, new XnaRectangle(fr.X, fr.Y, lsw, fr.Height),
                    new XnaRectangle(x, y, lw, height), c, opacity, true);
                DXManager.DrawAtlas(tex, new XnaRectangle(fr.Right - rsw, fr.Y, rsw, fr.Height),
                    new XnaRectangle(x + lw, y, rw, height), c, opacity, true);
                return;
            }

            int clPhys = Math.Clamp((int)MathF.Round(cl * scale), 1, fr.Width / 2);
            int crPhys = Math.Clamp((int)MathF.Round(cr * scale), 1, fr.Width / 2);
            int midPhys = Math.Max(1, fr.Width - clPhys - crPhys);
            int midDestW = width - cl - cr;

            // Left cap
            DXManager.DrawAtlas(tex, new XnaRectangle(fr.X, fr.Y, clPhys, fr.Height),
                new XnaRectangle(x, y, cl, height), c, opacity, true);
            // Center run
            DXManager.DrawAtlas(tex, new XnaRectangle(fr.X + clPhys, fr.Y, midPhys, fr.Height),
                new XnaRectangle(x + cl, y, midDestW, height), c, opacity, true);
            // Right cap
            DXManager.DrawAtlas(tex, new XnaRectangle(fr.Right - crPhys, fr.Y, crPhys, fr.Height),
                new XnaRectangle(x + width - cr, y, cr, height), c, opacity, true);
        }

        public static void DrawThreeSliceV(UiThemeKind theme, string partName, int x, int y, int width, int height,
            int? capTopOverride = null, int? capBottomOverride = null, Color? colour = null, float opacity = 1f)
        {
            if (width <= 0 || height <= 0) return;
            if (!TryGetPart(theme, partName, out var tex, out var fr, out var entry, out float scale))
                return;

            var c = colour ?? Color.White;
            int ct = capTopOverride ?? (entry.SliceTop > 0 ? entry.SliceTop : Math.Min(8, entry.LogicalH / 3));
            int cb = capBottomOverride ?? (entry.SliceBottom > 0 ? entry.SliceBottom : Math.Min(8, entry.LogicalH / 3));

            if (height <= ct + cb)
            {
                DXManager.DrawAtlas(tex, fr, new XnaRectangle(x, y, width, height), c, opacity, true);
                return;
            }

            int ctPhys = Math.Clamp((int)MathF.Round(ct * scale), 1, fr.Height / 2);
            int cbPhys = Math.Clamp((int)MathF.Round(cb * scale), 1, fr.Height / 2);
            int midPhys = Math.Max(1, fr.Height - ctPhys - cbPhys);
            int midDestH = height - ct - cb;

            DXManager.DrawAtlas(tex, new XnaRectangle(fr.X, fr.Y, fr.Width, ctPhys),
                new XnaRectangle(x, y, width, ct), c, opacity, true);
            DXManager.DrawAtlas(tex, new XnaRectangle(fr.X, fr.Y + ctPhys, fr.Width, midPhys),
                new XnaRectangle(x, y + ct, width, midDestH), c, opacity, true);
            DXManager.DrawAtlas(tex, new XnaRectangle(fr.X, fr.Bottom - cbPhys, fr.Width, cbPhys),
                new XnaRectangle(x, y + height - cb, width, cb), c, opacity, true);
        }

        /// <summary>
        /// Clean 9-slice for uniform-border panels (<c>inset</c>, <c>tooltip</c>, <c>input_normal</c>, <c>input_focus</c>).
        /// </summary>
        public static void DrawNineSlice(UiThemeKind theme, string partName, int x, int y, int width, int height,
            int? marginOverride = null, Color? colour = null, float opacity = 1f)
        {
            if (width <= 0 || height <= 0) return;
            if (!TryGetPart(theme, partName, out var tex, out var fr, out var entry, out float scale))
                return;

            var c = colour ?? Color.White;
            int ml = marginOverride ?? (entry.SliceLeft > 0 ? entry.SliceLeft : 6);
            int mr = marginOverride ?? (entry.SliceRight > 0 ? entry.SliceRight : 6);
            int mt = marginOverride ?? (entry.SliceTop > 0 ? entry.SliceTop : 6);
            int mb = marginOverride ?? (entry.SliceBottom > 0 ? entry.SliceBottom : 6);

            ml = Math.Min(ml, width / 2);
            mr = Math.Min(mr, width - ml);
            mt = Math.Min(mt, height / 2);
            mb = Math.Min(mb, height - mt);

            int mlP = Math.Clamp((int)MathF.Round(ml * scale), 1, fr.Width / 2);
            int mrP = Math.Clamp((int)MathF.Round(mr * scale), 1, fr.Width / 2);
            int mtP = Math.Clamp((int)MathF.Round(mt * scale), 1, fr.Height / 2);
            int mbP = Math.Clamp((int)MathF.Round(mb * scale), 1, fr.Height / 2);

            int midSrcW = Math.Max(1, fr.Width - mlP - mrP);
            int midSrcH = Math.Max(1, fr.Height - mtP - mbP);
            int midDstW = width - ml - mr;
            int midDstH = height - mt - mb;

            // Center
            if (midDstW > 0 && midDstH > 0)
                DXManager.DrawAtlas(tex, new XnaRectangle(fr.X + mlP, fr.Y + mtP, midSrcW, midSrcH),
                    new XnaRectangle(x + ml, y + mt, midDstW, midDstH), c, opacity, false);

            // Edges
            if (midDstW > 0)
            {
                DXManager.DrawAtlas(tex, new XnaRectangle(fr.X + mlP, fr.Y, midSrcW, mtP),
                    new XnaRectangle(x + ml, y, midDstW, mt), c, opacity, false);
                DXManager.DrawAtlas(tex, new XnaRectangle(fr.X + mlP, fr.Bottom - mbP, midSrcW, mbP),
                    new XnaRectangle(x + ml, y + height - mb, midDstW, mb), c, opacity, false);
            }
            if (midDstH > 0)
            {
                DXManager.DrawAtlas(tex, new XnaRectangle(fr.X, fr.Y + mtP, mlP, midSrcH),
                    new XnaRectangle(x, y + mt, ml, midDstH), c, opacity, false);
                DXManager.DrawAtlas(tex, new XnaRectangle(fr.Right - mrP, fr.Y + mtP, mrP, midSrcH),
                    new XnaRectangle(x + width - mr, y + mt, mr, midDstH), c, opacity, false);
            }

            // 4 Corners
            DXManager.DrawAtlas(tex, new XnaRectangle(fr.X, fr.Y, mlP, mtP),
                new XnaRectangle(x, y, ml, mt), c, opacity, false);
            DXManager.DrawAtlas(tex, new XnaRectangle(fr.Right - mrP, fr.Y, mrP, mtP),
                new XnaRectangle(x + width - mr, y, mr, mt), c, opacity, false);
            DXManager.DrawAtlas(tex, new XnaRectangle(fr.X, fr.Bottom - mbP, mlP, mbP),
                new XnaRectangle(x, y + height - mb, ml, mb), c, opacity, false);
            DXManager.DrawAtlas(tex, new XnaRectangle(fr.Right - mrP, fr.Bottom - mbP, mrP, mbP),
                new XnaRectangle(x + width - mr, y + height - mb, mr, mb), c, opacity, false);
        }
    }
}
