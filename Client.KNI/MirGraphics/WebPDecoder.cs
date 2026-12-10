using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Client.MirGraphics
{
    /// <summary>
    /// Decodes WebP bytes to RGBA32 pixel data.
    ///
    /// Fast path: native <c>libwebp</c> via P/Invoke (<c>WebPDecodeRGBA</c> +
    /// <c>WebPFree</c>), resolved through <see cref="NativeLibrary"/> so it works
    /// with Homebrew (/opt/homebrew/opt/webp), system installs and Windows DLLs.
    /// Fallback path: SixLabors.ImageSharp, pure managed, works on any platform
    /// even when libwebp is not installed.
    ///
    /// Both paths emit identical output: RGBA byte order, rows top-down
    /// (matches what the atlas compiler feeds in from ImageSharp).
    /// </summary>
    internal static class WebPDecoder
    {
        public readonly struct WebPImage
        {
            public readonly byte[] Rgba;
            public readonly int Width;
            public readonly int Height;

            public WebPImage(byte[] rgba, int width, int height)
            {
                Rgba = rgba;
                Width = width;
                Height = height;
            }
        }

        private const int BytesPerPixel = 4;

        private static readonly string[] NativeCandidates =
        {
            "/opt/homebrew/opt/webp/lib/libwebp.dylib", // Homebrew (Apple Silicon)
            "libwebp.dylib",                            // macOS system / custom rpath
            "libwebp.so",                               // Linux
            "libwebp.dll",                              // Windows
        };

        private static IntPtr _nativeLib;
        private static bool _nativeProbed;

        private static WebPGetInfoDelegate _getInfo;
        private static WebPDecodeRGBADelegate _decodeRGBA;
        private static WebPFreeDelegate _free;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private unsafe delegate int WebPGetInfoDelegate(byte* data, UIntPtr dataSize, int* width, int* height);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private unsafe delegate byte* WebPDecodeRGBADelegate(byte* data, UIntPtr dataSize, int* width, int* height);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private unsafe delegate void WebPFreeDelegate(void* ptr);

        /// <summary>
        /// Decodes a WebP payload into RGBA32 bytes. Returns false when the data
        /// is not a decodable WebP image (both decoder paths failed).
        /// </summary>
        public static bool TryDecode(byte[] webpBytes, out WebPImage image)
        {
            image = default;

            if (webpBytes == null || webpBytes.Length < 12)
                return false;

            if (TryDecodeNative(webpBytes, out image))
                return true;

            return TryDecodeImageSharp(webpBytes, out image);
        }

        #region Native libwebp path

        private static bool TryDecodeNative(byte[] webpBytes, out WebPImage image)
        {
            image = default;

            if (!TryBindNative())
                return false;

            try
            {
                unsafe
                {
                    int width, height;
                    fixed (byte* dataPtr = webpBytes)
                    {
                        if (_getInfo(dataPtr, (UIntPtr)webpBytes.Length, &width, &height) == 0)
                            return false;

                        byte* decoded = _decodeRGBA(dataPtr, (UIntPtr)webpBytes.Length, &width, &height);
                        if (decoded == null)
                            return false;

                        try
                        {
                            var rgba = new byte[width * height * BytesPerPixel];
                            Marshal.Copy(new IntPtr(decoded), rgba, 0, rgba.Length);
                            image = new WebPImage(rgba, width, height);
                            return true;
                        }
                        finally
                        {
                            _free(decoded);
                        }
                    }
                }
            }
            catch
            {
                // native decode failed for any reason — fall through to ImageSharp
                image = default;
                return false;
            }
        }

        private static bool TryBindNative()
        {
            if (_nativeProbed)
                return _nativeLib != IntPtr.Zero;

            _nativeProbed = true;

            foreach (string candidate in NativeCandidates)
            {
                if (!NativeLibrary.TryLoad(candidate, out _nativeLib))
                    continue;

                try
                {
                    _getInfo = (WebPGetInfoDelegate)Marshal.GetDelegateForFunctionPointer(
                        NativeLibrary.GetExport(_nativeLib, "WebPGetInfo"), typeof(WebPGetInfoDelegate));
                    _decodeRGBA = (WebPDecodeRGBADelegate)Marshal.GetDelegateForFunctionPointer(
                        NativeLibrary.GetExport(_nativeLib, "WebPDecodeRGBA"), typeof(WebPDecodeRGBADelegate));
                    _free = (WebPFreeDelegate)Marshal.GetDelegateForFunctionPointer(
                        NativeLibrary.GetExport(_nativeLib, "WebPFree"), typeof(WebPFreeDelegate));
                    return true;
                }
                catch
                {
                    // missing exports — treat as unavailable and keep probing
                    if (_nativeLib != IntPtr.Zero)
                    {
                        NativeLibrary.Free(_nativeLib);
                        _nativeLib = IntPtr.Zero;
                    }
                }
            }

            return false;
        }

        #endregion

        #region ImageSharp fallback path

        private static bool TryDecodeImageSharp(byte[] webpBytes, out WebPImage image)
        {
            image = default;

            try
            {
                using Image<Rgba32> decoded = Image.Load<Rgba32>(webpBytes);
                var rgba = new byte[decoded.Width * decoded.Height * BytesPerPixel];
                decoded.CopyPixelDataTo(rgba);
                image = new WebPImage(rgba, decoded.Width, decoded.Height);
                return true;
            }
            catch
            {
                image = default;
                return false;
            }
        }

        #endregion
    }
}
