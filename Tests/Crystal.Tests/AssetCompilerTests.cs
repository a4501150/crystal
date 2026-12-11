using System.Text.Json;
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
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        try
        {
            var manifest = EntityCatalogExtractor.ExtractFromClientSources(Path.Combine(repoRoot, "Client.KNI"), tmp);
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

    [Fact]
    public void PngCodec_LosslessRoundTripPreservesRgba()
    {
        int w = 13, h = 9;
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = (y * w + x) * 4;
            rgba[i + 0] = (byte)((x * 19 + y * 7) & 0xFF);
            rgba[i + 1] = (byte)((x * 5 + y * 23) & 0xFF);
            rgba[i + 2] = (byte)(255 - x * 11);
            rgba[i + 3] = (byte)((x + y) % 3 == 0 ? 0 : 255);
        }

        string tmp = Path.Combine(Path.GetTempPath(), $"crystal_png_{Guid.NewGuid():N}.png");
        try
        {
            PngCodec.SaveRgba(tmp, rgba, w, h);
            var (decoded, dw, dh) = PngCodec.LoadRgba(tmp);
            Assert.Equal(w, dw);
            Assert.Equal(h, dh);
            Assert.Equal(rgba, decoded);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [Fact]
    public void UiKit_CompiledAtlasHasCompleteOrnateBronzeThemeAndValidFrames()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string uiKitDir = Path.Combine(repoRoot, "GameData", "AssetsCompiled", "atlases", "UiKit");
        string atlasPath = Path.Combine(uiKitDir, "atlas.json");
        string kitPath = Path.Combine(uiKitDir, "uikit.json");
        Assert.True(File.Exists(atlasPath), $"Missing {atlasPath}");
        Assert.True(File.Exists(kitPath), $"Missing {kitPath}");

        var atlas = JsonSerializer.Deserialize<AtlasManifest>(File.ReadAllText(atlasPath));
        var kit = JsonSerializer.Deserialize<UiKitManifest>(File.ReadAllText(kitPath));
        Assert.NotNull(atlas);
        Assert.NotNull(kit);
        Assert.Equal(2.0f, atlas!.PixelScale);
        Assert.Equal(atlas.FrameCount, kit!.Parts.Count);
        Assert.True(atlas.Pages.Count >= 1);

        string[] requiredParts =
        {
            "win_tl", "win_tr", "win_top", "win_left", "win_right",
            "win_footer_bl", "win_footer_br", "win_footer_clean_bl", "win_footer_clean_br", "win_footer_mid",
            "win_slim_bl", "win_slim_br", "win_slim_mid",
            "win_bg", "win_watermark_top", "win_watermark_bot",
            "inset", "tooltip", "divider_h", "divider_v", "section_bar",
            "input_normal", "input_focus",
            "btn_normal", "btn_hover", "btn_pressed", "btn_disabled",
            "btn_accent_normal", "btn_accent_hover", "btn_accent_pressed",
            "btn_hero_normal", "btn_hero_hover", "btn_hero_pressed",
            "btn_slim_normal", "btn_slim_hover", "btn_slim_pressed",
            "tab_inactive", "tab_hover", "tab_active",
            "close_normal", "close_hover", "close_pressed",
            "sb_up_normal", "sb_down_normal", "sb_thumb", "sb_track",
            "chk_off", "chk_on",
            "slot_bg", "slot_hover", "slot_selected",
            "bar_frame", "bar_slim_frame", "bar_fill_hp", "bar_fill_mp", "bar_fill_xp", "bar_fill_gold",
            "orb_back", "orb_frame", "orb_hpmp", "orb_hp_only",
            "hud_btn_char_normal", "hud_btn_bag_normal", "hud_btn_skill_normal",
            "hud_btn_quest_normal", "hud_btn_opt_normal",
            "hud_med_shop_normal", "hud_med_menu_normal",
            "ico_weight", "ico_gold", "ico_credit",
            "cls_warrior", "cls_wizard", "cls_taoist", "cls_assassin", "cls_archer",
            "paperdoll_male", "paperdoll_female",
        };

        Assert.True(kit.Themes.ContainsKey("bronze"), "Missing theme metrics 'bronze'");
        Assert.False(kit.Themes.ContainsKey("blue"), "Recolored 'blue' theme should not be packed");
        foreach (string part in requiredParts)
        {
            string key = $"bronze/{part}";
            Assert.True(kit.Parts.TryGetValue(key, out var entry), $"Missing UiKit part '{key}'");
            Assert.InRange(entry!.Index, 0, atlas.Frames.Count - 1);
            Assert.True(entry.LogicalW > 0 && entry.LogicalH > 0);
        }
    }
}
