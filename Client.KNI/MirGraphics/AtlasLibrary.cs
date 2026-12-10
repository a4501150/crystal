using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shared.Assets;
using SDPoint = System.Drawing.Point;
using SDSize = System.Drawing.Size;
using XnaColor = Microsoft.Xna.Framework.Color;
using XnaRectangle = Microsoft.Xna.Framework.Rectangle;

namespace Client.MirGraphics
{
    /// <summary>
    /// Runtime for the dual-tier compiled asset pipeline: loads the WebP
    /// texture atlas produced by the asset compiler from
    /// <c>GameData/AssetsCompiled/atlases/&lt;libName&gt;/atlas.json</c> and
    /// serves sprites as regions of shared 2048x2048 (or compiler-chosen) GPU
    /// page textures, one texture per atlas page — one page resident means one
    /// SpriteBatch draw call for every sprite on it, which dramatically
    /// improves GPU batching versus the per-image textures of the legacy
    /// <see cref="MLibrary"/> stream loader.
    ///
    /// Data contract (also honored by the compiler):
    ///  - <c>atlas.json</c> is a <see cref="AtlasManifest"/> (Shared.Assets).
    ///  - Pages are WebP images stored top-down (same row order as .Lib v3
    ///    pixel data), referenced by file name relative to the library folder.
    ///  - Frame offsets are logical (1x) pixels, matching MLibrary MImage X/Y.
    ///  - <see cref="AtlasManifest.PixelScale"/> is the physical-to-logical
    ///    ratio of the compiled art; <see cref="TryDraw"/> divides it back out
    ///    so 2x HD sprites draw at exact 1x logical world size (and 1:1
    ///    physical Retina pixels when the camera carries a 2x DPI transform).
    ///
    /// Page textures are created lazily on first use. On macOS creating GPU
    /// resources during the draw phase can invalidate the back buffer (the
    /// "purple flash"), so callers that will draw a page during a frame should
    /// pre-warm it from the update phase via <see cref="EnsureFrameLoaded"/>.
    /// A 1-byte-per-pixel alpha bitmap is cached per loaded page for
    /// <see cref="VisiblePixel"/> hit-testing without touching the GPU.
    /// </summary>
    public sealed class AtlasLibrary : ISpriteLibrary, IDisposable
    {
        private readonly string _libName;
        private readonly string _libDir;
        private readonly object _initLock = new object();

        private AtlasManifest _manifest;
        private AtlasFrameEntry[] _entries;   // indexed by frame index
        private Texture2D[] _pageTextures;    // one GPU texture per atlas page
        private byte[][] _pageAlpha;          // 1 byte per pixel alpha per page
        private int[] _pageWidths;            // physical width of each page (post-downscale if any)
        private int[] _pageHeights;           // physical height of each page (post-downscale if any)
        private float[] _pageScaleAdjust;     // 1.0 normally, 0.5 / 0.25 if downscaled to fit GPU limit
        private long[] _pageLastUsedMs;       // CMain.Time stamp for idle page eviction
        private bool _initialized;
        private bool _initAttempted;
        private bool _disposed;

    public AtlasLibrary(string libName)
    {
        // paths built from Settings use Windows separators; normalize for the host OS
        _libName = libName.Replace('\\', '/');
        _libDir = ResolveLibDir(_libName);
    }

    /// <summary>
    /// Resolves the atlas folder on disk for a library key. Compiled folder
    /// names occasionally differ in case from the lookup keys ("DNItems" key
    /// vs "dnitems" folder), which is invisible on macOS's case-insensitive
    /// default volume but breaks on Linux / case-sensitive volumes — so every
    /// path segment is matched case-insensitively here.
    /// </summary>
    private static string ResolveLibDir(string libName)
    {
        string root = AssetLibraryResolver.AtlasRoot;
        string literal = Path.Combine(root, libName.Replace('/', Path.DirectorySeparatorChar));
        if (Directory.Exists(literal))
            return literal;

        string current = root;
        foreach (string part in libName.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(current, part);
            if (Directory.Exists(candidate))
            {
                current = candidate;
                continue;
            }

            string match = null;
            try
            {
                var parent = new DirectoryInfo(current);
                if (parent.Exists)
                {
                    foreach (DirectoryInfo dir in parent.EnumerateDirectories())
                    {
                        if (string.Equals(dir.Name, part, StringComparison.OrdinalIgnoreCase))
                        {
                            match = dir.FullName;
                            break;
                        }
                    }
                }
            }
            catch (Exception)
            {
                match = null;
            }

            if (match == null)
                return literal; // not found — EnsureInitialized fails cleanly

            current = match;
        }

        return current;
    }

        #region ISpriteLibrary

        public bool Initialized
        {
            get { return !_disposed && EnsureInitialized(); }
        }

        public int Count
        {
            get { return EnsureInitialized() ? (_entries?.Length ?? _manifest.FrameCount) : 0; }
        }

        public float PixelScale
        {
            get { return EnsureInitialized() && _manifest.PixelScale > 0f ? _manifest.PixelScale : 1f; }
        }

        /// <summary>Per-library embedded FrameSet exported from .Lib v3 (used by NPCs/monsters with custom frame counts).</summary>
        public Dictionary<string, AtlasActionFrame> EmbeddedFrameSet
        {
            get { return EnsureInitialized() ? _manifest?.FrameSet : null; }
        }

        public SDSize GetSize(int index)
        {
            AtlasFrameEntry entry = GetEntry(index);
            if (entry == null)
                return SDSize.Empty;

            // logical size first (what game code expects at 1x); fall back to
            // physical dimensions scaled back down
            if (entry.LogicalW > 0 && entry.LogicalH > 0)
                return new SDSize(entry.LogicalW, entry.LogicalH);

            float scale = PixelScale;
            return new SDSize(
                scale > 0f ? (int)MathF.Round(entry.W / scale) : entry.W,
                scale > 0f ? (int)MathF.Round(entry.H / scale) : entry.H);
        }

        public SDPoint GetOffSet(int index)
        {
            AtlasFrameEntry entry = GetEntry(index);
            return entry == null ? SDPoint.Empty : new SDPoint(entry.OffsetX, entry.OffsetY);
        }

        public bool HasFrame(int index)
        {
            AtlasFrameEntry entry = GetEntry(index);
            return entry != null && entry.Page >= 0;
        }

        public bool TryGetFrameMetrics(int index, out SDSize logicalSize, out SDPoint offset)
        {
            AtlasFrameEntry entry = GetEntry(index);
            if (entry == null || entry.Page < 0)
            {
                logicalSize = SDSize.Empty;
                offset = SDPoint.Empty;
                return false;
            }

            if (entry.LogicalW > 0 && entry.LogicalH > 0)
            {
                logicalSize = new SDSize(entry.LogicalW, entry.LogicalH);
            }
            else
            {
                float scale = PixelScale;
                logicalSize = new SDSize(
                    scale > 0f ? (int)MathF.Round(entry.W / scale) : entry.W,
                    scale > 0f ? (int)MathF.Round(entry.H / scale) : entry.H);
            }

            offset = new SDPoint(entry.OffsetX, entry.OffsetY);
            return logicalSize.Width > 0 && logicalSize.Height > 0;
        }

        public bool TryGetTextureRegion(int index,
            out Texture2D texture,
            out XnaRectangle sourceRect,
            out SDPoint offset,
            out float pixelScale)
        {
            texture = null;
            sourceRect = XnaRectangle.Empty;
            offset = SDPoint.Empty;
            pixelScale = 1f;

            AtlasFrameEntry entry = GetEntry(index);
            if (entry == null || entry.Page < 0)
                return false;

            Texture2D page = GetPageTexture(entry.Page);
            if (page == null)
                return false;

            float adjust = _pageScaleAdjust[entry.Page];
            texture = page;
            if (adjust >= 0.999f)
            {
                sourceRect = new XnaRectangle(entry.X, entry.Y, entry.W, entry.H);
                pixelScale = PixelScale;
            }
            else
            {
                int sx = Math.Clamp((int)MathF.Floor(entry.X * adjust), 0, Math.Max(0, page.Width - 1));
                int sy = Math.Clamp((int)MathF.Floor(entry.Y * adjust), 0, Math.Max(0, page.Height - 1));
                int sw = Math.Clamp((int)MathF.Round(entry.W * adjust), 1, Math.Max(1, page.Width - sx));
                int sh = Math.Clamp((int)MathF.Round(entry.H * adjust), 1, Math.Max(1, page.Height - sy));
                sourceRect = new XnaRectangle(sx, sy, sw, sh);
                pixelScale = PixelScale * adjust;
            }
            offset = new SDPoint(entry.OffsetX, entry.OffsetY);
            return true;
        }

        /// <summary>
        /// Resolves the optional second-layer tint mask of <paramref name="index"/> (used by
        /// <see cref="MLibrary.DrawTinted"/> for dyed NPCs/armours).
        /// </summary>
        public bool TryGetMaskTextureRegion(int index,
            out Texture2D texture,
            out XnaRectangle sourceRect,
            out SDPoint offset,
            out float pixelScale)
        {
            texture = null;
            sourceRect = XnaRectangle.Empty;
            offset = SDPoint.Empty;
            pixelScale = 1f;

            AtlasFrameEntry entry = GetEntry(index);
            if (entry == null || !entry.HasMask || entry.MaskPage < 0)
                return false;

            Texture2D page = GetPageTexture(entry.MaskPage);
            if (page == null)
                return false;

            float adjust = _pageScaleAdjust[entry.MaskPage];
            texture = page;
            if (adjust >= 0.999f)
            {
                sourceRect = new XnaRectangle(entry.MaskX, entry.MaskY, entry.MaskW, entry.MaskH);
                pixelScale = PixelScale;
            }
            else
            {
                int sx = Math.Clamp((int)MathF.Floor(entry.MaskX * adjust), 0, Math.Max(0, page.Width - 1));
                int sy = Math.Clamp((int)MathF.Floor(entry.MaskY * adjust), 0, Math.Max(0, page.Height - 1));
                int sw = Math.Clamp((int)MathF.Round(entry.MaskW * adjust), 1, Math.Max(1, page.Width - sx));
                int sh = Math.Clamp((int)MathF.Round(entry.MaskH * adjust), 1, Math.Max(1, page.Height - sy));
                sourceRect = new XnaRectangle(sx, sy, sw, sh);
                pixelScale = PixelScale * adjust;
            }
            offset = new SDPoint(entry.MaskOffsetX, entry.MaskOffsetY);
            return true;
        }

        #endregion

        #region Drawing

        /// <summary>
        /// Draws a frame through the given SpriteBatch at 1x logical world size
        /// regardless of the compiled art's <see cref="AtlasManifest.PixelScale"/>
        /// (2x HD sprites draw at exactly 1x logical size, 1:1 physical Retina
        /// pixels when the camera carries a 2x DPI transform).
        ///
        /// The caller owns the batch lifecycle (Begin/End); when drawing through
        /// the legacy DXManager flow, pre-warm the page from the update phase
        /// with <see cref="EnsureFrameLoaded"/> first.
        /// </summary>
        public bool TryDraw(SpriteBatch batch, int index, Vector2 logicalPos, XnaColor color,
            bool useOffset = true, float extraScale = 1f)
        {
            if (batch == null)
                return false;

            if (!TryGetTextureRegion(index, out Texture2D texture, out XnaRectangle sourceRect,
                out SDPoint offset, out float pixelScale))
                return false;

            float scale = extraScale / (pixelScale > 0f ? pixelScale : 1f);
            if (scale <= 0f)
                return false;

            Vector2 pos = logicalPos;
            if (useOffset)
                pos += new Vector2(offset.X, offset.Y);

            batch.Draw(texture, pos, sourceRect, color, 0f, Vector2.Zero, scale,
                SpriteEffects.None, 0f);
            return true;
        }

        #endregion

        #region Hit-testing

        /// <summary>
        /// True when the sprite-local logical (1x) pixel at (x, y) is opaque.
        /// Uses the cached per-page alpha bitmap — no GPU readback.
        /// </summary>
        public bool VisiblePixel(int index, int x, int y)
        {
            AtlasFrameEntry entry = GetEntry(index);
            if (entry == null || entry.Page < 0)
                return false;

            byte[] alpha = GetPageAlpha(entry.Page);
            if (alpha == null)
                return false;

            float adjust = _pageScaleAdjust[entry.Page];
            float scale = PixelScale * adjust;
            int ex = (int)MathF.Floor(entry.X * adjust);
            int ey = (int)MathF.Floor(entry.Y * adjust);
            int ew = Math.Max(1, (int)MathF.Round(entry.W * adjust));
            int eh = Math.Max(1, (int)MathF.Round(entry.H * adjust));
            int px = ex + (scale > 0f ? (int)MathF.Round(x * scale) : x);
            int py = ey + (scale > 0f ? (int)MathF.Round(y * scale) : y);

            if (px < ex || py < ey || px >= ex + ew || py >= ey + eh)
                return false;

            int pageWidth = _pageWidths[entry.Page];
            if (pageWidth <= 0)
                return false;

            int idx = py * pageWidth + px;
            return idx >= 0 && idx < alpha.Length && alpha[idx] != 0;
        }

        #endregion

        #region Page loading / pre-warm

        /// <summary>
        /// Pre-warm hook: loads the page backing <paramref name="index"/> now.
        /// Call from the update phase to avoid creating GPU textures during
        /// draw (macOS back-buffer constraint).
        /// </summary>
        public bool EnsureFrameLoaded(int index)
        {
            AtlasFrameEntry entry = GetEntry(index);
            return entry != null && entry.Page >= 0 && GetPageTexture(entry.Page) != null;
        }

        /// <summary>Loads every page of this atlas. Call from the update phase.</summary>
        public void EnsureAllPagesLoaded()
        {
            if (!EnsureInitialized() || _disposed)
                return;

            for (int page = 0; page < _manifest.Pages.Count; page++)
                GetPageTexture(page);
        }

        private Texture2D GetPageTexture(int page)
        {
            if (!EnsureInitialized() || _disposed)
                return null;

            if (page < 0 || page >= _pageTextures.Length)
                return null;

            Texture2D cached = _pageTextures[page];
            if (cached != null && !cached.IsDisposed)
            {
                _pageLastUsedMs[page] = CMain.Time;
                return cached;
            }

            if (DXManager.GraphicsDevice == null)
                return null;

            string pagePath = ResolvePagePath(_manifest.Pages[page]);
            if (pagePath == null || !File.Exists(pagePath))
                return null;

            if (!WebPDecoder.TryDecode(File.ReadAllBytes(pagePath), out WebPDecoder.WebPImage decoded))
                return null;

            byte[] rgba = decoded.Rgba;
            int width = decoded.Width;
            int height = decoded.Height;
            byte[] alpha = PremultiplyAndCaptureAlpha(rgba, width * height);

            // Guard against KNI profile texture-dimension caps (Reach=2048, HiDef=4096) so large
            // 2x HD background/minimap pages downsample cleanly instead of throwing NotSupportedException.
            int maxDim = DXManager.GraphicsDevice.GraphicsProfile == GraphicsProfile.Reach ? 2048 : 4096;
            float scaleAdjust = 1f;
            while ((width > maxDim || height > maxDim) && width > 2 && height > 2)
            {
                (rgba, alpha, width, height) = DownsamplePremulHalf(rgba, width, height);
                scaleAdjust *= 0.5f;
            }

            Texture2D texture = new Texture2D(DXManager.GraphicsDevice, width, height,
                false, SurfaceFormat.Color);
            texture.SetData(rgba);

            _pageTextures[page] = texture;
            _pageWidths[page] = width;
            _pageHeights[page] = height;
            _pageScaleAdjust[page] = scaleAdjust;
            _pageAlpha[page] = alpha;
            _pageLastUsedMs[page] = CMain.Time;

            return texture;
        }

        public void CleanUnusedPages(long nowMs, long idleMs)
        {
            if (!_initialized || _disposed || _pageTextures == null || idleMs <= 0)
                return;

            for (int p = 0; p < _pageTextures.Length; p++)
            {
                Texture2D tex = _pageTextures[p];
                if (tex == null)
                    continue;
                if (nowMs - _pageLastUsedMs[p] <= idleMs)
                    continue;

                if (!tex.IsDisposed)
                    tex.Dispose();
                _pageTextures[p] = null;
                _pageAlpha[p] = null;
                _pageWidths[p] = 0;
                _pageHeights[p] = 0;
            }
        }

        public void GetPageStats(out int totalPages, out int loadedPages, out long approxGpuBytes)
        {
            totalPages = 0;
            loadedPages = 0;
            approxGpuBytes = 0;
            if (!_initialized || _disposed || _pageTextures == null)
                return;

            totalPages = _pageTextures.Length;
            for (int p = 0; p < _pageTextures.Length; p++)
            {
                Texture2D tex = _pageTextures[p];
                if (tex != null && !tex.IsDisposed)
                {
                    loadedPages++;
                    approxGpuBytes += (long)_pageWidths[p] * _pageHeights[p] * 4L;
                }
            }
        }

        private static (byte[] Rgba, byte[] Alpha, int Width, int Height) DownsamplePremulHalf(
            byte[] src, int srcW, int srcH)
        {
            int dstW = Math.Max(1, srcW / 2);
            int dstH = Math.Max(1, srcH / 2);
            var dst = new byte[dstW * dstH * 4];
            var alpha = new byte[dstW * dstH];

            for (int y = 0; y < dstH; y++)
            {
                int sy0 = y * 2;
                int sy1 = Math.Min(srcH - 1, sy0 + 1);
                for (int x = 0; x < dstW; x++)
                {
                    int sx0 = x * 2;
                    int sx1 = Math.Min(srcW - 1, sx0 + 1);
                    int p00 = (sy0 * srcW + sx0) * 4;
                    int p10 = (sy0 * srcW + sx1) * 4;
                    int p01 = (sy1 * srcW + sx0) * 4;
                    int p11 = (sy1 * srcW + sx1) * 4;

                    int d = (y * dstW + x) * 4;
                    dst[d] = (byte)((src[p00] + src[p10] + src[p01] + src[p11] + 2) >> 2);
                    dst[d + 1] = (byte)((src[p00 + 1] + src[p10 + 1] + src[p01 + 1] + src[p11 + 1] + 2) >> 2);
                    dst[d + 2] = (byte)((src[p00 + 2] + src[p10 + 2] + src[p01 + 2] + src[p11 + 2] + 2) >> 2);
                    byte a = (byte)((src[p00 + 3] + src[p10 + 3] + src[p01 + 3] + src[p11 + 3] + 2) >> 2);
                    dst[d + 3] = a;
                    alpha[y * dstW + x] = a;
                }
            }

            return (dst, alpha, dstW, dstH);
        }

        private byte[] GetPageAlpha(int page)
        {
            if (!EnsureInitialized() || _disposed)
                return null;

            if (page < 0 || page >= _pageAlpha.Length)
                return null;

            if (_pageAlpha[page] == null)
                GetPageTexture(page); // also captures the alpha bitmap

            return _pageAlpha[page];
        }

        /// <summary>
        /// WebP decodes straight (un-premultiplied) RGBA whose transparent margin pixels retain
        /// dilated RGB from EdgeSafeScaler and WebP chroma blocks. XNA/KNI BlendState.AlphaBlend
        /// expects premultiplied alpha (One, InvSrcAlpha), so any non-zero RGB on A==0 pixels
        /// would render additively as bright white halos/boxes. Snap near-zero alpha noise to 0,
        /// premultiply RGB by A in-place, and capture the clean 1-byte hit-test alpha map.
        /// </summary>
        private static byte[] PremultiplyAndCaptureAlpha(byte[] rgba, int pixels)
        {
            var alpha = new byte[pixels];
            for (int i = 0; i < pixels; i++)
            {
                int p = i * 4;
                byte a = rgba[p + 3];
                if (a <= 6)
                {
                    rgba[p] = 0;
                    rgba[p + 1] = 0;
                    rgba[p + 2] = 0;
                    rgba[p + 3] = 0;
                    alpha[i] = 0;
                }
                else if (a == 255)
                {
                    alpha[i] = 255;
                }
                else
                {
                    rgba[p] = (byte)((rgba[p] * a + 127) / 255);
                    rgba[p + 1] = (byte)((rgba[p + 1] * a + 127) / 255);
                    rgba[p + 2] = (byte)((rgba[p + 2] * a + 127) / 255);
                    alpha[i] = a;
                }
            }
            return alpha;
        }

        private string ResolvePagePath(string pageName)
        {
            if (string.IsNullOrEmpty(pageName))
                return null;

            // page entries are file names relative to the library folder
            string normalized = pageName.Replace('\\', Path.DirectorySeparatorChar)
                                        .Replace('/', Path.DirectorySeparatorChar);
            return Path.IsPathRooted(normalized) ? normalized : Path.Combine(_libDir, normalized);
        }

        #endregion

        #region Manifest loading

        private bool EnsureInitialized()
        {
            if (_initialized || _disposed || _initAttempted)
                return _initialized;

            lock (_initLock)
            {
                if (_initialized || _disposed || _initAttempted)
                    return _initialized;

                _initAttempted = true;
                try
                {
                    string manifestPath = Path.Combine(_libDir, "atlas.json");
                    if (!File.Exists(manifestPath))
                        return false;

                    _manifest = JsonSerializer.Deserialize<AtlasManifest>(File.ReadAllBytes(manifestPath));
                    if (_manifest == null || _manifest.Frames == null)
                        return false;

                    int entryCount = _manifest.FrameCount;
                    foreach (AtlasFrameEntry frame in _manifest.Frames)
                        entryCount = Math.Max(entryCount, frame.Index + 1);

                    _entries = new AtlasFrameEntry[entryCount];
                    foreach (AtlasFrameEntry frame in _manifest.Frames)
                    {
                        if (frame.Index >= 0 && frame.Index < _entries.Length)
                            _entries[frame.Index] = frame;
                    }

                    int pageCount = _manifest.Pages?.Count ?? 0;
                    _pageTextures = new Texture2D[pageCount];
                    _pageAlpha = new byte[pageCount][];
                    _pageWidths = new int[pageCount];
                    _pageHeights = new int[pageCount];
                    _pageScaleAdjust = new float[pageCount];
                    _pageLastUsedMs = new long[pageCount];
                    Array.Fill(_pageScaleAdjust, 1f);

                    _initialized = true;
                }
                catch (Exception)
                {
                    _initialized = false;
                }

                return _initialized;
            }
        }

        private AtlasFrameEntry GetEntry(int index)
        {
            if (!EnsureInitialized() || _disposed)
                return null;

            if (index < 0 || index >= _entries.Length)
                return null;

            return _entries[index];
        }

        #endregion

        #region IDisposable

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _initialized = false;

            if (_pageTextures != null)
            {
                foreach (Texture2D texture in _pageTextures)
                {
                    if (texture != null && !texture.IsDisposed)
                        texture.Dispose();
                }
            }

            _pageTextures = null;
            _pageAlpha = null;
            _pageWidths = null;
            _pageHeights = null;
            _pageScaleAdjust = null;
            _pageLastUsedMs = null;
            _entries = null;
            _manifest = null;

            AssetLibraryResolver.OnAtlasDisposed(_libName);
        }

        #endregion
    }

    /// <summary>
    /// Static manager for compiled atlas libraries. Points at
    /// <c>GameData/AssetsCompiled/atlases</c> and caches <see cref="AtlasLibrary"/>
    /// instances by normalized key ("Items", "Monster/000",
    /// "Map/WemadeMir2/Tiles", ...) so repeated lookups reuse one GPU-backed
    /// atlas. Libraries that are absent from the compiled tier are remembered
    /// as misses so callers fall back to the legacy <see cref="MLibrary"/>
    /// path without re-probing the disk every frame.
    /// </summary>
    public static class AssetLibraryResolver
    {
        private static readonly object Sync = new object();

        private static readonly Dictionary<string, AtlasLibrary> Cache =
            new Dictionary<string, AtlasLibrary>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> Missing =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static string AtlasRoot =>
            Path.Combine(Settings.GameDataPath, "AssetsCompiled", "atlases");

        /// <summary>
        /// Returns the compiled atlas for a library name (or a legacy .Lib
        /// path such as <c>Settings.DataPath + "Items"</c>, which is normalized
        /// onto the compiled layout). Returns false — and remembers the miss —
        /// when the library has no compiled atlas, so callers can fall back to
        /// the legacy <see cref="MLibrary"/> tier.
        /// </summary>
        public static bool TryGetAtlas(string libName, out AtlasLibrary atlas)
        {
            atlas = null;

            string key = NormalizeKey(libName);
            if (string.IsNullOrEmpty(key))
                return false;

            lock (Sync)
            {
                if (Missing.Contains(key))
                    return false;

                if (Cache.TryGetValue(key, out atlas))
                    return atlas.Initialized;
            }

            // Initialize manifest outside lock so background library loader never blocks UI thread.
            var candidate = new AtlasLibrary(key);
            bool ok = candidate.Initialized;

            lock (Sync)
            {
                if (Cache.TryGetValue(key, out atlas))
                    return atlas.Initialized;

                if (ok)
                {
                    Cache[key] = candidate;
                    atlas = candidate;
                    return true;
                }

                Missing.Add(key);
                atlas = null;
                return false;
            }
        }

        public static void CleanUnusedPages(long nowMs, long idleMs)
        {
            AtlasLibrary[] snapshot;
            lock (Sync)
            {
                if (Cache.Count == 0)
                    return;
                snapshot = Cache.Values.ToArray();
            }

            foreach (AtlasLibrary atlas in snapshot)
                atlas.CleanUnusedPages(nowMs, idleMs);
        }

        public static (int AtlasCount, int LoadedPages, long ApproxGpuBytes) GetStats()
        {
            AtlasLibrary[] snapshot;
            lock (Sync)
            {
                snapshot = Cache.Values.ToArray();
            }

            int loadedPages = 0;
            long gpuBytes = 0;
            foreach (AtlasLibrary atlas in snapshot)
            {
                atlas.GetPageStats(out _, out int lp, out long bytes);
                loadedPages += lp;
                gpuBytes += bytes;
            }

            return (snapshot.Length, loadedPages, gpuBytes);
        }

        /// <summary>
        /// Maps legacy library references onto the compiled layout:
        /// backslashes become slashes, the .Lib extension and known legacy
        /// prefixes (…/Assets/Data/, Data/) are stripped, e.g.
        /// "…/Assets/Data/Map/WemadeMir2/Tiles" → "Map/WemadeMir2/Tiles".
        /// </summary>
        public static string NormalizeKey(string libName)
        {
            if (string.IsNullOrEmpty(libName))
                return string.Empty;

            string key = libName.Replace('\\', '/');

            if (key.EndsWith(MLibrary.Extention, StringComparison.OrdinalIgnoreCase))
                key = key.Substring(0, key.Length - MLibrary.Extention.Length);

            const string assetsDataPrefix = "Assets/Data/";
            int idx = key.IndexOf(assetsDataPrefix, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
                key = key.Substring(idx + assetsDataPrefix.Length);
            else if (key.StartsWith("Data/", StringComparison.OrdinalIgnoreCase))
                key = key.Substring("Data/".Length);

            return key.Trim('/');
        }

        /// <summary>Drops a cached atlas (and any miss) so it reloads on next use.</summary>
        public static void Invalidate(string libName)
        {
            string key = NormalizeKey(libName);
            if (string.IsNullOrEmpty(key))
                return;

            AtlasLibrary toDispose = null;
            lock (Sync)
            {
                Missing.Remove(key);
                if (Cache.TryGetValue(key, out toDispose))
                    Cache.Remove(key);
            }

            toDispose?.Dispose();
        }

        /// <summary>Disposes every cached atlas (e.g. on device reset / shutdown).</summary>
        public static void Clear()
        {
            AtlasLibrary[] atlases;
            lock (Sync)
            {
                atlases = Cache.Values.ToArray();
                Cache.Clear();
                Missing.Clear();
            }

            foreach (AtlasLibrary atlas in atlases)
                atlas.Dispose();
        }

        internal static void OnAtlasDisposed(string libName)
        {
            lock (Sync)
            {
                Cache.Remove(libName);
                Missing.Remove(libName);
            }
        }
    }
}
