using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Wil2Lib;

// Converts classic WeMade .wil/.wix sprite archives into the Crystal .Lib v3
// format the client reads (see Client.KNI/MirGraphics/MLibrary.cs).
// Ports the reader logic from LibraryEditor/Graphics/WeMadeLibrary.cs without
// System.Drawing: images stay raw BGRA buffers.
public static class Program
{
    private const int LibVersion = 3;

    public static int Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.WriteLine("usage: Wil2Lib convert <in.wil> <in.wix> <out.Lib>");
            Console.WriteLine("       Wil2Lib bmp    <in.Lib> <outdir> [start] [count]");
            return 1;
        }

        switch (args[0])
        {
            case "convert":
                Convert(args[1], args[2], args[3]);
                return 0;
            case "bmp":
                DumpBmp(args[1], args[2], args.Length > 3 ? int.Parse(args[3]) : 0,
                        args.Length > 4 ? int.Parse(args[4]) : 20);
                return 0;
            default:
                Console.WriteLine("unknown command " + args[0]);
                return 1;
        }
    }

    // ---------------------------------------------------------------- WIL reading

    private sealed class WilImage
    {
        public short Width, Height, X, Y;
        public byte[] Bgra; // top-down rows, 4 bytes per pixel
    }

    private sealed class WilFile
    {
        public int[] Palette = new int[256];
        public int Version;
        public byte Type; // 0 classic palette wil, 2/5 newer wemade
        public WilImage[] Images;
    }

    private static WilFile ReadWil(string wilPath, string wixPath)
    {
        var wil = new WilFile();
        using var fs = new FileStream(wilPath, FileMode.Open, FileAccess.Read);
        using var r = new BinaryReader(fs);

        byte[] header = r.ReadBytes(49);
        if (header.Length < 49 || Encoding.ASCII.GetString(header, 0, 5) != "#ILIB")
            throw new InvalidDataException($"{wilPath}: not a WIL file");

        wil.Type = 0;
        if (header[40] == 1 || header[40] == 6) wil.Type = 2;
        else if (header[2] == 73 || header[2] == 72) wil.Type = 3;
        else if (header[48] == 32) wil.Type = 5;

        if ((wil.Type == 2 || wil.Type == 0) && r.ReadInt16() == 32) wil.Type = 5;

        int[] palette;
        if (wil.Type == 0)
        {
            fs.Seek(48, SeekOrigin.Begin);
            int paletteSize = r.ReadInt32();
            fs.Seek(4, SeekOrigin.Current);
            wil.Version = r.ReadInt32();
            fs.Seek(wil.Version == 0 ? 0 : 4, SeekOrigin.Current);
            palette = new int[paletteSize];
            palette[0] = unchecked((int)0xFF000000u);
            for (int i = 1; i < palette.Length; i++)
                palette[i] = r.ReadInt32() | unchecked((int)0xFF000000u);
        }
        else
        {
            // default WeMade 256-color palette (ported from WeMadeLibrary.cs)
            palette = DefaultPalette();
        }
        if (palette.Length > 256) wil.Type = 5; // >8bit files carry 16bit pixels
        wil.Palette = palette;

        // index table
        var offsets = new System.Collections.Generic.List<int>();
        using (var ix = new FileStream(wixPath, FileMode.Open, FileAccess.Read))
        using (var ir = new BinaryReader(ix))
        {
            switch (wil.Type)
            {
                case 2:
                case 5:
                    ir.ReadBytes(52);
                    break;
                case 3:
                    ir.ReadBytes(26);
                    if (ir.ReadUInt16() != 0xB13A) ix.Seek(24, SeekOrigin.Begin);
                    break;
                default:
                    ir.ReadBytes(wil.Version == 0 ? 48 : 52);
                    break;
            }
            while (ix.Position <= ix.Length - 4)
                offsets.Add(ir.ReadInt32());
        }

        wil.Images = new WilImage[offsets.Count];
        for (int i = 0; i < offsets.Count; i++)
            wil.Images[i] = ReadImage(r, fs, offsets[i], wil);
        return wil;
    }

    private static WilImage ReadImage(BinaryReader r, FileStream fs, long offset, WilFile wil)
    {
        var img = new WilImage();
        fs.Seek(offset, SeekOrigin.Begin);
        img.Width = r.ReadInt16();
        img.Height = r.ReadInt16();
        img.X = r.ReadInt16();
        img.Y = r.ReadInt16();
        int nSize = img.Width * img.Height;
        bool bo16bit = false;

        switch (wil.Type)
        {
            case 2:
                bo16bit = true;
                r.ReadInt16(); r.ReadInt16();
                nSize = r.ReadInt32();
                img.Width = nSize < 6 ? (short)0 : img.Width;
                break;
            case 5:
                r.ReadInt16(); r.ReadInt16();
                nSize = r.ReadInt32();
                img.Width = nSize < 6 ? (short)0 : img.Width;
                break;
        }
        if (nSize == 0) img.Width = 0;
        if (img.Width == 0 || img.Height == 0) return img; // blank slot

        byte[] bytes;
        if (wil.Type == 0)
        {
            if (wil.Palette.Length > 256) { bo16bit = true; nSize *= 2; }
            bytes = r.ReadBytes(nSize);
        }
        else // type 2/5: optional deflate, 16bit pixels
        {
            byte compressed = r.ReadByte();
            r.ReadBytes(5);
            if (compressed == 8)
            {
                var input = new MemoryStream(r.ReadBytes(nSize - 6));
                var output = new MemoryStream();
                using (var def = new DeflateStream(input, CompressionMode.Decompress))
                    def.CopyTo(output);
                bytes = output.ToArray();
            }
            else
            {
                bytes = r.ReadBytes(nSize - 6);
            }
        }

        int w = img.Width, h = img.Height;
        var bgra = new byte[w * h * 4];
        int index = 0;
        // WIL rows run bottom-up; the client texture upload expects top-down
        for (int row = h - 1; row >= 0; row--)
        {
            for (int x = 0; x < w; x++)
            {
                int o = (row * w + x) * 4;
                if (bo16bit)
                {
                    int color = bytes[index++] | (bytes[index++] << 8);
                    byte red = (byte)((color & 0xf800) >> 8);
                    byte green = (byte)((color & 0x07e0) >> 3);
                    byte blue = (byte)((color & 0x001f) << 3);
                    bgra[o] = blue; bgra[o + 1] = green; bgra[o + 2] = red; bgra[o + 3] = 255;
                }
                else
                {
                    byte pal = bytes[index++];
                    int v = wil.Palette[pal];
                    bgra[o] = (byte)(v & 0xFF);
                    bgra[o + 1] = (byte)((v >> 8) & 0xFF);
                    bgra[o + 2] = (byte)((v >> 16) & 0xFF);
                    // palette index 0 is the WIL transparent colour
                    bgra[o + 3] = pal == 0 ? (byte)0 : (byte)((v >> 24) & 0xFF);
                }
            }
        }
        img.Bgra = bgra;
        return img;
    }

    private static int[] DefaultPalette()
    {
        // ported verbatim from WeMadeLibrary.cs (values are ARGB ints)
        string[] vals =
        {
            "-16777216","-8388608","-16744448","-8355840","-16777088","-8388480","-16744320","-4144960","-11173737","-6440504",
            "-8686733","-13817559","-10857902","-10266022","-12437191","-14870504","-15200240","-14084072","-15726584","-886415",
            "-2005153","-42406","-52943","-2729390","-7073792","-7067368","-13039616","-9236480","-4909056","-4365486",
            "-12445680","-21863","-10874880","-9225943","-5944783","-7046285","-4369871","-11394800","-8703720","-13821936",
            "-7583183","-7067392","-4378368","-3771566","-9752296","-3773630","-3257856","-5938375","-10866408","-14020608",
            "-15398912","-12969984","-16252928","-14090240","-11927552","-6488064","-2359296","-2228224","-327680","-6524078",
            "-7050422","-9221591","-11390696","-7583208","-7846895","-11919104","-14608368","-2714534","-3773663","-1086720",
            "-35072","-5925756","-12439263","-15200248","-14084088","-14610432","-13031144","-7576775","-12441328","-9747944",
            "-8697320","-7058944","-7568261","-9739430","-11910599","-14081768","-12175063","-4872812","-8688806","-3231340",
            "-5927821","-7572646","-4877197","-2710157","-1071798","-1063284","-8690878","-9742791","-4352934","-10274560",
            "-2701651","-11386327","-7052520","-1059155","-5927837","-10266038","-4348549","-10862056","-4355023","-13291223",
            "-7043997","-8688822","-5927846","-10859991","-6522055","-12439280","-1069791","-15200256","-14081792","-6526208",
            "-7044006","-11386344","-9741783","-8690911","-6522079","-2185984","-10857927","-13555440","-3228293","-10266055",
            "-7044022","-3758807","-15688680","-12415926","-13530046","-15690711","-16246768","-16246760","-16242416","-15187415",
            "-5917267","-9735309","-15193815","-15187382","-13548982","-10238242","-12263937","-7547153","-9213127","-532935",
            "-528500","-530688","-9737382","-10842971","-12995089","-11887410","-13531979","-13544853","-2171178","-4342347",
            "-7566204","-526370","-16775144","-16246727","-16248791","-16246784","-16242432","-16756059","-16745506","-15718070",
            "-15713941","-15707508","-14591323","-15716006","-15711612","-13544828","-15195855","-11904389","-11375707","-14075549",
            "-15709474","-14079711","-11908551","-14079720","-11908567","-8684734","-6513590","-10855895","-12434924","-13027072",
            "-10921728","-3525332","-9735391","-14077696","-13551344","-13551336","-12432896","-11377896","-10849495","-13546984",
            "-15195904","-15191808","-15189744","-10255286","-9716406","-10242742","-10240694","-10838966","-11891655","-10238390",
            "-10234294","-11369398","-13536471","-10238374","-11354806","-15663360","-15193832","-11892662","-11868342","-16754176",
            "-16742400","-16739328","-16720384","-16716288","-16712960","-11904364","-10259531","-8680234","-9733162","-8943361",
            "-3750194","-7039844","-6515514","-13553351","-14083964","-15204220","-11910574","-11386245","-10265997","-3230217",
            "-7570532","-8969524","-2249985","-1002454","-2162529","-1894477","-1040","-6250332","-8355712","-65536",
            "-16711936","-256","-16776961","-65281","-16711681","-1",
        };
        var p = new int[256];
        p[0] = unchecked((int)0xFF000000u);
        for (int i = 1; i < 256; i++) p[i] = int.Parse(vals[i - 1]) | unchecked((int)0xFF000000u);
        return p;
    }

    // ---------------------------------------------------------------- Lib v3 writing

    private static void Convert(string wilPath, string wixPath, string outPath)
    {
        var wil = ReadWil(wilPath, wixPath);
        Console.WriteLine($"{Path.GetFileName(wilPath)}: type={wil.Type} version={wil.Version} images={wil.Images.Length}");

        using var outFs = new FileStream(outPath, FileMode.Create, FileAccess.Write);
        using var w = new BinaryWriter(outFs);

        int count = wil.Images.Length;
        w.Write(LibVersion);
        w.Write(count);
        w.Write(0); // frameSeek placeholder, patched after images
        var offsets = new int[count];
        long tableStart = outFs.Position;
        outFs.Seek(count * 4, SeekOrigin.Current); // reserve the index table

        for (int i = 0; i < count; i++)
        {
            var img = wil.Images[i];
            offsets[i] = (int)outFs.Position;
            byte[] payload = Array.Empty<byte>();
            if (img.Bgra != null) payload = GZip(img.Bgra);

            w.Write(img.Width);
            w.Write(img.Height);
            w.Write(img.X);
            w.Write(img.Y);
            w.Write((short)0); // ShadowX
            w.Write((short)0); // ShadowY
            w.Write((byte)0);  // Shadow, no mask layer
            w.Write(payload.Length);
            if (payload.Length > 0) w.Write(payload);
        }

        int frameSeek = (int)outFs.Position;
        w.Write(0); // frameCount

        outFs.Seek(8, SeekOrigin.Begin);
        w.Write(frameSeek);
        outFs.Seek(tableStart, SeekOrigin.Begin);
        foreach (int o in offsets) w.Write(o);

        Console.WriteLine($"wrote {outPath} ({outFs.Length} bytes)");
    }

    private static byte[] GZip(byte[] raw)
    {
        using var memory = new MemoryStream();
        using (var gzip = new GZipStream(memory, CompressionLevel.Optimal, true))
            gzip.Write(raw, 0, raw.Length);
        return memory.ToArray();
    }

    // ---------------------------------------------------------------- BMP export for inspection

    private static void DumpBmp(string libPath, string outDir, int start, int count)
    {
        Directory.CreateDirectory(outDir);
        using var fs = new FileStream(libPath, FileMode.Open, FileAccess.Read);
        using var r = new BinaryReader(fs);
        int version = r.ReadInt32();
        int imgCount = r.ReadInt32();
        int frameSeek = r.ReadInt32();
        var offsets = new int[imgCount];
        for (int i = 0; i < imgCount; i++) offsets[i] = r.ReadInt32();

        int end = Math.Min(imgCount, start + count);
        for (int i = start; i < end; i++)
        {
            fs.Seek(offsets[i], SeekOrigin.Begin);
            short w = r.ReadInt16(), h = r.ReadInt16();
            r.ReadInt16(); r.ReadInt16(); r.ReadInt16(); r.ReadInt16(); r.ReadByte();
            int len = r.ReadInt32();
            if (w <= 0 || h <= 0 || len <= 0)
            {
                Console.WriteLine($"{i}: blank ({w}x{h})");
                continue;
            }
            byte[] gz = r.ReadBytes(len);
            var bgra = new byte[w * h * 4];
            using (var src = new MemoryStream(gz))
            using (var gzip = new GZipStream(src, CompressionMode.Decompress))
            {
                int read = 0;
                while (read < bgra.Length)
                {
                    int n = gzip.Read(bgra, read, bgra.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
            }
            WriteBmp(Path.Combine(outDir, $"{i}.bmp"), bgra, w, h);
        }
        Console.WriteLine($"dumped {start}..{end - 1} of {imgCount} from {libPath} (lib version {version})");
    }

    private static void WriteBmp(string path, byte[] bgra, int w, int h)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var wtr = new BinaryWriter(fs);
        int stride = (w * 4 + 3) & ~3;
        int dataSize = stride * h;
        int fileSize = 54 + dataSize;
        wtr.Write((byte)'B'); wtr.Write((byte)'M');
        wtr.Write(fileSize); wtr.Write(0); wtr.Write(54);
        wtr.Write(40); wtr.Write(w); wtr.Write(h); wtr.Write((short)1); wtr.Write((short)32);
        wtr.Write(0); wtr.Write(dataSize); wtr.Write(2835); wtr.Write(2835); wtr.Write(0); wtr.Write(0);
        var row = new byte[stride];
        for (int y = h - 1; y >= 0; y--) // BMP rows are bottom-up
        {
            Buffer.BlockCopy(bgra, y * w * 4, row, 0, w * 4);
            fs.Write(row, 0, stride);
        }
    }
}
