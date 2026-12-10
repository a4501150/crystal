using System.Text.Json;
using Shared.Assets;

namespace AssetCompiler;

/// <summary>
/// Compiles a Crystal <c>.Lib</c> library into WebP atlas pages plus an <c>atlas.json</c> manifest:
/// <see cref="LibReader"/> → optional <see cref="EdgeSafeScaler"/> 2x HD upscale →
/// <see cref="MaxRectsPacker"/> → <see cref="WebPCodec"/>.
///
/// Frames are decoded, scaled and packed one at a time; each page is encoded to
/// <c>page_NNN.webp</c> and released as soon as it fills, so peak memory stays at roughly one
/// page buffer (+ the current frame) even for libraries with hundreds of thousands of frames.
/// Oversized frames get a dedicated exact-size page so nothing is ever dropped. Empty libraries
/// produce an <c>atlas.json</c> with zero pages.
///
/// The manifest stores <c>W/H</c> (physical, post-scale) alongside <c>LogicalW/LogicalH</c>
/// (original) and <c>PixelScale</c>, so a client can draw 2x HD sprites at the exact 1x logical
/// world size. Anchors/offsets (<c>OffsetX/Y</c>, <c>ShadowX/Y</c>) stay in logical units.
/// </summary>
public sealed class LibAtlasCompiler : ILibAtlasCompiler
{
    private const string ManifestFileName = "atlas.json";
    private const int GcCollectStride = 16;
    private int _gcCollectCounter;

    public AtlasCompileResult CompileLibrary(string libPath, string libName, string outputDir, AtlasCompileOptions options)
    {
        options ??= new AtlasCompileOptions();
        if (options.Scale < 1)
            throw new ArgumentOutOfRangeException(nameof(options), "Scale must be 1 or greater.");

        Directory.CreateDirectory(outputDir);

        var manifest = new AtlasManifest { LibName = libName, PixelScale = options.Scale };
        var outputFiles = new List<string>();
        long totalBytes = 0;

        using var session = LibReader.Open(libPath, libName);
        manifest.FrameSet = session.FrameSet;

        var packer = new MaxRectsPacker(options.MaxPageSize);
        byte[]? pageBuffer = null;
        int bufferPage = -1; // page index the buffer was last cleared for
        int placedInPage = 0;

        // Maps the packer's internal page index to the manifest page file index. Dedicated
        // oversized pages can leave unused page indexes behind, so entries are remapped after
        // packing — this keeps Pages[i] == "page_{i:000}.webp" and entry.Page == list position.
        var pageIndexMap = new Dictionary<int, int>();

        void EnsurePageBuffer()
        {
            long neededBytes = (long)packer.PageWidth * packer.PageHeight * 4;
            if (neededBytes > int.MaxValue)
                throw new NotSupportedException($"Atlas page {packer.PageWidth}x{packer.PageHeight} exceeds the 2 GiB buffer limit.");

            if (pageBuffer == null || pageBuffer.Length < neededBytes)
            {
                pageBuffer = new byte[(int)neededBytes];
                bufferPage = -1;
            }

            if (bufferPage != packer.PageIndex)
            {
                Array.Clear(pageBuffer);
                bufferPage = packer.PageIndex;
            }
        }

        void FlushPage()
        {
            if (placedInPage == 0)
                return;

            EnsurePageBuffer();
            byte[] buffer = pageBuffer!;

            byte[] encoded = WebPCodec.EncodeRgba(buffer, packer.PageWidth, packer.PageHeight, options.WebPQuality, options.Lossless);
            int fileIndex = manifest.Pages.Count;
            string fileName = $"page_{fileIndex:000}.webp";
            File.WriteAllBytes(Path.Combine(outputDir, fileName), encoded);

            pageIndexMap[packer.PageIndex] = fileIndex;
            manifest.Pages.Add(fileName);
            outputFiles.Add(Path.Combine(outputDir, fileName));
            totalBytes += encoded.Length;
            placedInPage = 0;

            // The ~1 MB encoded page goes straight to the Large Object Heap, which plain
            // Gen0/Gen1 collects never sweep — without periodic collection the resident set of
            // a long batch (e.g. Tiles.Lib, ~500 pages) rides GC laziness upward. Collecting
            // after EVERY page proved measurably slow, so batch it: one blocking Gen2 collect
            // per N pages (default 16) keeps peak RSS at roughly one page's worth of extra
            // garbage while costing well under 1% of total compile time.
            if (++_gcCollectCounter >= GcCollectStride)
            {
                _gcCollectCounter = 0;
                GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: false);
            }
        }

        /// <summary>Copies sprite pixels into the current page (with edge-bleed extrusion), starting a new page first when needed.</summary>
        (int Page, AtlasRect Rect) WriteSprite(int width, int height, byte[] pixels)
        {
            EnsurePageBuffer();

            if (packer.NeedsDedicatedPage(width, height))
            {
                // Oversized frame: dedicate an exact-size page so the frame is never dropped.
                if (placedInPage > 0)
                    FlushPage();

                (int dedicatedWidth, int dedicatedHeight) = packer.DedicatedPageSize(width, height);
                packer.StartPage(dedicatedWidth, dedicatedHeight);
                EnsurePageBuffer();

                AtlasRect dedicatedRect = packer.InsertDedicated(width, height);
                int dedicatedPage = packer.PageIndex;
                BlitSprite(pageBuffer!, packer.PageWidth, packer.PageHeight, pixels, width, height, dedicatedRect, packer.EdgeBleed);
                placedInPage = 1;

                FlushPage();
                packer.StartPage(); // back to a standard page for following frames
                EnsurePageBuffer();
                return (dedicatedPage, dedicatedRect);
            }

            AtlasRect? placement = packer.Insert(width, height);
            if (placement is null)
            {
                FlushPage();
                packer.StartPage();
                EnsurePageBuffer();
                placement = packer.Insert(width, height);
                if (placement is null)
                    throw new InvalidOperationException($"Frame {width}x{height} does not fit an empty {packer.PageWidth}x{packer.PageHeight} page.");
            }

            AtlasRect rect = placement.Value;
            int page = packer.PageIndex;
            BlitSprite(pageBuffer!, packer.PageWidth, packer.PageHeight, pixels, width, height, rect, packer.EdgeBleed);
            placedInPage++;
            return (page, rect);
        }

        /// <summary>Upscales via the external command (sprites only) when configured, falling back to the native edge-safe scaler.</summary>
        byte[] scaleScratch = Array.Empty<byte>();
        byte[] ScaleSprite(byte[] pixels, int sourceWidth, int sourceHeight, bool isTile, int scale, out int destWidth, out int destHeight)
        {
            destWidth = sourceWidth * scale;
            destHeight = sourceHeight * scale;
            if (scale == 1)
                return pixels;

            if (!isTile && !string.IsNullOrWhiteSpace(options.ExternalUpscalerCmd))
            {
                byte[]? external = EdgeSafeScaler.TryExternalUpscale(options.ExternalUpscalerCmd, pixels, sourceWidth, sourceHeight, scale);
                if (external != null)
                    return external;
                Console.Error.WriteLine($"[LibAtlasCompiler] external upscaler failed for {sourceWidth}x{sourceHeight} frame; using native EdgeSafeScaler.");
            }

            // Reuse one scratch buffer across frames so scaling never churns large-object-heap allocations.
            long neededBytes = (long)destWidth * destHeight * 4;
            if (neededBytes > int.MaxValue)
                throw new NotSupportedException($"Scaled frame {sourceWidth}x{sourceHeight} x{scale} exceeds the maximum supported size.");
            if (scaleScratch.Length < neededBytes)
                scaleScratch = new byte[neededBytes];

            return EdgeSafeScaler.UpscaleSprite(pixels, sourceWidth, sourceHeight, scale, isTile, scaleScratch);
        }

        int scale = options.Scale;
        string? progressEnv = Environment.GetEnvironmentVariable("CRYSTAL_ATLAS_PROGRESS");
        int progressStride = int.TryParse(progressEnv, out int parsedStride) ? Math.Max(1, parsedStride) : 0;
        var progressTimer = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < session.FrameCount; i++)
        {
            DecodedFrame? frame = session.ReadFrame(i);
            if (frame is null)
                continue;

            if (progressStride > 0 && (i % progressStride == 0 || progressTimer.ElapsedMilliseconds > 30_000))
            {
                Console.Error.WriteLine($"[LibAtlasCompiler] {libName}: frame {i}/{session.FrameCount}, pages flushed {manifest.Pages.Count}, {progressTimer.ElapsedMilliseconds}ms since last report");
                progressTimer.Restart();
            }

            byte[]? decodedRgba = frame.RgbaPixels; // pooled — released once fully consumed
            byte[] rgba = decodedRgba;
            int width = frame.Width;
            int height = frame.Height;
            if (scale > 1)
            {
                rgba = ScaleSprite(decodedRgba, frame.Width, frame.Height, options.IsTileSet, scale, out width, out height);
                LibReader.ReturnPixels(decodedRgba);
                decodedRgba = null;
            }

            byte[]? decodedMask = frame.MaskRgbaPixels; // pooled — released once fully consumed

            byte[]? maskRgba = decodedMask;
            int maskWidth = frame.MaskWidth;
            int maskHeight = frame.MaskHeight;
            if (maskRgba != null && scale > 1)
            {
                // Masks are overlays drawn on top of the sprite — always scale them with the sprite path.
                maskRgba = ScaleSprite(maskRgba, frame.MaskWidth, frame.MaskHeight, isTile: false, scale, out maskWidth, out maskHeight);
                LibReader.ReturnPixels(decodedMask!);
                decodedMask = null;
            }

            (int page, AtlasRect rect) = WriteSprite(width, height, rgba);

            if (decodedRgba != null)
                LibReader.ReturnPixels(decodedRgba);
            decodedRgba = null;

            var entry = new AtlasFrameEntry
            {
                Index = frame.Index,
                Page = page,
                X = rect.X,
                Y = rect.Y,
                W = width,
                H = height,
                LogicalW = frame.Width,
                LogicalH = frame.Height,
                OffsetX = frame.OffsetX,
                OffsetY = frame.OffsetY,
                ShadowX = frame.ShadowX,
                ShadowY = frame.ShadowY,
                Shadow = frame.Shadow,
            };

            if (maskRgba != null)
            {
                (int maskPage, AtlasRect maskRect) = WriteSprite(maskWidth, maskHeight, maskRgba);
                if (decodedMask != null)
                    LibReader.ReturnPixels(decodedMask); // fully consumed by the blit above
                decodedMask = null;

                entry.HasMask = true;
                entry.MaskPage = maskPage;
                entry.MaskX = maskRect.X;
                entry.MaskY = maskRect.Y;
                entry.MaskW = maskWidth;
                entry.MaskH = maskHeight;
                entry.MaskOffsetX = frame.MaskOffsetX;
                entry.MaskOffsetY = frame.MaskOffsetY;
            }

            manifest.Frames.Add(entry);
            manifest.FrameCount++;
        }

        FlushPage();

        // Remap entry page references from packer page indexes to manifest page file indexes.
        foreach (AtlasFrameEntry entry in manifest.Frames)
        {
            entry.Page = pageIndexMap[entry.Page];
            if (entry.HasMask)
                entry.MaskPage = pageIndexMap[entry.MaskPage];
        }

        byte[] manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest);
        string manifestPath = Path.Combine(outputDir, ManifestFileName);
        File.WriteAllBytes(manifestPath, manifestBytes);
        outputFiles.Add(manifestPath);
        totalBytes += manifestBytes.Length;

        return new AtlasCompileResult(libName, manifest.FrameCount, manifest.Pages.Count, totalBytes, manifestPath, outputFiles);
    }

    /// <summary>Writes sprite rows into the page buffer and extrudes the outermost pixels outward into the reserved bleed ring.</summary>
    private static void BlitSprite(
        byte[] pageBuffer, int pageWidth, int pageHeight,
        byte[] rgba, int width, int height, AtlasRect rect, int bleed)
    {
        for (int y = 0; y < height; y++)
        {
            int sourceOffset = y * width * 4;
            long targetOffset = ((long)(rect.Y + y) * pageWidth + rect.X) * 4;
            Buffer.BlockCopy(rgba, sourceOffset, pageBuffer, (int)targetOffset, width * 4);
        }

        if (bleed > 0)
            ExtrudeEdges(pageBuffer, pageWidth, pageHeight, rect, bleed);
    }

    /// <summary>
    /// Edge-bleed extrusion: every pixel of the ring around the sprite copies the nearest sprite
    /// pixel (clamped sample), so bilinear sampling at the sprite border reads the sprite's own
    /// edge colour instead of a neighbour's.
    /// </summary>
    private static void ExtrudeEdges(byte[] pageBuffer, int pageWidth, int pageHeight, AtlasRect content, int bleed)
    {
        int x0 = Math.Max(0, content.X - bleed);
        int y0 = Math.Max(0, content.Y - bleed);
        int x1 = Math.Min(pageWidth, content.Right + bleed);
        int y1 = Math.Min(pageHeight, content.Bottom + bleed);

        for (int y = y0; y < y1; y++)
        {
            bool insideY = y >= content.Y && y < content.Bottom;
            int sampleY = Math.Clamp(y, content.Y, content.Bottom - 1);
            long sampleRow = (long)sampleY * pageWidth;

            for (int x = x0; x < x1; x++)
            {
                if (insideY && x >= content.X && x < content.Right)
                    continue; // real sprite pixel, not ring

                int sampleX = Math.Clamp(x, content.X, content.Right - 1);
                long sampleOffset = (sampleRow + sampleX) * 4;
                long targetOffset = ((long)y * pageWidth + x) * 4;

                pageBuffer[targetOffset] = pageBuffer[sampleOffset];
                pageBuffer[targetOffset + 1] = pageBuffer[sampleOffset + 1];
                pageBuffer[targetOffset + 2] = pageBuffer[sampleOffset + 2];
                pageBuffer[targetOffset + 3] = pageBuffer[sampleOffset + 3];
            }
        }
    }
}
