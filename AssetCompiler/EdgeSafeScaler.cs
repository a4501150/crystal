using System.Buffers;
using System.Diagnostics;
using System.IO.Compression;
using System.Text;

namespace AssetCompiler;

/// <summary>
/// Edge-safe RGBA upscaling for Mir2 assets, solving the two classic artifacts:
/// <list type="bullet">
/// <item>Dark/black halos around sprites after resampling — fixed by <see cref="DilateAlphaRgb"/>,
/// which seeds the RGB of fully transparent (A == 0) pixels with the average RGB of their opaque
/// neighbours before scaling, so the bicubic kernel never mixes in garbage black.</item>
/// <item>Grid seams between adjacent ground tiles — fixed by mirror-padding tiles 4 px on every
/// side before the bicubic resample (and unsharp pass), then cropping exactly back, so every
/// output pixel sees statistically identical neighbourhoods on both sides of a tile boundary.</item>
/// </list>
/// Also supports an optional external AI upscaler (e.g. Real-ESRGAN) driven through a command
/// template containing <c>{in}</c> and <c>{out}</c> placeholders; the exchange format is PNG
/// (written by a built-in minimal encoder, decoded back including scanline unfiltering), with
/// binary PPM (P6) accepted on output as well.
/// </summary>
public static class EdgeSafeScaler
{
    public const int DefaultDilateIterations = 2;
    public const int MirrorPadPixels = 4;
    public const float TileUnsharpAmount = 0.35f;
    public const float SpriteUnsharpAmount = 0.25f;
    public const int SpriteAlphaFloor = 12; // scaled alpha below this is snapped to 0

    /// <summary>
    /// Copies the average RGB of opaque (A &gt; 0) neighbour pixels into adjacent fully
    /// transparent (A == 0) pixels while keeping A == 0, eliminating dark/black halos during
    /// resampling. Mutates and returns <paramref name="rgba"/>.
    /// </summary>
    public static byte[] DilateAlphaRgb(byte[] rgba, int width, int height, int iterations = DefaultDilateIterations)
    {
        ArgumentNullException.ThrowIfNull(rgba);
        ValidateBuffer(rgba, width, height);

        if (iterations <= 0)
            return rgba;

        byte[] snapshot = ArrayPool<byte>.Shared.Rent(rgba.Length);
        try
        {
            for (int iteration = 0; iteration < iterations; iteration++)
            {
                Buffer.BlockCopy(rgba, 0, snapshot, 0, rgba.Length);

                for (int y = 0; y < height; y++)
                {
                    int yMin = y > 0 ? y - 1 : 0;
                    int yMax = y < height - 1 ? y + 1 : height - 1;

                    for (int x = 0; x < width; x++)
                    {
                        int index = (y * width + x) * 4;
                        if (snapshot[index + 3] != 0)
                            continue;

                        int xMin = x > 0 ? x - 1 : 0;
                        int xMax = x < width - 1 ? x + 1 : width - 1;

                        int r = 0, g = 0, b = 0, n = 0;
                        for (int ny = yMin; ny <= yMax; ny++)
                        {
                            int rowBase = ny * width;
                            for (int nx = xMin; nx <= xMax; nx++)
                            {
                                int neighborIndex = (rowBase + nx) * 4;
                                if (snapshot[neighborIndex + 3] == 0)
                                    continue;
                                r += snapshot[neighborIndex];
                                g += snapshot[neighborIndex + 1];
                                b += snapshot[neighborIndex + 2];
                                n++;
                            }
                        }

                        if (n == 0)
                            continue;

                        rgba[index] = (byte)(r / n);
                        rgba[index + 1] = (byte)(g / n);
                        rgba[index + 2] = (byte)(b / n);
                        // alpha stays 0 — the pixel must remain transparent, only its RGB is seeded
                    }
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(snapshot);
        }

        return rgba;
    }

    /// <summary>Edge-safe 2x upscale. See <see cref="UpscaleSprite(byte[], int, int, int, bool, byte[]?)"/>.</summary>
    public static byte[] UpscaleSprite2x(byte[] rgba, int width, int height, bool isTile)
        => UpscaleSprite(rgba, width, height, 2, isTile);

    /// <summary>
    /// Edge-safe integer-factor upscale of an RGBA buffer.
    /// Tiles (<paramref name="isTile"/>) are mirror-padded <see cref="MirrorPadPixels"/> px on all
    /// sides, bicubic-resampled, unsharpened (<see cref="TileUnsharpAmount"/>) and cropped back to
    /// exactly <c>width × scale</c> by <c>height × scale</c> — guaranteeing zero grid seams.
    /// Sprites are alpha-dilated first, resampled, gently unsharpened and get their scaled alpha
    /// thresholded (<c>A &lt; <see cref="SpriteAlphaFloor"/> → 0</c>) for clean edges.
    /// </summary>
    /// <param name="destination">
    /// Optional reusable output buffer (kept when large enough) so batch callers can avoid
    /// repeated large-allocation churn; must only be read for the first
    /// <c>width × scale × height × scale × 4</c> bytes.
    /// </param>
    public static byte[] UpscaleSprite(byte[] rgba, int width, int height, int scale, bool isTile, byte[]? destination = null)
    {
        ArgumentNullException.ThrowIfNull(rgba);
        ValidateBuffer(rgba, width, height);
        ArgumentOutOfRangeException.ThrowIfLessThan(scale, 1);

        if (scale == 1)
            return rgba;

        long scaledBytes = (long)width * scale * height * scale * 4;
        if (scaledBytes > int.MaxValue)
            throw new NotSupportedException($"Scaled frame {width}x{height} x{scale} exceeds the maximum supported size.");
        if (destination == null || destination.Length < scaledBytes)
            destination = new byte[scaledBytes];

        if (!isTile)
        {
            DilateAlphaRgb(rgba, width, height, DefaultDilateIterations);

            ResampleBicubic(rgba, width, height, scale, destination);
            UnsharpMaskRgb(destination, width * scale, height * scale, SpriteUnsharpAmount);
            FloorAlpha(destination, (int)scaledBytes, SpriteAlphaFloor);
            return destination;
        }
        else
        {
            int pad = MirrorPadPixels;
            int paddedWidth = width + pad * 2;
            int paddedHeight = height + pad * 2;
            long paddedBytes = (long)paddedWidth * paddedHeight * 4;
            long paddedScaledBytes = (long)paddedWidth * scale * paddedHeight * scale * 4;
            if (paddedBytes > int.MaxValue || paddedScaledBytes > int.MaxValue)
                throw new NotSupportedException($"Padded tile {paddedWidth}x{paddedHeight} x{scale} exceeds the maximum supported size.");

            byte[] padded = ArrayPool<byte>.Shared.Rent((int)paddedBytes);
            byte[] scaledPadded = ArrayPool<byte>.Shared.Rent((int)paddedScaledBytes);
            try
            {
                MirrorPadInto(rgba, width, height, pad, padded);
                ResampleBicubic(padded, paddedWidth, paddedHeight, scale, scaledPadded);

                int scaledPaddedWidth = paddedWidth * scale;
                int scaledPaddedHeight = paddedHeight * scale;
                UnsharpMaskRgb(scaledPadded, scaledPaddedWidth, scaledPaddedHeight, TileUnsharpAmount);

                // Crop the mirrored border back off so the result is exactly width*scale x height*scale.
                int scaledWidth = width * scale;
                int scaledHeight = height * scale;
                for (int y = 0; y < scaledHeight; y++)
                {
                    Buffer.BlockCopy(
                        scaledPadded, ((y + pad * scale) * scaledPaddedWidth + pad * scale) * 4,
                        destination, y * scaledWidth * 4,
                        scaledWidth * 4);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(padded);
                ArrayPool<byte>.Shared.Return(scaledPadded);
            }

            return destination;
        }
    }

    /// <summary>
    /// Runs an external upscaler process (e.g. Real-ESRGAN). <paramref name="commandTemplate"/>
    /// must contain <c>{in}</c> and <c>{out}</c> placeholders, which are replaced with quoted
    /// temp-file paths. The input is written as PNG; the output is read back as PNG (8-bit RGB/RGBA,
    /// non-interlaced) or binary PPM (P6). Returns <c>null</c> (and logs to stderr) on any failure
    /// or if the output is not exactly <c>width * scale</c> by <c>height * scale</c>.
    /// </summary>
    public static byte[]? TryExternalUpscale(string commandTemplate, byte[] rgba, int width, int height, int scale = 2)
    {
        if (string.IsNullOrWhiteSpace(commandTemplate))
            return null;
        if (!commandTemplate.Contains("{in}") || !commandTemplate.Contains("{out}"))
        {
            Console.Error.WriteLine("[EdgeSafeScaler] ExternalUpscalerCmd must contain {in} and {out} placeholders.");
            return null;
        }

        ValidateBuffer(rgba, width, height);

        string directory = Path.Combine(Path.GetTempPath(), "crystal-upscale-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            string inputPath = Path.Combine(directory, "input.png");
            string outputPath = Path.Combine(directory, "output.png");
            WritePng(inputPath, rgba, width, height);

            string command = commandTemplate
                .Replace("{in}", QuotePath(inputPath), StringComparison.Ordinal)
                .Replace("{out}", QuotePath(outputPath), StringComparison.Ordinal);

            var psi = new ProcessStartInfo
            {
                FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/bash",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add(OperatingSystem.IsWindows() ? "/c" : "-c");
            psi.ArgumentList.Add(command);

            using Process? process = Process.Start(psi);
            if (process == null)
                return null;

            // Drain both pipes concurrently so the child never blocks on a full pipe buffer.
            _ = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(900_000) || process.ExitCode != 0)
            {
                Console.Error.WriteLine($"[EdgeSafeScaler] external upscaler exited with {(process.HasExited ? process.ExitCode.ToString() : "timeout")}.");
                return null;
            }

            byte[]? result = TryReadImage(outputPath, width * scale, height * scale);
            if (result == null)
                Console.Error.WriteLine($"[EdgeSafeScaler] external upscaler output missing or not {width * scale}x{height * scale}.");
            return result;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[EdgeSafeScaler] external upscaler failed: {ex.Message}");
            return null;
        }
        finally
        {
            try
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
            catch
            {
                // best-effort temp cleanup
            }
        }
    }

    private static void ValidateBuffer(byte[] rgba, int width, int height)
    {
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height), "Height must be positive.");
        long required = (long)width * height * 4;
        if (rgba.LongLength < required)
            throw new ArgumentException($"Pixel buffer is too small: {rgba.LongLength} bytes for {width}x{height} RGBA (needs {required}).", nameof(rgba));
    }

    // ------------------------------------------------------------------
    // Catmull-Rom bicubic resampling (separable, weight tables per phase)
    // ------------------------------------------------------------------

    private static void ResampleBicubic(byte[] source, int sourceWidth, int sourceHeight, int scale, byte[] destination)
    {
        int destWidth = sourceWidth * scale;
        int destHeight = sourceHeight * scale;

        int[] xBase = new int[destWidth];
        var xWeights = new float[destWidth * 4];
        int[] yBase = new int[destHeight];
        var yWeights = new float[destHeight * 4];
        ComputeAxisWeights(sourceWidth, scale, xBase, xWeights);
        ComputeAxisWeights(sourceHeight, scale, yBase, yWeights);

        long midBytes = (long)destWidth * sourceHeight * 4;
        if (midBytes > int.MaxValue)
            throw new NotSupportedException("Intermediate resample buffer exceeds the maximum supported size.");
        byte[] mid = ArrayPool<byte>.Shared.Rent((int)midBytes);
        try
        {
            ResampleBicubicCore(source, sourceWidth, sourceHeight, scale, destination, xBase, xWeights, yBase, yWeights, mid);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(mid);
        }
    }

    private static void ResampleBicubicCore(
        byte[] source, int sourceWidth, int sourceHeight, int scale, byte[] destination,
        int[] xBase, float[] xWeights, int[] yBase, float[] yWeights, byte[] mid)
    {
        int destWidth = sourceWidth * scale;
        int destHeight = sourceHeight * scale;

        // Horizontal pass: sourceWidth x sourceHeight -> destWidth x sourceHeight.
        for (int y = 0; y < sourceHeight; y++)
        {
            int sourceRow = y * sourceWidth * 4;
            int midRow = y * destWidth * 4;
            for (int dx = 0; dx < destWidth; dx++)
            {
                int b = xBase[dx];
                int c0 = ClampIndex(b - 1, sourceWidth);
                int c1 = ClampIndex(b, sourceWidth);
                int c2 = ClampIndex(b + 1, sourceWidth);
                int c3 = ClampIndex(b + 2, sourceWidth);
                float w0 = xWeights[dx * 4];
                float w1 = xWeights[dx * 4 + 1];
                float w2 = xWeights[dx * 4 + 2];
                float w3 = xWeights[dx * 4 + 3];

                int i0 = sourceRow + c0 * 4;
                int i1 = sourceRow + c1 * 4;
                int i2 = sourceRow + c2 * 4;
                int i3 = sourceRow + c3 * 4;
                int output = midRow + dx * 4;
                for (int channel = 0; channel < 4; channel++)
                {
                    float value =
                        source[i0 + channel] * w0 + source[i1 + channel] * w1 +
                        source[i2 + channel] * w2 + source[i3 + channel] * w3;
                    mid[output + channel] = ClampByte(value + 0.5f);
                }
            }
        }

        // Vertical pass: destWidth x sourceHeight -> destWidth x destHeight.
        int midStride = destWidth * 4;
        for (int dy = 0; dy < destHeight; dy++)
        {
            int b = yBase[dy];
            int r0 = ClampIndex(b - 1, sourceHeight) * midStride;
            int r1 = ClampIndex(b, sourceHeight) * midStride;
            int r2 = ClampIndex(b + 1, sourceHeight) * midStride;
            int r3 = ClampIndex(b + 2, sourceHeight) * midStride;
            float w0 = yWeights[dy * 4];
            float w1 = yWeights[dy * 4 + 1];
            float w2 = yWeights[dy * 4 + 2];
            float w3 = yWeights[dy * 4 + 3];

            int destinationRow = dy * midStride;
            for (int dx = 0; dx < destWidth; dx++)
            {
                int column = dx * 4;
                for (int channel = 0; channel < 4; channel++)
                {
                    float value =
                        mid[r0 + column + channel] * w0 + mid[r1 + column + channel] * w1 +
                        mid[r2 + column + channel] * w2 + mid[r3 + column + channel] * w3;
                    destination[destinationRow + column + channel] = ClampByte(value + 0.5f);
                }
            }
        }
    }

    private static void ComputeAxisWeights(int sourceSize, int scale, int[] bases, float[] weights)
    {
        int destSize = sourceSize * scale;
        for (int d = 0; d < destSize; d++)
        {
            float sourcePosition = (d + 0.5f) / scale - 0.5f;
            int b = (int)MathF.Floor(sourcePosition);
            float t = sourcePosition - b;
            float t2 = t * t;
            float t3 = t2 * t;

            // Catmull-Rom kernel weights (sum to 1 for all t).
            weights[d * 4] = 0.5f * (-t3 + 2f * t2 - t);
            weights[d * 4 + 1] = 0.5f * (3f * t3 - 5f * t2 + 2f);
            weights[d * 4 + 2] = 0.5f * (-3f * t3 + 4f * t2 + t);
            weights[d * 4 + 3] = 0.5f * (t3 - t2);
            bases[d] = b;
        }
    }

    private static int ClampIndex(int value, int size)
        => value < 0 ? 0 : value >= size ? size - 1 : value;

    private static byte ClampByte(float value)
        => value <= 0f ? (byte)0 : value >= 255f ? (byte)255 : (byte)value;

    // ------------------------------------------------------------------
    // Unsharp mask / alpha floor / mirror padding
    // ------------------------------------------------------------------

    /// <summary>Mild 3x3 box-blur unsharp mask over the RGB channels (alpha untouched).</summary>
    private static void UnsharpMaskRgb(byte[] pixels, int width, int height, float amount)
    {
        if (amount <= 0f)
            return;

        byte[] blurred = ArrayPool<byte>.Shared.Rent(pixels.Length);
        try
        {
            UnsharpMaskRgbCore(pixels, blurred, width, height, amount);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(blurred);
        }
    }

    private static void UnsharpMaskRgbCore(byte[] pixels, byte[] blurred, int width, int height, float amount)
    {
        for (int y = 0; y < height; y++)
        {
            int y0 = (y > 0 ? y - 1 : y) * width;
            int y1 = y * width;
            int y2 = (y < height - 1 ? y + 1 : y) * width;
            for (int x = 0; x < width; x++)
            {
                int x0 = x > 0 ? x - 1 : x;
                int x2 = x < width - 1 ? x + 1 : x;

                int index = (y1 + x) * 4;
                int a = (y0 + x0) * 4;
                int b = (y0 + x) * 4;
                int c = (y0 + x2) * 4;
                int d = (y1 + x0) * 4;
                int e = (y1 + x2) * 4;
                int f = (y2 + x0) * 4;
                int g = (y2 + x) * 4;
                int h = (y2 + x2) * 4;

                for (int channel = 0; channel < 3; channel++)
                {
                    int sum =
                        pixels[a + channel] + pixels[b + channel] + pixels[c + channel] +
                        pixels[d + channel] + pixels[index + channel] + pixels[e + channel] +
                        pixels[f + channel] + pixels[g + channel] + pixels[h + channel];
                    blurred[index + channel] = (byte)((sum + 4) / 9);
                }

                blurred[index + 3] = pixels[index + 3];
            }
        }

        int byteCount = width * height * 4;
        for (int i = 0; i < byteCount; i += 4)
        {
            pixels[i] = ClampByte(pixels[i] + amount * (pixels[i] - blurred[i]) + 0.5f);
            pixels[i + 1] = ClampByte(pixels[i + 1] + amount * (pixels[i + 1] - blurred[i + 1]) + 0.5f);
            pixels[i + 2] = ClampByte(pixels[i + 2] + amount * (pixels[i + 2] - blurred[i + 2]) + 0.5f);
        }
    }

    private static void FloorAlpha(byte[] pixels, int byteCount, int threshold)
    {
        // Pooled buffers may be larger than the logical image — only touch the real pixels.
        for (int i = 3; i < byteCount; i += 4)
        {
            if (pixels[i] < threshold)
                pixels[i] = 0;
        }
    }

    /// <summary>Mirror-pads the source into <paramref name="destination"/> (must be at least (width + 2*pad) × (height + 2*pad) × 4 bytes).</summary>
    private static void MirrorPadInto(byte[] source, int width, int height, int pad, byte[] destination)
    {
        int paddedWidth = width + pad * 2;
        int paddedHeight = height + pad * 2;
        for (int y = 0; y < paddedHeight; y++)
        {
            int sy = MirrorCoordinate(y - pad, height);
            int sourceRow = sy * width * 4;
            int destinationRow = y * paddedWidth * 4;
            for (int x = 0; x < paddedWidth; x++)
            {
                int sx = MirrorCoordinate(x - pad, width);
                int sourceIndex = sourceRow + sx * 4;
                int destinationIndex = destinationRow + x * 4;
                destination[destinationIndex] = source[sourceIndex];
                destination[destinationIndex + 1] = source[sourceIndex + 1];
                destination[destinationIndex + 2] = source[sourceIndex + 2];
                destination[destinationIndex + 3] = source[sourceIndex + 3];
            }
        }
    }

    /// <summary>Reflected (mirror) index for coordinate <paramref name="value"/> in a range of <paramref name="size"/> px, folding repeatedly so any pad width is safe.</summary>
    private static int MirrorCoordinate(int value, int size)
    {
        if (size == 1)
            return 0;

        int period = size * 2 - 2;
        value %= period;
        if (value < 0)
            value += period;
        if (value >= size)
            value = period - value;
        return value;
    }

    // ------------------------------------------------------------------
    // External upscaler exchange: minimal PNG encoder + PNG/PPM decoder
    // ------------------------------------------------------------------

    private static string QuotePath(string path) => "\"" + path + "\"";

    private static byte[]? TryReadImage(string path, int expectedWidth, int expectedHeight)
    {
        byte[]? pixels = TryDecodePng(path, out int width, out int height);
        if (pixels == null)
            pixels = TryDecodePpm(path, out width, out height);

        if (pixels == null || width != expectedWidth || height != expectedHeight)
            return null;

        return pixels;
    }

    private static void WritePng(string path, byte[] rgba, int width, int height)
    {
        int stride = width * 4;
        long rawBytes = (long)(stride + 1) * height;
        if (rawBytes > int.MaxValue)
            throw new NotSupportedException("Frame exceeds the maximum supported PNG size.");
        var raw = new byte[(int)rawBytes];
        for (int y = 0; y < height; y++)
        {
            raw[y * (stride + 1)] = 0; // filter type 0 (None) per scanline
            Buffer.BlockCopy(rgba, y * stride, raw, y * (stride + 1) + 1, stride);
        }

        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
        stream.Write(PngSignature);

        var header = new byte[13];
        WriteBigEndian(header, 0, width);
        WriteBigEndian(header, 4, height);
        header[8] = 8;  // bit depth
        header[9] = 6;  // color type RGBA
        header[10] = 0; // compression
        header[11] = 0; // filter
        header[12] = 0; // no interlace
        WriteChunk(stream, "IHDR", header);

        var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal))
        {
            zlib.Write(raw);
        }

        WriteChunk(stream, "IDAT", compressed.ToArray());
        WriteChunk(stream, "IEND", Array.Empty<byte>());
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        var lengthBytes = new byte[4];
        WriteBigEndian(lengthBytes, 0, data.Length);
        stream.Write(lengthBytes);

        var typeBytes = new byte[4];
        for (int i = 0; i < 4; i++)
            typeBytes[i] = (byte)type[i];
        stream.Write(typeBytes);
        stream.Write(data);

        var crcBytes = new byte[4];
        WriteBigEndian(crcBytes, 0, (int)Crc32(typeBytes, data));
        stream.Write(crcBytes);
    }

    private static void WriteBigEndian(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static int ReadBigEndian(byte[] data, int offset)
        => (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];

    private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };

    /// <summary>Decodes a non-interlaced 8-bit PNG (color types 2 = RGB, 6 = RGBA) into RGBA.</summary>
    private static byte[]? TryDecodePng(string path, out int width, out int height)
    {
        width = 0;
        height = 0;
        try
        {
            byte[] file = File.ReadAllBytes(path);
            if (file.Length < 8)
                return null;
            for (int i = 0; i < 8; i++)
            {
                if (file[i] != PngSignature[i])
                    return null;
            }

            int chunkWidth = 0, chunkHeight = 0, bitDepth = -1, colorType = -1, interlace = -1;
            var idat = new MemoryStream();
            int position = 8;
            bool ended = false;
            while (position + 8 <= file.Length)
            {
                int length = ReadBigEndian(file, position);
                position += 4;
                if (length < 0 || position + 4 + (long)length + 4 > file.Length)
                    return null;

                string type = Encoding.ASCII.GetString(file, position, 4);
                position += 4;

                if (type == "IHDR")
                {
                    if (length < 13)
                        return null;
                    chunkWidth = ReadBigEndian(file, position);
                    chunkHeight = ReadBigEndian(file, position + 4);
                    bitDepth = file[position + 8];
                    colorType = file[position + 9];
                    interlace = file[position + 12];
                }
                else if (type == "IDAT")
                {
                    idat.Write(file, position, length);
                }
                else if (type == "IEND")
                {
                    ended = true;
                    break;
                }

                position += length + 4; // skip data + CRC
            }

            if (!ended || chunkWidth <= 0 || chunkHeight <= 0 || bitDepth != 8 || interlace != 0)
                return null;
            if (colorType != 6 && colorType != 2)
                return null;

            int channels = colorType == 6 ? 4 : 3;
            if (chunkWidth > int.MaxValue / channels)
                return null;
            int stride = chunkWidth * channels;
            long rawLength = (long)(stride + 1) * chunkHeight;
            long resultBytes = (long)chunkWidth * chunkHeight * 4;
            if (resultBytes > int.MaxValue)
                return null;

            byte[]? compressed = idat.ToArray();
            byte[]? raw = DecompressZlib(compressed);
            if (raw == null || raw.LongLength < rawLength)
                return null;

            // Scanline unfiltering (filters 0-4); curRow is reconstructed in place, prevRow carries the last line.
            var previousRow = new byte[stride];
            var currentRow = new byte[stride];
            var result = new byte[(int)resultBytes];

            for (int y = 0; y < chunkHeight; y++)
            {
                int filter = raw[y * (stride + 1)];
                int rowStart = y * (stride + 1) + 1;
                if (filter > 4)
                    return null;

                for (int x = 0; x < stride; x++)
                {
                    int leftIndex = x >= channels ? x - channels : -1;
                    int a = leftIndex >= 0 ? currentRow[leftIndex] : 0;
                    int b = previousRow[x];
                    int c = leftIndex >= 0 ? previousRow[leftIndex] : 0;
                    int value = raw[rowStart + x];

                    if (filter == 0)
                        currentRow[x] = (byte)value;
                    else if (filter == 1)
                        currentRow[x] = (byte)(value + a);
                    else if (filter == 2)
                        currentRow[x] = (byte)(value + b);
                    else if (filter == 3)
                        currentRow[x] = (byte)(value + ((a + b) >> 1));
                    else
                        currentRow[x] = (byte)(value + PaethPredictor(a, b, c));
                }

                for (int x = 0; x < chunkWidth; x++)
                {
                    int output = (y * chunkWidth + x) * 4;
                    if (channels == 4)
                    {
                        result[output] = currentRow[x * 4];
                        result[output + 1] = currentRow[x * 4 + 1];
                        result[output + 2] = currentRow[x * 4 + 2];
                        result[output + 3] = currentRow[x * 4 + 3];
                    }
                    else
                    {
                        result[output] = currentRow[x * 3];
                        result[output + 1] = currentRow[x * 3 + 1];
                        result[output + 2] = currentRow[x * 3 + 2];
                        result[output + 3] = 255;
                    }
                }

                Buffer.BlockCopy(currentRow, 0, previousRow, 0, stride);
            }

            width = chunkWidth;
            height = chunkHeight;
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static int PaethPredictor(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a);
        int pb = Math.Abs(p - b);
        int pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc)
            return a;
        return pb <= pc ? b : c;
    }

    private static byte[]? DecompressZlib(byte[] compressed)
    {
        try
        {
            using var source = new MemoryStream(compressed);
            using var zlib = new ZLibStream(source, CompressionMode.Decompress);
            using var destination = new MemoryStream();
            zlib.CopyTo(destination);
            return destination.ToArray();
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return null;
        }
    }

    /// <summary>Decodes a binary PPM (P6, maxval 255) into RGBA with alpha = 255.</summary>
    private static byte[]? TryDecodePpm(string path, out int width, out int height)
    {
        width = 0;
        height = 0;
        try
        {
            byte[] data = File.ReadAllBytes(path);
            int position = 0;
            if (!NextTokenMatches(data, ref position, "P6"))
                return null;
            if (!TryReadInt(data, ref position, out int w) ||
                !TryReadInt(data, ref position, out int h) ||
                !TryReadInt(data, ref position, out int maxval))
                return null;

            if (w <= 0 || h <= 0 || maxval != 255)
                return null;
            long pixelCount = (long)w * h;
            if (pixelCount > int.MaxValue / 4)
                return null;
            if (position >= data.Length || !IsWhitespace(data[position]))
                return null;
            position++;
            if (data.LongLength - position < pixelCount * 3)
                return null;

            var rgba = new byte[(int)(pixelCount * 4)];
            for (long i = 0; i < pixelCount; i++)
            {
                rgba[i * 4] = data[position + i * 3];
                rgba[i * 4 + 1] = data[position + i * 3 + 1];
                rgba[i * 4 + 2] = data[position + i * 3 + 2];
                rgba[i * 4 + 3] = 255;
            }

            width = w;
            height = h;
            return rgba;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool IsWhitespace(byte value) => value is 0x20 or 0x09 or 0x0D or 0x0A;

    private static void SkipWhitespaceAndComments(byte[] data, ref int position)
    {
        while (position < data.Length)
        {
            byte value = data[position];
            if (value == (byte)'#')
            {
                while (position < data.Length && data[position] != (byte)'\n')
                    position++;
            }
            else if (IsWhitespace(value))
            {
                position++;
            }
            else
            {
                break;
            }
        }
    }

    private static bool TryReadInt(byte[] data, ref int position, out int value)
    {
        value = 0;
        SkipWhitespaceAndComments(data, ref position);
        int start = position;
        while (position < data.Length && data[position] is >= (byte)'0' and <= (byte)'9')
        {
            value = value * 10 + (data[position] - (byte)'0');
            if (value > 1_000_000_000)
                return false;
            position++;
        }

        return position > start;
    }

    private static bool NextTokenMatches(byte[] data, ref int position, string token)
    {
        SkipWhitespaceAndComments(data, ref position);
        foreach (char c in token)
        {
            if (position >= data.Length || data[position] != (byte)c)
                return false;
            position++;
        }

        return true;
    }

    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[i] = c;
        }

        return table;
    }

    private static uint Crc32(byte[] a, byte[] b)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte value in a)
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        foreach (byte value in b)
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }
}
