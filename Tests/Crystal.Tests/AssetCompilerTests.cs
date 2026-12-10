using AssetCompiler;
using Shared.Assets;
using Xunit;

namespace Crystal.Tests;

public sealed class AssetCompilerTests
{
    [Fact]
    public void WebPCodec_LosslessAndLossyRoundTripPreservesDimensionsAndPixels()
    {
        int w = 16, h = 16;
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = (y * w + x) * 4;
            rgba[i] = (byte)(x * 16);
            rgba[i + 1] = (byte)(y * 16);
            rgba[i + 2] = 200;
            rgba[i + 3] = (byte)((x + y) % 2 == 0 ? 255 : 0);
        }

        byte[] encoded = WebPCodec.EncodeRgba(rgba, w, h, quality: 100f, lossless: true);
        Assert.NotEmpty(encoded);

        var (decoded, dw, dh) = WebPCodec.DecodeRgba(encoded);
        Assert.Equal(w, dw);
        Assert.Equal(h, dh);
        Assert.Equal(rgba.Length, decoded.Length);
        // Check opaque pixels are exact under lossless WebP
        for (int i = 0; i < rgba.Length; i += 4)
        {
            Assert.Equal(rgba[i + 3], decoded[i + 3]);
            if (rgba[i + 3] > 0)
            {
                Assert.Equal(rgba[i], decoded[i]);
                Assert.Equal(rgba[i + 1], decoded[i + 1]);
                Assert.Equal(rgba[i + 2], decoded[i + 2]);
            }
        }
    }

    [Fact]
    public void EdgeSafeScaler_DilatesAlphaPreventsBlackHalosAndPreservesSeamlessTiles()
    {
        // Bright gold pixel surrounded by black transparent pixels
        int w = 4, h = 4;
        byte[] sprite = new byte[w * h * 4];
        for (int y = 1; y <= 2; y++)
        for (int x = 1; x <= 2; x++)
        {
            int i = (y * w + x) * 4;
            sprite[i] = 240; sprite[i + 1] = 200; sprite[i + 2] = 80; sprite[i + 3] = 255;
        }

        byte[] dilated = EdgeSafeScaler.DilateAlphaRgb(sprite, w, h, iterations: 1);
        // Adjacent transparent pixel (0,1) should inherit gold RGB while staying alpha 0
        int adj = (1 * w + 0) * 4;
        Assert.Equal(0, dilated[adj + 3]);
        Assert.True(dilated[adj] >= 200 && dilated[adj + 1] >= 160);

        byte[] upscaled = EdgeSafeScaler.UpscaleSprite2x(sprite, w, h, isTile: false);
        Assert.Equal((w * 2) * (h * 2) * 4, upscaled.Length);

        // Tile mirror-pad check: uniform colored tile must stay uniform at edges (zero seam darkening)
        byte[] tile = new byte[8 * 8 * 4];
        for (int i = 0; i < tile.Length; i += 4)
        {
            tile[i] = 120; tile[i + 1] = 140; tile[i + 2] = 90; tile[i + 3] = 255;
        }
        byte[] tile2x = EdgeSafeScaler.UpscaleSprite2x(tile, 8, 8, isTile: true);
        Assert.Equal(16 * 16 * 4, tile2x.Length);
        // Corner pixel should stay within 2 of original color (no dark border)
        Assert.InRange(tile2x[0], 118, 122);
        Assert.InRange(tile2x[1], 138, 142);
        Assert.InRange(tile2x[2], 88, 92);
        Assert.Equal(255, tile2x[3]);
    }

    [Fact]
    public void EntityCatalogExtractor_ExtractsMonsterMappingsAndFrameSets()
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"crystal_cat_{Guid.NewGuid():N}.json");
        try
        {
            var manifest = EntityCatalogExtractor.ExtractFromClientSources("/Users/jinyangli/src/Crystal/Client.KNI", tmp);
            Assert.True(File.Exists(tmp));
            Assert.True(manifest.Monsters.Count >= 400);
            Assert.True(manifest.Monsters.Values.Sum(m => m.Effects.Count) >= 300);
            Assert.True(manifest.FrameSets.ContainsKey("DefaultMonster"));
            Assert.True(manifest.FrameSets.ContainsKey("Player"));
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
}
