using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace AssetCompiler;

/// <summary>
/// Minimal, zero-dependency 32-bit RGBA PNG encoder and decoder used by <see cref="UiKitCompiler"/>
/// to export inspectable 2x UI parts under <c>GameData/Assets/UiKit/</c> and load optional manual
/// PNG overrides without pulling external imaging packages.
/// </summary>
public static class PngCodec
{
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static void SaveRgba(string path, byte[] rgba, int width, int height)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        byte[] bytes = EncodeRgba(rgba, width, height);
        File.WriteAllBytes(path, bytes);
    }

    public static byte[] EncodeRgba(byte[] rgba, int width, int height)
    {
        using var ms = new MemoryStream();
        ms.Write(Signature);

        byte[] ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // RGBA
        ihdr[10] = 0;
        ihdr[11] = 0;
        ihdr[12] = 0;
        WriteChunk(ms, "IHDR", ihdr);

        byte[] idat;
        using (var compressed = new MemoryStream())
        {
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            {
                int rowBytes = width * 4;
                byte[] rowBuf = new byte[rowBytes + 1];
                rowBuf[0] = 1; // Sub filter for compact lossless PNGs
                for (int y = 0; y < height; y++)
                {
                    int srcRow = y * rowBytes;
                    for (int x = 0; x < rowBytes; x++)
                    {
                        byte cur = rgba[srcRow + x];
                        byte left = x >= 4 ? rgba[srcRow + x - 4] : (byte)0;
                        rowBuf[1 + x] = (byte)(cur - left);
                    }
                    zlib.Write(rowBuf, 0, rowBuf.Length);
                }
            }
            idat = compressed.ToArray();
        }
        WriteChunk(ms, "IDAT", idat);
        WriteChunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    public static (byte[] Rgba, int Width, int Height) LoadRgba(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        if (data.Length < 8 || !data.AsSpan(0, 8).SequenceEqual(Signature))
            throw new InvalidDataException($"Invalid PNG signature: {path}");

        int pos = 8;
        int width = 0, height = 0;
        byte bitDepth = 0, colorType = 0;
        using var idatStream = new MemoryStream();

        while (pos + 12 <= data.Length)
        {
            int len = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(pos, 4));
            string type = Encoding.ASCII.GetString(data, pos + 4, 4);
            pos += 8;
            if (len < 0 || pos + len + 4 > data.Length)
                throw new InvalidDataException($"Truncated PNG chunk '{type}' in {path}");

            if (type == "IHDR")
            {
                width = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(pos, 4));
                height = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(pos + 4, 4));
                bitDepth = data[pos + 8];
                colorType = data[pos + 9];
                if (bitDepth != 8 || (colorType != 6 && colorType != 2))
                    throw new NotSupportedException($"PNG override must be 8-bit RGB or RGBA: {path}");
            }
            else if (type == "IDAT")
            {
                idatStream.Write(data, pos, len);
            }
            else if (type == "IEND")
            {
                break;
            }

            pos += len + 4; // skip chunk payload + CRC
        }

        if (width <= 0 || height <= 0)
            throw new InvalidDataException($"Missing IHDR in {path}");

        int bpp = colorType == 6 ? 4 : 3;
        int rawStride = width * bpp;
        byte[] raw = new byte[height * (rawStride + 1)];
        idatStream.Position = 0;
        using (var zlib = new ZLibStream(idatStream, CompressionMode.Decompress))
        {
            int readTotal = 0;
            while (readTotal < raw.Length)
            {
                int n = zlib.Read(raw, readTotal, raw.Length - readTotal);
                if (n <= 0) break;
                readTotal += n;
            }
        }

        byte[] recon = new byte[height * rawStride];
        for (int y = 0; y < height; y++)
        {
            byte filter = raw[y * (rawStride + 1)];
            int srcOff = y * (rawStride + 1) + 1;
            int dstOff = y * rawStride;
            int prevOff = (y - 1) * rawStride;

            for (int x = 0; x < rawStride; x++)
            {
                byte cur = raw[srcOff + x];
                byte a = x >= bpp ? recon[dstOff + x - bpp] : (byte)0;
                byte b = y > 0 ? recon[prevOff + x] : (byte)0;
                byte c = (x >= bpp && y > 0) ? recon[prevOff + x - bpp] : (byte)0;

                recon[dstOff + x] = filter switch
                {
                    0 => cur,
                    1 => (byte)(cur + a),
                    2 => (byte)(cur + b),
                    3 => (byte)(cur + ((a + b) >> 1)),
                    4 => (byte)(cur + Paeth(a, b, c)),
                    _ => throw new NotSupportedException($"Unsupported PNG filter {filter} in {path}"),
                };
            }
        }

        if (bpp == 4)
            return (recon, width, height);

        byte[] rgba = new byte[width * height * 4];
        for (int i = 0, j = 0; i < recon.Length; i += 3, j += 4)
        {
            rgba[j] = recon[i];
            rgba[j + 1] = recon[i + 1];
            rgba[j + 2] = recon[i + 2];
            rgba[j + 3] = 255;
        }
        return (rgba, width, height);
    }

    private static byte Paeth(byte a, byte b, byte c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a);
        int pb = Math.Abs(p - b);
        int pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc) return a;
        return pb <= pc ? b : c;
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        byte[] lenBytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBytes, data.Length);
        s.Write(lenBytes);

        byte[] typeBytes = Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes);
        s.Write(data);

        uint crc = 0xFFFFFFFFu;
        crc = UpdateCrc(crc, typeBytes);
        crc = UpdateCrc(crc, data);
        crc ^= 0xFFFFFFFFu;

        byte[] crcBytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
        s.Write(crcBytes);
    }

    private static uint[] BuildCrcTable()
    {
        uint[] table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    private static uint UpdateCrc(uint crc, byte[] buf)
    {
        for (int i = 0; i < buf.Length; i++)
            crc = CrcTable[(crc ^ buf[i]) & 0xFF] ^ (crc >> 8);
        return crc;
    }
}
