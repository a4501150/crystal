using System.Buffers;
using System.IO.Compression;
using Shared.Assets;

namespace AssetCompiler;

/// <summary>
/// Reader for Crystal <c>.Lib</c> v2/v3 sprite libraries.
///
/// File layout (matches <c>Client.KNI/MirGraphics/MLibrary.cs</c> exactly):
/// <list type="bullet">
/// <item><c>int32 version</c>, <c>int32 count</c>, and for v3+: <c>int32 frameSeek</c>.</item>
/// <item><c>int32[count]</c> index table. An offset of 0 marks an empty/missing frame.</item>
/// <item>For v3 with a valid <c>frameSeek</c>: <c>int32 frameCount</c> followed by
/// <c>{ byte mirAction; Frame }</c> entries (Frame = 8 × int32 + 2 × bool).</item>
/// <item>Each image at its index offset: 17-byte header
/// (<c>short Width, Height, X, Y, ShadowX, ShadowY; byte Shadow; int32 Length</c>),
/// then <c>Length</c> bytes of GZip-compressed BGRA pixels, and — when
/// <c>(Shadow &gt;&gt; 7) == 1</c> — a 12-byte mask header
/// (<c>short MaskWidth, MaskHeight, MaskX, MaskY; int32 MaskLength</c>) followed by
/// <c>MaskLength</c> bytes of GZip-compressed BGRA mask pixels.</item>
/// </list>
///
/// Pixels are stored exactly the way <c>MLibrary.CreateTexture</c> uploads them to XNA
/// <c>Texture2D</c>: no vertical flip is needed, only a B↔R byte swap (B,G,R,A → R,G,B,A).
/// </summary>
public static class LibReader
{
    private const int MaxPayloadBytes = 256 * 1024 * 1024; // sanity cap for a single compressed payload

    /// <summary>Decodes every frame of the library into memory at once.</summary>
    /// <remarks>
    /// Convenience API for small/medium libraries. For huge libraries (e.g. <c>Tiles.Lib</c>
    /// with 150k+ frames) use <see cref="Open"/> and stream frames one at a time instead.
    /// </remarks>
    public static DecodedLibrary Read(string libFilePath, string libName)
    {
        using Session session = Open(libFilePath, libName);
        var frames = new List<DecodedFrame>(session.FrameCount);
        for (int i = 0; i < session.FrameCount; i++)
        {
            DecodedFrame? frame = session.ReadFrame(i);
            if (frame != null)
                frames.Add(frame);
        }

        return new DecodedLibrary(libName, session.Version, frames.Count, frames, session.FrameSet);
    }

    /// <summary>Opens a library for streaming reads without decoding every frame up front.</summary>
    public static Session Open(string libFilePath, string libName) => new(libFilePath, libName);

    /// <summary>
    /// Returns a pixel buffer previously handed out by <see cref="Session.ReadFrame"/> to the
    /// shared pool. Callers streaming frames one at a time (e.g. <c>LibAtlasCompiler</c>)
    /// return each frame's <c>RgbaPixels</c>/<c>MaskRgbaPixels</c> once consumed, keeping peak
    /// memory flat. Buffers from the materializing <see cref="Read"/> must NOT be returned.
    /// </summary>
    internal static void ReturnPixels(byte[] buffer) => ArrayPool<byte>.Shared.Return(buffer);

    /// <summary>
    /// Streaming access to a <c>.Lib</c> file: the header (index table + frame set) is parsed
    /// on open, and individual frames are decoded lazily via <see cref="ReadFrame"/> so peak
    /// memory stays proportional to one frame.
    /// </summary>
    public sealed class Session : IDisposable
    {
        private readonly FileStream _stream;
        private readonly BinaryReader _reader;
        private int[] _indexTable = Array.Empty<int>();

        public Session(string libFilePath, string libName)
        {
            if (!File.Exists(libFilePath))
                throw new FileNotFoundException($"Library file not found: {libFilePath}", libFilePath);

            LibName = libName;
            _stream = new FileStream(libFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024);
            _reader = new BinaryReader(_stream, System.Text.Encoding.UTF8, leaveOpen: true);

            try
            {
                ParseHeader();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public string LibName { get; }

        /// <summary>On-disk library version (2 or 3).</summary>
        public int Version { get; private set; }

        /// <summary>Number of index slots declared by the header (empty slots decode as <c>null</c>).</summary>
        public int FrameCount { get; private set; }

        /// <summary>Action → frame mapping from the v3 frame-seek table, or <c>null</c> when absent.</summary>
        public Dictionary<string, AtlasActionFrame>? FrameSet { get; private set; }

        /// <summary>
        /// Decodes the frame at <paramref name="index"/>. Returns <c>null</c> for empty/missing
        /// slots (index offset 0) and for corrupt frames, instead of throwing.
        /// </summary>
        /// <remarks>
        /// The returned pixel buffers come from a shared pool: streaming callers must release
        /// <c>RgbaPixels</c>/<c>MaskRgbaPixels</c> via <see cref="LibReader.ReturnPixels"/>
        /// once the frame has been consumed.
        /// </remarks>
        public DecodedFrame? ReadFrame(int index)
        {
            if (index < 0 || index >= _indexTable.Length)
                return null;

            int offset = _indexTable[index];
            if (offset <= 0 || offset >= _stream.Length)
                return null;

            _stream.Seek(offset, SeekOrigin.Begin);

            // 17-byte MImage header: Width, Height, X, Y, ShadowX, ShadowY (shorts), Shadow (byte), Length (int32).
            short width = _reader.ReadInt16();
            short height = _reader.ReadInt16();
            short x = _reader.ReadInt16();
            short y = _reader.ReadInt16();
            short shadowX = _reader.ReadInt16();
            short shadowY = _reader.ReadInt16();
            byte shadow = _reader.ReadByte();
            int length = _reader.ReadInt32();

            if (width <= 0 || height <= 0 || length <= 0)
                return null;

            long required = (long)width * height * 4;
            if (required > int.MaxValue)
                return null;

            byte[]? payload = ReadExact(length);
            byte[]? pixels = payload == null ? null : GunzipExact(payload, (int)required);
            if (pixels == null)
                return null;

            // .Lib stores B,G,R,A; the client uploads R,G,B,A — swap B↔R in place, no vertical flip.
            SwapBgraToRgba(pixels, (int)required);

            byte[]? maskPixels = null;
            int maskWidth = 0, maskHeight = 0;
            short maskX = 0, maskY = 0;

            // Mask layer is signalled by the high bit of Shadow.
            if ((shadow >> 7) == 1)
            {
                try
                {
                    // 12-byte mask header follows the main payload.
                    short mw = _reader.ReadInt16();
                    short mh = _reader.ReadInt16();
                    maskX = _reader.ReadInt16();
                    maskY = _reader.ReadInt16();
                    int maskLength = _reader.ReadInt32();

                    if (mw > 0 && mh > 0 && maskLength > 0)
                    {
                        byte[]? maskPayload = ReadExact(maskLength);
                        byte[]? maskData = maskPayload == null ? null : GunzipCapped(maskPayload, MaxPayloadBytes);
                        if (maskData != null)
                        {
                            // Trust the mask header when the data covers it; otherwise fall back to the
                            // main sprite dimensions — the client draws the mask at Width×Height anyway.
                            long maskRequired = (long)mw * mh * 4;
                            long fallbackRequired = (long)width * height * 4;
                            if (maskData.LongLength >= maskRequired)
                            {
                                maskWidth = mw;
                                maskHeight = mh;
                            }
                            else if (maskData.LongLength >= fallbackRequired)
                            {
                                maskWidth = width;
                                maskHeight = height;
                            }

                            long maskBytes = (long)maskWidth * maskHeight * 4;
                            if (maskWidth > 0 && maskBytes <= int.MaxValue)
                            {
                                // Copy into a pooled buffer so streaming callers can release it
                                // through the same pool as the main pixel buffer.
                                maskPixels = ArrayPool<byte>.Shared.Rent((int)maskBytes);
                                Buffer.BlockCopy(maskData, 0, maskPixels, 0, (int)maskBytes);
                                SwapBgraToRgba(maskPixels, (int)maskBytes);
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is EndOfStreamException or IOException or InvalidDataException)
                {
                    maskPixels = null; // corrupt mask — the sprite itself is still usable
                }
            }

            return new DecodedFrame(
                index, width, height, x, y, shadowX, shadowY, shadow, pixels,
                maskPixels != null, maskWidth, maskHeight, maskX, maskY, maskPixels);
        }

        public void Dispose()
        {
            _reader.Dispose();
            _stream.Dispose();
        }

        private void ParseHeader()
        {
            Version = _reader.ReadInt32();
            if (Version < 2)
                throw new InvalidDataException($"{LibName}: unsupported .Lib version {Version} (expected 2 or 3).");

            int count = _reader.ReadInt32();

            int frameSeek = 0;
            if (Version >= 3)
                frameSeek = _reader.ReadInt32();

            if (count < 0 || _stream.Position + (long)count * 4 > _stream.Length)
                throw new InvalidDataException($"{LibName}: corrupt index table (count = {count}).");

            _indexTable = new int[count];
            for (int i = 0; i < count; i++)
                _indexTable[i] = _reader.ReadInt32();

            FrameCount = count;
            FrameSet = Version >= 3 ? ReadFrameSet(frameSeek) : null;
        }

        private Dictionary<string, AtlasActionFrame>? ReadFrameSet(int frameSeek)
        {
            if (frameSeek <= 0 || frameSeek >= _stream.Length)
                return null;

            try
            {
                _stream.Seek(frameSeek, SeekOrigin.Begin);
                int frameCount = _reader.ReadInt32();
                if (frameCount <= 0)
                    return null;

                var frames = new Dictionary<string, AtlasActionFrame>(frameCount, StringComparer.Ordinal);
                for (int i = 0; i < frameCount; i++)
                {
                    var action = (MirAction)_reader.ReadByte();
                    var frame = new AtlasActionFrame
                    {
                        Start = _reader.ReadInt32(),
                        Count = _reader.ReadInt32(),
                        Skip = _reader.ReadInt32(),
                        Interval = _reader.ReadInt32(),
                        EffectStart = _reader.ReadInt32(),
                        EffectCount = _reader.ReadInt32(),
                        EffectSkip = _reader.ReadInt32(),
                        EffectInterval = _reader.ReadInt32(),
                        Reverse = _reader.ReadBoolean(),
                        Blend = _reader.ReadBoolean(),
                    };
                    frames[action.ToString()] = frame;
                }

                return frames;
            }
            catch (Exception ex) when (ex is EndOfStreamException or IOException)
            {
                return null; // corrupt frame-set table — compile continues without it
            }
        }

        private byte[]? ReadExact(int length)
        {
            if (length < 0 || length > MaxPayloadBytes)
                return null;

            byte[] payload = _reader.ReadBytes(length);
            return payload.Length == length ? payload : null;
        }

        /// <summary>Gunzips <paramref name="payload"/>, reading exactly <paramref name="expectedBytes"/> bytes into a pooled buffer; extra output is discarded, short output is a failure. The returned buffer is pooled — release it with <see cref="ReturnPixels"/>.</summary>
        private static byte[]? GunzipExact(byte[] payload, int expectedBytes)
        {
            byte[] result = ArrayPool<byte>.Shared.Rent(expectedBytes);
            bool success = false;
            try
            {
                using var source = new MemoryStream(payload);
                using var gzip = new GZipStream(source, CompressionMode.Decompress);
                int total = 0;
                while (total < expectedBytes)
                {
                    int read = gzip.Read(result, total, expectedBytes - total);
                    if (read <= 0)
                        return null; // truncated image data (buffer returned by finally)
                    total += read;
                }

                success = true;
                return result;
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            {
                return null; // buffer returned by finally
            }
            finally
            {
                if (!success)
                    ArrayPool<byte>.Shared.Return(result);
            }
        }

        /// <summary>Gunzips <paramref name="payload"/> up to <paramref name="capBytes"/>; used for masks whose declared dimensions cannot be trusted.</summary>
        private static byte[]? GunzipCapped(byte[] payload, int capBytes)
        {
            try
            {
                using var source = new MemoryStream(payload);
                using var gzip = new GZipStream(source, CompressionMode.Decompress);
                var result = new MemoryStream(capBytes);
                byte[] buffer = new byte[64 * 1024];
                while (true)
                {
                    int read = gzip.Read(buffer, 0, buffer.Length);
                    if (read <= 0)
                        break;
                    if (result.Length + read > capBytes)
                        return null;
                    result.Write(buffer, 0, read);
                }

                return result.ToArray();
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            {
                return null;
            }
        }

        private static void SwapBgraToRgba(byte[] pixels, int byteCount)
        {
            // Pooled buffers may be larger than the logical image — only touch the real pixels.
            for (int i = 0; i + 2 < byteCount; i += 4)
                (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
        }
    }
}
