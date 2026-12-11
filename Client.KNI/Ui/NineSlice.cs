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

        public int Corner = 32;          // corner piece size — must cover the full ornament
        public int Strip = 18;           // edge strip width = border profile only
        public int BottomMargin = 46;    // bottom band height incl. border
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
            if (width < src.Corner * 2 + 4 || height < src.Corner + src.BottomMargin + 4) return;
            if (!src.Library.TryGetAtlasFrameRegion(src.Index, out var tex, out var frame, out float scale))
                return;

            int cs = Math.Min(src.Corner, (int)(frame.Width / scale) / 2);
            int st = Math.Min(src.Strip, cs);   // border profile thickness
            int bm = Math.Min(src.BottomMargin, (int)(frame.Height / scale) - cs);
            int tile = Math.Max(8, src.Tile);
            int fw = (int)(frame.Width / scale);
            int fh = (int)(frame.Height / scale);

            // interior material first, tiled across the WHOLE panel — the
            // border pieces below overlay it, so there are no gaps even
            // though the strips are narrower than the corners.
            if (src.InteriorPatch.Width > 0 && src.InteriorPatch.Height > 0)
                TileBoth(tex, frame, scale, src.InteriorPatch, x, y, width, height);

            // edge strips: source columns/rows of the border profile ONLY
            // (st <= the ~18px profile), so baked marks that touch the inner
            // frame line (dividers, mottled art) never leak into the tiling.
            // Right strips mirror the LEFT ones: source frames bake content
            // into their right edge (scroll arrows, close buttons).
            TileX(tex, frame, scale, cs, 0, Math.Min(tile, fw - cs * 2), st,
                  x + cs, y, width - cs * 2, st, SpriteEffects.None);                                   // top
            TileX(tex, frame, scale, cs, fh - bm, Math.Min(tile, fw - cs * 2), bm,
                  x + cs, y + height - bm, width - cs * 2, bm, SpriteEffects.None);                     // bottom
            TileY(tex, frame, scale, 0, cs, st, Math.Min(tile, fh - cs - bm),
                  x, y + cs, st, height - cs - bm, SpriteEffects.None);                                 // left
            TileY(tex, frame, scale, 0, cs, st, Math.Min(tile, fh - cs - bm),
                  x + width - st, y + cs, st, height - cs - bm, SpriteEffects.FlipHorizontally);        // right (mirrored left)

            // corner pieces last, on top. Right-side pieces mirror the LEFT
            // ones; the border profile is symmetric so the mirrored texture
            // is indistinguishable.
            Blit(tex, frame, scale, 0, 0, cs, cs, x, y, cs, cs, SpriteEffects.None);                                      // TL
            Blit(tex, frame, scale, 0, 0, cs, cs, x + width - cs, y, cs, cs, SpriteEffects.FlipHorizontally);              // TR (mirrored TL)
            Blit(tex, frame, scale, 0, fh - bm, cs, bm, x, y + height - bm, cs, bm, SpriteEffects.None);                    // BL
            Blit(tex, frame, scale, 0, fh - bm, cs, bm, x + width - cs, y + height - bm, cs, bm, SpriteEffects.FlipHorizontally); // BR (mirrored BL)

            // The top corner pieces extend past the border profile into the
            // interior zone; their sliver carries the source frame's own
            // vignette-toned interior, which steps against the tiled patch.
            // Redraw the tiled interior there (grid-aligned, so seamless).
            if (src.InteriorPatch.Width > 0 && src.InteriorPatch.Height > 0 && cs > st)
            {
                PunchInterior(tex, frame, scale, src.InteriorPatch,
                    x, y, st, st, cs - st, cs - st, width, height);                                  // TL
                PunchInterior(tex, frame, scale, src.InteriorPatch,
                    x, y, width - cs + st, st, cs - st, cs - st, width, height);                     // TR
            }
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
                var fx = (i % 2 == 1 && dw == sw) ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                Blit(tex, frame, scale, sx, sy, sw, sh, dx + cx, dy, dw, h, fx | baseFx);
            }
        }

        static void TileY(Microsoft.Xna.Framework.Graphics.Texture2D tex, XnaRectangle frame, float scale,
            int sx, int sy, int sw, int sh, int dx, int dy, int w, int h, SpriteEffects baseFx)
        {
            int i = 0;
            for (int cy = 0; cy < h; cy += sh, i++)
            {
                int dh = Math.Min(sh, h - cy);
                var fy = (i % 2 == 1 && dh == sh) ? SpriteEffects.FlipVertically : SpriteEffects.None;
                Blit(tex, frame, scale, sx, sy, sw, sh, dx, dy + cy, w, dh, fy | baseFx);
            }
        }

        // Redraws the tiled-interior content for a small window given in
        // panel-local coords, replicating TileBoth's grid alignment and
        // mirror flips exactly, so the result blends invisibly with the
        // surrounding tiled material.
        static void PunchInterior(Microsoft.Xna.Framework.Graphics.Texture2D tex, XnaRectangle frame, float scale,
            SdRectangle patch, int x, int y, int px, int py, int ww, int hh, int panelW, int panelH)
        {
            int pw = patch.Width, ph = patch.Height;
            int oy = 0;
            while (oy < hh)
            {
                int row = (py + oy) / ph;
                int v = (py + oy) % ph;
                int dispH = Math.Min(ph, panelH - row * ph);   // displayed height of this tile row
                int ch = Math.Min(hh - oy, dispH - v);
                int ox = 0;
                while (ox < ww)
                {
                    int col = (px + ox) / pw;
                    int u = (px + ox) % pw;
                    int dispW = Math.Min(pw, panelW - col * pw);
                    int cw = Math.Min(ww - ox, dispW - u);
                    bool fx = (col % 2 == 1), fy = (row % 2 == 1);
                    // a flipped tile shows patch pixel (pw-1-t) at tile-local t
                    int su = fx ? pw - u - cw : u;
                    int sv = fy ? ph - v - ch : v;
                    Blit(tex, frame, scale, patch.X + su, patch.Y + sv, cw, ch,
                         x + px + ox, y + py + oy, cw, ch, SpriteEffects.None);
                    ox += cw;
                }
                oy += ch;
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
