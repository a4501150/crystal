using System.Reflection;
using System.Runtime.InteropServices;

namespace AssetCompiler;

/// <summary>
/// Native <c>libwebp</c> binding for encoding atlas pages and decoding reference images.
///
/// The library is located by probing the candidate paths in order (Homebrew first on macOS),
/// and every entry point is bound through <c>NativeLibrary.GetExport</c> function pointers.
/// A <c>NativeLibrary.SetDllImportResolver</c> hook is also registered so any plain
/// <c>DllImport("libwebp")</c> in this assembly resolves through the same candidate list.
/// Verified exports of <c>libwebp.dylib</c> (1.7.x): <c>WebPEncodeRGBA</c>,
/// <c>WebPEncodeLosslessRGBA</c>, <c>WebPDecodeRGBA</c>, <c>WebPGetInfo</c>, <c>WebPFree</c>.
/// </summary>
public static unsafe class WebPCodec
{
    private static readonly string[] CandidatePaths =
    {
        "/opt/homebrew/opt/webp/lib/libwebp.dylib",
        "/usr/local/opt/webp/lib/libwebp.dylib",
        "libwebp.dylib",
        "libwebp.so.7",
        "libwebp.so",
        "libwebp.dll",
    };

    private static readonly object LoadLock = new();

    private static IntPtr _library;

    // size_t WebPEncodeRGBA(const uint8_t* rgba, int width, int height, int stride, float quality_factor, uint8_t** output)
    private delegate nuint EncodeRGBADelegate(byte* rgba, int width, int height, int stride, float quality, out IntPtr output);

    // size_t WebPEncodeLosslessRGBA(const uint8_t* rgba, int width, int height, int stride, uint8_t** output)
    private delegate nuint EncodeLosslessRGBADelegate(byte* rgba, int width, int height, int stride, out IntPtr output);

    // uint8_t* WebPDecodeRGBA(const uint8_t* data, size_t data_size, int* width, int* height)
    private delegate IntPtr DecodeRGBADelegate(byte* data, nuint dataSize, out int width, out int height);

    // int WebPGetInfo(const uint8_t* data, size_t data_size, int* width, int* height)
    private delegate int GetInfoDelegate(byte* data, nuint dataSize, out int width, out int height);

    // void WebPFree(void* ptr)
    private delegate void FreeDelegate(IntPtr ptr);

    private static EncodeRGBADelegate? _encodeRgba;
    private static EncodeLosslessRGBADelegate? _encodeLosslessRgba;
    private static DecodeRGBADelegate? _decodeRgba;
    private static GetInfoDelegate? _getInfo;
    private static FreeDelegate? _free;

    static WebPCodec()
    {
        try
        {
            NativeLibrary.SetDllImportResolver(typeof(WebPCodec).Assembly, ResolveLibrary);
        }
        catch (InvalidOperationException)
        {
            // Another component in this assembly already owns the resolver hook.
            // Function-pointer binding below does not depend on it.
        }

        IntPtr handle = TryLoadCandidates();
        if (handle != IntPtr.Zero)
            Bind(handle);
    }

    /// <summary>True when a native <c>libwebp</c> was found and bound successfully.</summary>
    public static bool IsAvailable => _encodeRgba != null;

    /// <summary>
    /// Encodes an RGBA (8-bit, row-major, stride = width * 4) buffer into WebP.
    /// </summary>
    /// <param name="quality">Lossy quality factor, 0–100. Ignored when <paramref name="lossless"/> is set.</param>
    public static byte[] EncodeRgba(byte[] rgba, int width, int height, float quality = 90f, bool lossless = false)
    {
        ArgumentNullException.ThrowIfNull(rgba);
        ValidateDimensions(width, height);

        long required = (long)width * height * 4;
        if (rgba.LongLength < required)
            throw new ArgumentException($"Pixel buffer is too small: {rgba.LongLength} bytes for {width}x{height} RGBA (needs {required}).", nameof(rgba));

        var encode = _encodeRgba ?? throw LibraryNotFound();
        var encodeLossless = _encodeLosslessRgba ?? throw LibraryNotFound();
        var free = _free ?? throw LibraryNotFound();

        int stride = width * 4;
        byte[] result;

        fixed (byte* source = rgba)
        {
            nuint encodedSize;
            IntPtr output;
            if (lossless)
            {
                encodedSize = encodeLossless(source, width, height, stride, out output);
            }
            else
            {
                float clampedQuality = Math.Clamp(quality, 0f, 100f);
                encodedSize = encode(source, width, height, stride, clampedQuality, out output);
            }

            if (output == IntPtr.Zero || encodedSize == 0)
                throw new InvalidOperationException("libwebp failed to encode the image.");

            try
            {
                if ((long)encodedSize > int.MaxValue)
                    throw new NotSupportedException("Encoded WebP exceeds the maximum supported size.");
                result = new byte[(int)encodedSize];
                Marshal.Copy(output, result, 0, (int)encodedSize);
            }
            finally
            {
                free(output);
            }
        }

        return result;
    }

    /// <summary>
    /// Decodes a WebP image (including lossy/lossless/alpha) into an RGBA buffer
    /// of <c>Width * Height * 4</c> bytes. The native buffer is released with <c>WebPFree</c>.
    /// </summary>
    public static (byte[] Rgba, int Width, int Height) DecodeRgba(byte[] webpData)
    {
        ArgumentNullException.ThrowIfNull(webpData);
        if (webpData.Length == 0)
            throw new ArgumentException("WebP data is empty.", nameof(webpData));

        var decode = _decodeRgba ?? throw LibraryNotFound();
        var getInfo = _getInfo ?? throw LibraryNotFound();
        var free = _free ?? throw LibraryNotFound();

        fixed (byte* data = webpData)
        {
            nuint dataSize = (nuint)webpData.Length;

            if (getInfo(data, dataSize, out _, out _) == 0)
                throw new InvalidDataException("Data is not a valid WebP image.");

            IntPtr output = decode(data, dataSize, out int width, out int height);
            if (output == IntPtr.Zero || width <= 0 || height <= 0)
                throw new InvalidDataException("WebP decoding failed.");

            try
            {
                long bytes = (long)width * height * 4;
                if (bytes > int.MaxValue)
                    throw new NotSupportedException("Decoded WebP exceeds the maximum supported size.");
                var rgba = new byte[(int)bytes];
                Marshal.Copy(output, rgba, 0, (int)bytes);
                return (rgba, width, height);
            }
            finally
            {
                free(output);
            }
        }
    }

    private static IntPtr ResolveLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (libraryName.StartsWith("libwebp", StringComparison.OrdinalIgnoreCase))
            return _library != IntPtr.Zero ? _library : TryLoadCandidates();
        return IntPtr.Zero;
    }

    private static IntPtr TryLoadCandidates()
    {
        lock (LoadLock)
        {
            if (_library != IntPtr.Zero)
                return _library;

            foreach (string candidate in CandidatePaths)
            {
                if (NativeLibrary.TryLoad(candidate, out IntPtr handle) && handle != IntPtr.Zero)
                {
                    _library = handle;
                    return handle;
                }
            }

            return IntPtr.Zero;
        }
    }

    private static void Bind(IntPtr handle)
    {
        _encodeRgba = GetFunction<EncodeRGBADelegate>(handle, "WebPEncodeRGBA");
        _encodeLosslessRgba = GetFunction<EncodeLosslessRGBADelegate>(handle, "WebPEncodeLosslessRGBA");
        _decodeRgba = GetFunction<DecodeRGBADelegate>(handle, "WebPDecodeRGBA");
        _getInfo = GetFunction<GetInfoDelegate>(handle, "WebPGetInfo");
        _free = GetFunction<FreeDelegate>(handle, "WebPFree");
    }

    private static T GetFunction<T>(IntPtr handle, string exportName)
    {
        return Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(handle, exportName));
    }

    private static void ValidateDimensions(int width, int height)
    {
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height), "Height must be positive.");
    }

    private static DllNotFoundException LibraryNotFound()
    {
        return new DllNotFoundException(
            $"libwebp could not be loaded. Searched: {string.Join(", ", CandidatePaths)}. " +
            "Install it with 'brew install webp' (macOS) or 'apt install libwebp7' (Linux).");
    }
}
