using System;
using System.Drawing;
using Client.MirGraphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using XnaRectangle = Microsoft.Xna.Framework.Rectangle;
using SdRectangle = System.Drawing.Rectangle;

namespace Client.MirUi
{
    /// <summary>
    /// Describes a resizable frame sourced from an EXISTING atlas frame.
    /// Every piece — corners, edge strips, interior material — is referenced
    /// from the texture itself (the same principle as the texture-state
    /// buttons like WORLD MAP: the art is quoted, never imitated in code).
    /// </summary>
    public sealed class FrameSource
    {
        public MLibrary Library;
        public int Index;

        public int Corner = 32;          // corner piece width — must cover the full ornament
        public int TopHeight = 34;       // full header bar height incl. inner gold rule
        public int Strip = 10;           // side border profile thickness
        public int BottomMargin = 36;    // bottom band height incl. border
        public int Tile = 128;           // tiling step for strips / interior (bigger = fewer mirror seams)

        /// <summary>Clean material region inside the source frame
        /// (frame-local logical coords), tiled across the interior.
        /// Prefer the LARGEST flat region available (128x128 when possible)
        /// so the tiled grain reads naturally; must avoid baked content:
        /// grids, zone separators, decorations.</summary>
        public SdRectangle InteriorPatch;

        public static FrameSource Prguse(int index, SdRectangle interiorPatch,
            int corner = 32, int bottomMargin = 46)
        {
            return new FrameSource { Library = Libraries.Prguse, Index = index,
                InteriorPatch = interiorPatch, Corner = corner, BottomMargin = bottomMargin };
        }
    }

    /// <summary>
    /// Assembles a resizable ornate panel out of pieces cut live from the
    /// source atlas frame: authentic corners, mirror-tiled edge strips and a
    /// mirror-tiled interior material patch. At the source frame's own size
    /// the result matches the baked frame; at any other size the material
    /// stays identical because it is tiled, not stretched.
    /// </summary>
    public static class NineSlice
    {
        public static void Draw(int x, int y, int width, int height, FrameSource src)
        {
            if (src?.Library == null) return;
            if (width < src.Corner * 2 + 4 || height < src.TopHeight + src.BottomMargin + 4) return;
            if (!src.Library.TryGetAtlasFrameRegion(src.Index, out var tex, out var frame, out float scale))
                return;

            int fw = (int)(frame.Width / scale);
            int fh = (int)(frame.Height / scale);
            int cs = Math.Min(src.Corner, fw / 2);
            int th = Math.Min(src.TopHeight, fh / 2);
            int st = Math.Min(src.Strip, cs);
            int bm = Math.Min(src.BottomMargin, fh - th);
            int tile = Math.Max(8, src.Tile);

            // Interior material clipped strictly to the interior rect
            if (src.InteriorPatch.Width > 0 && src.InteriorPatch.Height > 0)
                TileBoth(tex, frame, scale, src.InteriorPatch,
                    x + st, y + th, Math.Max(1, width - st * 2), Math.Max(1, height - th - bm));

            // Edge strips (right strip mirrors the clean left strip)
            TileX(tex, frame, scale, cs, 0, Math.Min(tile, fw - cs * 2), th,
                  x + cs, y, width - cs * 2, th, SpriteEffects.None);
            TileX(tex, frame, scale, cs, fh - bm, Math.Min(tile, fw - cs * 2), bm,
                  x + cs, y + height - bm, width - cs * 2, bm, SpriteEffects.None);
            TileY(tex, frame, scale, 0, th, st, Math.Min(tile, fh - th - bm),
                  x, y + th, st, height - th - bm, SpriteEffects.None);
            TileY(tex, frame, scale, 0, th, st, Math.Min(tile, fh - th - bm),
                  x + width - st, y + th, st, height - th - bm, SpriteEffects.FlipHorizontally);

            // Corner pieces (right side mirrors clean left corners)
            Blit(tex, frame, scale, 0, 0, cs, th, x, y, cs, th, SpriteEffects.None);
            Blit(tex, frame, scale, 0, 0, cs, th, x + width - cs, y, cs, th, SpriteEffects.FlipHorizontally);
            Blit(tex, frame, scale, 0, fh - bm, cs, bm, x, y + height - bm, cs, bm, SpriteEffects.None);
            Blit(tex, frame, scale, 0, fh - bm, cs, bm, x + width - cs, y + height - bm, cs, bm, SpriteEffects.FlipHorizontally);
        }

        static void Blit(Microsoft.Xna.Framework.Graphics.Texture2D tex, XnaRectangle frame, float scale,
            int sx, int sy, int sw, int sh, int dx, int dy, int dw, int dh, SpriteEffects effects)
        {
            var source = new XnaRectangle(
                frame.X + (int)(sx * scale), frame.Y + (int)(sy * scale),
                Math.Max(1, (int)(sw * scale)), Math.Max(1, (int)(sh * scale)));
            DXManager.DrawAtlas(tex, source, new XnaRectangle(dx, dy, dw, dh),
                System.Drawing.Color.White, 1f, false, effects);
        }

        static void TileX(Microsoft.Xna.Framework.Graphics.Texture2D tex, XnaRectangle frame, float scale,
            int sx, int sy, int sw, int sh, int dx, int dy, int w, int h, SpriteEffects baseFx)
        {
            int i = 0;
            for (int cx = 0; cx < w; cx += sw, i++)
            {
                int dw = Math.Min(sw, w - cx);
                bool flip = (i % 2 == 1);
                var fx = flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                int srcX = flip ? sx + (sw - dw) : sx;
                Blit(tex, frame, scale, srcX, sy, dw, sh, dx + cx, dy, dw, h, fx | baseFx);
            }
        }

        static void TileY(Microsoft.Xna.Framework.Graphics.Texture2D tex, XnaRectangle frame, float scale,
            int sx, int sy, int sw, int sh, int dx, int dy, int w, int h, SpriteEffects baseFx)
        {
            int i = 0;
            for (int cy = 0; cy < h; cy += sh, i++)
            {
                int dh = Math.Min(sh, h - cy);
                bool flip = (i % 2 == 1);
                var fy = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
                int srcY = flip ? sy + (sh - dh) : sy;
                Blit(tex, frame, scale, sx, srcY, sw, dh, dx, dy + cy, w, dh, fy | baseFx);
            }
        }

        static void TileBoth(Microsoft.Xna.Framework.Graphics.Texture2D tex, XnaRectangle frame, float scale,
            SdRectangle patch, int dx, int dy, int w, int h)
        {
            int pw = patch.Width, ph = patch.Height;
            int row = 0;
            for (int py = 0; py < h; py += ph, row++)
            {
                int dh = Math.Min(ph, h - py);
                int col = 0;
                for (int px = 0; px < w; px += pw, col++)
                {
                    int dw = Math.Min(pw, w - px);
                    bool fx = (col % 2 == 1), fy = (row % 2 == 1);
                    if (dw == pw && dh == ph)
                    {
                        // full tile: flip the whole patch
                        var eff = (fx ? SpriteEffects.FlipHorizontally : SpriteEffects.None)
                                | (fy ? SpriteEffects.FlipVertically : SpriteEffects.None);
                        Blit(tex, frame, scale, patch.X, patch.Y, pw, ph, dx + px, dy + py, dw, dh, eff);
                    }
                    else
                    {
                        // partial edge tile: clip the source instead of
                        // squashing the whole patch into it
                        int sx = fx ? pw - dw : 0;
                        int sy = fy ? ph - dh : 0;
                        Blit(tex, frame, scale, patch.X + sx, patch.Y + sy, dw, dh, dx + px, dy + py, dw, dh, SpriteEffects.None);
                    }
                }
            }
        }
    }
}
