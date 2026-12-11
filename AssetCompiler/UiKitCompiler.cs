using System.Text.Json;
using Shared.Assets;

namespace AssetCompiler;

/// <summary>
/// Extracts, cleans, seamlessly blends, and packs the modular 2x Retina Mir2 UI component kit
/// (<c>GameData/AssetsCompiled/atlases/UiKit/</c>) directly from the compiled 2x source atlases
/// (<c>Prguse</c>, <c>Prguse2</c>, <c>Title</c>).
///
/// Every pixel in the <c>bronze</c> (<c>OrnateBronze</c>) theme comes from genuine painted Mir2
/// source art (no synthetic palette-swapped themes). Additional themes can be added cleanly once
/// genuine independent art libraries are supplied.
///
/// Every generated part is exported as an inspectable 2x PNG under <c>GameData/Assets/UiKit/&lt;theme&gt;/</c>.
/// If a hand-edited override exists at <c>GameData/Assets/UiKit/overrides/&lt;theme&gt;/&lt;part&gt;.png</c>,
/// that override is packed instead so artists can refine any single piece without touching code.
/// </summary>
public sealed class UiKitCompiler
{
    private const int Scale = 2;

    private sealed record RgbaImage(int Width, int Height, byte[] Pixels);

    private sealed class AtlasSourceReader
    {
        private readonly string _atlasRoot;
        private readonly Dictionary<string, (AtlasManifest Manifest, Dictionary<int, AtlasFrameEntry> ByIndex)> _manifests = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<(string Lib, int Page), RgbaImage> _pages = new();

        public AtlasSourceReader(string atlasRoot) => _atlasRoot = atlasRoot;

        public RgbaImage ExtractFrame(string libName, int index)
        {
            if (!_manifests.TryGetValue(libName, out var loaded))
            {
                string manifestPath = Path.Combine(_atlasRoot, libName, "atlas.json");
                if (!File.Exists(manifestPath))
                    throw new FileNotFoundException($"Source atlas not found: {manifestPath}");
                var manifest = JsonSerializer.Deserialize<AtlasManifest>(File.ReadAllText(manifestPath))
                    ?? throw new InvalidDataException($"Invalid atlas manifest: {manifestPath}");
                var byIdx = new Dictionary<int, AtlasFrameEntry>(manifest.Frames.Count);
                foreach (var f in manifest.Frames)
                    byIdx[f.Index] = f;
                loaded = (manifest, byIdx);
                _manifests[libName] = loaded;
            }

            if (!loaded.ByIndex.TryGetValue(index, out var entry) || entry.Page < 0)
                throw new InvalidOperationException($"Frame {libName}#{index} not found in compiled atlas.");

            var key = (libName, entry.Page);
            if (!_pages.TryGetValue(key, out var page))
            {
                string pagePath = Path.Combine(_atlasRoot, libName, loaded.Manifest.Pages[entry.Page]);
                byte[] webp = File.ReadAllBytes(pagePath);
                var (rgba, pw, ph) = WebPCodec.DecodeRgba(webp);
                page = new RgbaImage(pw, ph, rgba);
                _pages[key] = page;
            }

            return CropPhys(page, entry.X, entry.Y, entry.W, entry.H);
        }
    }

    private sealed record PartSpec(
        string Key,
        RgbaImage Image,
        int SliceLeft = 0,
        int SliceRight = 0,
        int SliceTop = 0,
        int SliceBottom = 0);

    public (int PartCount, int PageCount, long TotalBytes) Compile(string assetsDir, string compiledRoot)
    {
        string atlasRoot = Path.Combine(compiledRoot, "atlases");
        string kitSourceDir = Path.Combine(assetsDir, "UiKit");
        string overrideDir = Path.Combine(kitSourceDir, "overrides");
        string outDir = Path.Combine(atlasRoot, "UiKit");
        Directory.CreateDirectory(kitSourceDir);
        Directory.CreateDirectory(outDir);

        var reader = new AtlasSourceReader(atlasRoot);
        var parts = new List<PartSpec>();
        var manifest = new UiKitManifest { Version = 1, PixelScale = Scale };

        BuildBronzeTheme(reader, parts, manifest);

        // Export inspectable PNGs and apply any manual overrides before packing.
        var resolvedParts = new List<PartSpec>(parts.Count);
        foreach (var part in parts)
        {
            string relPath = part.Key.Replace('/', Path.DirectorySeparatorChar) + ".png";
            string exportPath = Path.Combine(kitSourceDir, relPath);
            PngCodec.SaveRgba(exportPath, part.Image.Pixels, part.Image.Width, part.Image.Height);

            string overridePath = Path.Combine(overrideDir, relPath);
            if (File.Exists(overridePath))
            {
                var (rgba, w, h) = PngCodec.LoadRgba(overridePath);
                Console.WriteLine($"[uikit] override applied: {part.Key} ({w}x{h})");
                resolvedParts.Add(part with { Image = new RgbaImage(w, h, rgba) });
            }
            else
            {
                resolvedParts.Add(part);
            }
        }

        // Pack all 2x UI parts into lossless WebP atlas pages using MaxRectsPacker.
        var atlas = new AtlasManifest
        {
            Version = 1,
            LibName = "UiKit",
            PixelScale = Scale,
        };

        var packer = new MaxRectsPacker(maxPageSize: 2048, spacing: 2, edgeBleed: 1);
        byte[] pageBuffer = new byte[packer.PageWidth * packer.PageHeight * 4];
        int placedInPage = 0;
        long totalBytes = 0;

        void FlushPage()
        {
            if (placedInPage == 0) return;
            byte[] encoded = WebPCodec.EncodeRgba(pageBuffer, packer.PageWidth, packer.PageHeight, quality: 100f, lossless: true);
            string fileName = $"page_{atlas.Pages.Count:000}.webp";
            File.WriteAllBytes(Path.Combine(outDir, fileName), encoded);
            atlas.Pages.Add(fileName);
            totalBytes += encoded.Length;
            placedInPage = 0;
            Array.Clear(pageBuffer);
        }

        for (int i = 0; i < resolvedParts.Count; i++)
        {
            var part = resolvedParts[i];
            int w = part.Image.Width;
            int h = part.Image.Height;

            AtlasRect? placed = packer.Insert(w, h);
            if (placed is null)
            {
                FlushPage();
                packer.StartPage();
                placed = packer.Insert(w, h)
                    ?? throw new InvalidOperationException($"UI part '{part.Key}' ({w}x{h}) exceeds atlas page size.");
            }

            var rect = placed.Value;
            BlitWithBleed(pageBuffer, packer.PageWidth, packer.PageHeight, part.Image.Pixels, w, h, rect, packer.EdgeBleed);
            placedInPage++;

            int logicalW = Math.Max(1, w / Scale);
            int logicalH = Math.Max(1, h / Scale);

            atlas.Frames.Add(new AtlasFrameEntry
            {
                Index = i,
                Page = atlas.Pages.Count,
                X = rect.X,
                Y = rect.Y,
                W = w,
                H = h,
                LogicalW = logicalW,
                LogicalH = logicalH,
            });
            atlas.FrameCount++;

            manifest.Parts[part.Key] = new UiKitPartEntry
            {
                Index = i,
                LogicalW = logicalW,
                LogicalH = logicalH,
                SliceLeft = part.SliceLeft,
                SliceRight = part.SliceRight,
                SliceTop = part.SliceTop,
                SliceBottom = part.SliceBottom,
            };
        }

        FlushPage();

        var jsonOpts = new JsonSerializerOptions { WriteIndented = true };
        byte[] atlasBytes = JsonSerializer.SerializeToUtf8Bytes(atlas, jsonOpts);
        File.WriteAllBytes(Path.Combine(outDir, "atlas.json"), atlasBytes);
        totalBytes += atlasBytes.Length;

        byte[] kitBytes = JsonSerializer.SerializeToUtf8Bytes(manifest, jsonOpts);
        File.WriteAllBytes(Path.Combine(outDir, "uikit.json"), kitBytes);
        totalBytes += kitBytes.Length;

        return (resolvedParts.Count, atlas.Pages.Count, totalBytes);
    }

    // ------------------------------------------------------------------
    // OrnateBronze Theme (Prguse#961/#950/#1/#4/#6, Prguse2#920-922/#423/#434, Title#841-843/#196)
    // ------------------------------------------------------------------

    private static void BuildBronzeTheme(AtlasSourceReader reader, List<PartSpec> parts, UiKitManifest manifest)
    {
        const string T = "bronze";

        var f961 = reader.ExtractFrame("Prguse", 961);   // 316x466 logical
        var f950 = reader.ExtractFrame("Prguse", 950);   // 316x466 logical
        var f196 = reader.ExtractFrame("Title", 196);    // 316x236 logical (Inventory item grid)
        var f749 = reader.ExtractFrame("Title", 749);    // 700x480 logical (GameShop currency crystal gem)
        var hud1 = reader.ExtractFrame("Prguse", 1);     // 1024x152 logical (HUD bar with carved gold orb socket)

        // --- Window Chrome (15-slice: Header + Body + Heavy Jade Footer / Clean Heavy Footer / Slim Bottom) ---
        var winTl = CropLogical(f961, 0, 0, 32, 34);
        var winTr = FlipX(winTl); // clean mirrored TR (no baked close X)
        var winTopRaw = CropLogical(f961, 44, 0, 176, 34);
        var winTop = MakeSeamlessX(winTopRaw, targetLogicalW: 128, overlapLogical: 48);
        AlignEdgeToColumn(winTop, winTl, blendLogicalW: 8);

        var winLeftRaw = CropLogical(f961, 0, 60, 10, 176);
        var winLeft = MakeSeamlessY(winLeftRaw, targetLogicalH: 128, overlapLogical: 48);
        var winRight = FlipX(winLeft); // clean mirrored right rail (no baked scrollbar)

        var footerBl = CropLogical(f961, 0, 430, 44, 36);
        var footerBr = FlipX(footerBl);
        var footerMidRaw = CropLogical(f961, 48, 430, 176, 36);
        var footerMid = MakeSeamlessX(footerMidRaw, targetLogicalW: 128, overlapLogical: 48);
        AlignEdgeToColumn(footerMid, footerBl, blendLogicalW: 12);

        // Clean heavy jade footer corners (no bottom-corner golden filigree triangles, ideal for compact panels)
        var footerCleanBl = BuildBronzeCleanFooterCorner(winLeft, footerMid, footerBl, widthLogical: 44, heightLogical: 36);
        var footerCleanBr = FlipX(footerCleanBl);

        var slimMid = BuildBronzeSlimBottomMid(f961, widthLogical: 128, heightLogical: 14);
        var slimBl = BuildBronzeSlimBottomCorner(f961, slimMid, widthLogical: 26, heightLogical: 14);
        var slimBr = FlipX(slimBl);

        // Seamless dark oiled pebble-leather interior extracted directly from Prguse#961's clean mid-region
        // (avoids Prguse#950's horizontal divider line at y=295 that previously tiled across backgrounds)
        var bgRaw = CropLogical(f961, 108, 136, 152, 152);
        var winBg = MakeSeamless2D(bgRaw, targetLogicalW: 128, targetLogicalH: 128, overlapLogical: 24);

        // Authentic plum-blossom / dark floral watermark decals extracted directly from Prguse#961
        var wmTopRaw = CropLogical(f961, 14, 36, 268, 152);
        var wmTop = ExtractWatermark(wmTopRaw, bgR: 11, bgG: 11, bgB: 14, boost: 1.55f, featherLogical: 22);
        var wmBotRaw = CropLogical(f961, 14, 276, 268, 148);
        var wmBot = ExtractWatermark(wmBotRaw, bgR: 10, bgG: 11, bgB: 14, boost: 1.55f, featherLogical: 22);

        parts.Add(new PartSpec($"{T}/win_tl", winTl));
        parts.Add(new PartSpec($"{T}/win_tr", winTr));
        parts.Add(new PartSpec($"{T}/win_top", winTop));
        parts.Add(new PartSpec($"{T}/win_left", winLeft));
        parts.Add(new PartSpec($"{T}/win_right", winRight));
        parts.Add(new PartSpec($"{T}/win_footer_bl", footerBl));
        parts.Add(new PartSpec($"{T}/win_footer_br", footerBr));
        parts.Add(new PartSpec($"{T}/win_footer_clean_bl", footerCleanBl));
        parts.Add(new PartSpec($"{T}/win_footer_clean_br", footerCleanBr));
        parts.Add(new PartSpec($"{T}/win_footer_mid", footerMid));
        parts.Add(new PartSpec($"{T}/win_slim_bl", slimBl));
        parts.Add(new PartSpec($"{T}/win_slim_br", slimBr));
        parts.Add(new PartSpec($"{T}/win_slim_mid", slimMid));
        parts.Add(new PartSpec($"{T}/win_bg", winBg));
        parts.Add(new PartSpec($"{T}/win_watermark_top", wmTop));
        parts.Add(new PartSpec($"{T}/win_watermark_bot", wmBot));

        // --- Structural Chrome: Inset Box, Tooltip Frame, Dividers, Section Bar, Input ---
        var inset = BuildRecessedNineSlice(
            widthLogical: 32, heightLogical: 32,
            outerRim: (122, 102, 66, 255),
            outerGlow: (76, 62, 38, 255),
            innerShadow: (4, 3, 4, 255),
            fillBase: winBg, fillAlpha: 235);
        parts.Add(new PartSpec($"{T}/inset", inset, 6, 6, 6, 6));

        var tooltip = BuildTooltipNineSlice(
            widthLogical: 32, heightLogical: 32,
            outerEdge: (18, 13, 6, 245),
            goldRim: (218, 190, 128, 255),
            innerRim: (92, 74, 44, 255),
            fillBase: winBg, fillAlpha: 236);
        parts.Add(new PartSpec($"{T}/tooltip", tooltip, 8, 8, 8, 8));

        var divH = BuildDividerFromFrame(f950, srcYLogical: 295, srcHLogical: 6, widthLogical: 96, capLogical: 12);
        var divV = Rotate90(divH);
        parts.Add(new PartSpec($"{T}/divider_h", divH, 12, 12, 0, 0));
        parts.Add(new PartSpec($"{T}/divider_v", divV, 0, 0, 12, 12));

        var secBar = BuildSectionBar(winTop, srcYStart: 6, srcH: 20, widthLogical: 96, heightLogical: 22,
            topLine: (178, 150, 100), botLine: (116, 94, 58), sideCap: (210, 182, 124));
        parts.Add(new PartSpec($"{T}/section_bar", secBar, 12, 12, 0, 0));

        var inputNormal = BuildRecessedNineSlice(
            widthLogical: 32, heightLogical: 22,
            outerRim: (132, 110, 72, 255),
            outerGlow: (66, 54, 32, 255),
            innerShadow: (5, 4, 5, 255),
            fillBase: winBg, fillAlpha: 245);
        var inputFocus = BuildRecessedNineSlice(
            widthLogical: 32, heightLogical: 22,
            outerRim: (242, 210, 134, 255),
            outerGlow: (146, 114, 58, 255),
            innerShadow: (12, 9, 6, 255),
            fillBase: winBg, fillAlpha: 250);
        parts.Add(new PartSpec($"{T}/input_normal", inputNormal, 5, 5, 5, 5));
        parts.Add(new PartSpec($"{T}/input_focus", inputFocus, 5, 5, 5, 5));

        // --- Buttons (3-slice, ZERO baked text) ---
        var btnN = reader.ExtractFrame("Prguse2", 920);  // 100x22
        var btnH = reader.ExtractFrame("Prguse2", 921);  // 100x22
        var btnP = BuildPressedVariant(btnH);
        var btnD = DesaturateDim(btnN, 0.55f);
        var btnAccN = TintAccent(btnH, rMul: 1.28f, gMul: 0.56f, bMul: 0.48f, preserveGoldRim: true);
        var btnAccH = TintAccent(btnH, rMul: 1.48f, gMul: 0.68f, bMul: 0.56f, preserveGoldRim: true);
        var btnAccP = BuildPressedVariant(btnAccN);

        parts.Add(new PartSpec($"{T}/btn_normal", btnN, 14, 14, 0, 0));
        parts.Add(new PartSpec($"{T}/btn_hover", btnH, 14, 14, 0, 0));
        parts.Add(new PartSpec($"{T}/btn_pressed", btnP, 14, 14, 0, 0));
        parts.Add(new PartSpec($"{T}/btn_disabled", btnD, 14, 14, 0, 0));
        parts.Add(new PartSpec($"{T}/btn_accent_normal", btnAccN, 14, 14, 0, 0));
        parts.Add(new PartSpec($"{T}/btn_accent_hover", btnAccH, 14, 14, 0, 0));
        parts.Add(new PartSpec($"{T}/btn_accent_pressed", btnAccP, 14, 14, 0, 0));

        // Hero ornate crest button (Title#841/842/843 — 252x33, diamond gold caps)
        parts.Add(new PartSpec($"{T}/btn_hero_normal", reader.ExtractFrame("Title", 841), 28, 28, 0, 0));
        parts.Add(new PartSpec($"{T}/btn_hero_hover", reader.ExtractFrame("Title", 842), 28, 28, 0, 0));
        parts.Add(new PartSpec($"{T}/btn_hero_pressed", reader.ExtractFrame("Title", 843), 28, 28, 0, 0));

        // Slim compact button (Prguse2#434 — 120x17)
        var slimN = reader.ExtractFrame("Prguse2", 434);
        var slimH = ScaleTone(slimN, 1.28f, 1.24f, 1.15f, 8, 6, 2);
        var slimP = BuildPressedVariant(slimN);
        parts.Add(new PartSpec($"{T}/btn_slim_normal", slimN, 10, 10, 0, 0));
        parts.Add(new PartSpec($"{T}/btn_slim_hover", slimH, 10, 10, 0, 0));
        parts.Add(new PartSpec($"{T}/btn_slim_pressed", slimP, 10, 10, 0, 0));

        // Tabs (3-slice: clean matched Prguse2#920/#921 bevels — zero L-connector artifact from #922)
        var tabOff = ScaleTone(btnN, 0.86f, 0.86f, 0.88f);
        var tabHov = ScaleTone(btnN, 1.12f, 1.10f, 1.06f, 4, 3, 1);
        parts.Add(new PartSpec($"{T}/tab_inactive", tabOff, 14, 14, 0, 0));
        parts.Add(new PartSpec($"{T}/tab_hover", tabHov, 14, 14, 0, 0));
        parts.Add(new PartSpec($"{T}/tab_active", btnH, 14, 14, 0, 0));

        // --- Authentic Mir2 Interactive Glyphs & HUD Vitals ---
        parts.Add(new PartSpec($"{T}/close_normal", reader.ExtractFrame("Prguse2", 360)));
        parts.Add(new PartSpec($"{T}/close_hover", reader.ExtractFrame("Prguse2", 361)));
        parts.Add(new PartSpec($"{T}/close_pressed", reader.ExtractFrame("Prguse2", 362)));

        parts.Add(new PartSpec($"{T}/sb_up_normal", reader.ExtractFrame("Prguse2", 197)));
        parts.Add(new PartSpec($"{T}/sb_up_hover", reader.ExtractFrame("Prguse2", 198)));
        parts.Add(new PartSpec($"{T}/sb_up_pressed", reader.ExtractFrame("Prguse2", 199)));
        parts.Add(new PartSpec($"{T}/sb_down_normal", reader.ExtractFrame("Prguse2", 207)));
        parts.Add(new PartSpec($"{T}/sb_down_hover", reader.ExtractFrame("Prguse2", 208)));
        parts.Add(new PartSpec($"{T}/sb_down_pressed", reader.ExtractFrame("Prguse2", 209)));
        parts.Add(new PartSpec($"{T}/sb_thumb", reader.ExtractFrame("Prguse2", 205), 0, 0, 4, 4));
        parts.Add(new PartSpec($"{T}/sb_track", BuildScrollTrack(12, 32), 0, 0, 4, 4));

        var chkOff = BuildCheckboxOff(reader.ExtractFrame("Prguse", 2086));
        var chkOn = BuildCheckboxOn(chkOff, reader.ExtractFrame("Prguse", 2087));
        parts.Add(new PartSpec($"{T}/chk_off", chkOff));
        parts.Add(new PartSpec($"{T}/chk_on", chkOn));

        parts.Add(new PartSpec($"{T}/slot_bg", BuildSymmetricItemSlotBg(CropLogical(f196, 9, 37, 38, 34)), 4, 4, 4, 4));
        parts.Add(new PartSpec($"{T}/slot_hover", reader.ExtractFrame("Prguse", 1121), 4, 4, 4, 4));
        parts.Add(new PartSpec($"{T}/slot_selected", BuildSlotSelectedOverlay(38, 34), 4, 4, 4, 4));

        // Progress bar frame (Prguse2#423 cleaned to dark recessed empty track) + cylindrical glass fills
        var barFrame = BuildCleanBarFrame(reader.ExtractFrame("Prguse2", 423));
        parts.Add(new PartSpec($"{T}/bar_frame", barFrame, 10, 10, 0, 0));
        parts.Add(new PartSpec($"{T}/bar_slim_frame", BuildSlimBarFrame(48, 10), 4, 4, 0, 0));
        parts.Add(new PartSpec($"{T}/bar_fill_hp", BuildMirGlossBarFill(32, 15, (208, 36, 32), (104, 12, 12), (255, 134, 118))));
        parts.Add(new PartSpec($"{T}/bar_fill_mp", BuildMirGlossBarFill(32, 15, (38, 114, 218), (16, 48, 122), (138, 206, 255))));
        parts.Add(new PartSpec($"{T}/bar_fill_xp", BuildMirGlossBarFill(32, 15, (48, 168, 76), (16, 78, 32), (146, 240, 154))));
        parts.Add(new PartSpec($"{T}/bar_fill_gold", BuildMirGlossBarFill(32, 15, (218, 166, 52), (112, 74, 18), (255, 232, 146))));

        // Classic Mir2 Dragon-Crest HP/MP Crystal Orb (Prguse#1 foreground bezel + Prguse#4/#6 spheres)
        parts.Add(new PartSpec($"{T}/orb_back", BuildDragonOrbBack(104, 124)));
        parts.Add(new PartSpec($"{T}/orb_frame", ExtractDragonOrbFrame(hud1)));
        parts.Add(new PartSpec($"{T}/orb_hpmp", BuildCircularOrbSphere(reader.ExtractFrame("Prguse", 4), 82)));
        parts.Add(new PartSpec($"{T}/orb_hp_only", BuildCircularOrbSphere(reader.ExtractFrame("Prguse", 6), 82)));

        // Authentic Mir2 HUD Action Micro-Icons (Prguse#1900-1914), Circular Medallions (#826-828, #1960-1962) & Stat Badges
        parts.Add(new PartSpec($"{T}/hud_btn_char_normal", reader.ExtractFrame("Prguse", 1900)));
        parts.Add(new PartSpec($"{T}/hud_btn_char_hover", reader.ExtractFrame("Prguse", 1901)));
        parts.Add(new PartSpec($"{T}/hud_btn_char_pressed", reader.ExtractFrame("Prguse", 1902)));
        parts.Add(new PartSpec($"{T}/hud_btn_bag_normal", reader.ExtractFrame("Prguse", 1903)));
        parts.Add(new PartSpec($"{T}/hud_btn_bag_hover", reader.ExtractFrame("Prguse", 1904)));
        parts.Add(new PartSpec($"{T}/hud_btn_bag_pressed", reader.ExtractFrame("Prguse", 1905)));
        parts.Add(new PartSpec($"{T}/hud_btn_skill_normal", reader.ExtractFrame("Prguse", 1906)));
        parts.Add(new PartSpec($"{T}/hud_btn_skill_hover", reader.ExtractFrame("Prguse", 1907)));
        parts.Add(new PartSpec($"{T}/hud_btn_skill_pressed", reader.ExtractFrame("Prguse", 1908)));
        parts.Add(new PartSpec($"{T}/hud_btn_quest_normal", reader.ExtractFrame("Prguse", 1909)));
        parts.Add(new PartSpec($"{T}/hud_btn_quest_hover", reader.ExtractFrame("Prguse", 1910)));
        parts.Add(new PartSpec($"{T}/hud_btn_quest_pressed", reader.ExtractFrame("Prguse", 1911)));
        parts.Add(new PartSpec($"{T}/hud_btn_opt_normal", reader.ExtractFrame("Prguse", 1912)));
        parts.Add(new PartSpec($"{T}/hud_btn_opt_hover", reader.ExtractFrame("Prguse", 1913)));
        parts.Add(new PartSpec($"{T}/hud_btn_opt_pressed", reader.ExtractFrame("Prguse", 1914)));

        parts.Add(new PartSpec($"{T}/hud_med_shop_normal", ApplyCircularMask(reader.ExtractFrame("Prguse", 826))));
        parts.Add(new PartSpec($"{T}/hud_med_shop_hover", ApplyCircularMask(reader.ExtractFrame("Prguse", 827))));
        parts.Add(new PartSpec($"{T}/hud_med_shop_pressed", ApplyCircularMask(reader.ExtractFrame("Prguse", 828))));
        parts.Add(new PartSpec($"{T}/hud_med_menu_normal", ApplyCircularMask(reader.ExtractFrame("Prguse", 1960))));
        parts.Add(new PartSpec($"{T}/hud_med_menu_hover", ApplyCircularMask(reader.ExtractFrame("Prguse", 1961))));
        parts.Add(new PartSpec($"{T}/hud_med_menu_pressed", ApplyCircularMask(reader.ExtractFrame("Prguse", 1962))));

        var icoWeight = ApplyCircularMask(CropLogical(hud1, 900, 99, 18, 18));
        var icoGold = ApplyCircularMask(CropLogical(hud1, 900, 117, 18, 18));
        var icoCredit = BuildCreditIcon(icoWeight, f749);
        parts.Add(new PartSpec($"{T}/ico_weight", icoWeight));
        parts.Add(new PartSpec($"{T}/ico_gold", icoGold));
        parts.Add(new PartSpec($"{T}/ico_credit", icoCredit));

        // Authentic Mir2 Class Emblems (Prguse#100-104) & Character Paperdoll Base Bodies (Prguse#340-341)
        parts.Add(new PartSpec($"{T}/cls_warrior", reader.ExtractFrame("Prguse", 100)));
        parts.Add(new PartSpec($"{T}/cls_wizard", reader.ExtractFrame("Prguse", 101)));
        parts.Add(new PartSpec($"{T}/cls_taoist", reader.ExtractFrame("Prguse", 102)));
        parts.Add(new PartSpec($"{T}/cls_assassin", reader.ExtractFrame("Prguse", 103)));
        parts.Add(new PartSpec($"{T}/cls_archer", reader.ExtractFrame("Prguse", 104)));
        parts.Add(new PartSpec($"{T}/paperdoll_male", ExtractPaperdollBody(reader.ExtractFrame("Prguse", 340))));
        parts.Add(new PartSpec($"{T}/paperdoll_female", ExtractPaperdollBody(reader.ExtractFrame("Prguse", 341))));

        manifest.Themes[T] = new UiKitThemeMetrics
        {
            Name = "OrnateBronze",
            HeaderHeight = 34,
            FooterHeight = 36,
            SlimBottomHeight = 14,
            SideBorderWidth = 10,
            HeaderCornerWidth = 32,
            FooterCornerWidth = 44,
            SlimCornerWidth = 26,
            ButtonHeight = 22,
            ButtonCapWidth = 14,
            HeroButtonHeight = 33,
            HeroButtonCapWidth = 28,
            SlimButtonHeight = 17,
            SlimButtonCapWidth = 10,
            TabHeight = 22,
            TabCapWidth = 12,
            InsetMargin = 6,
            TooltipMargin = 8,
            InputMargin = 5,
            DividerThickness = 6,
            DividerCap = 12,
            SectionBarHeight = 22,
            SectionBarCap = 12,
            SlotWidth = 38,
            SlotHeight = 34,
        };
    }

    // ------------------------------------------------------------------
    // Seamless & Composite Builders
    // ------------------------------------------------------------------

    /// <summary>
    /// Builds the smoked-obsidian empty crystal sphere backdrop (<c>104x124</c>) sitting behind
    /// the liquid fill inside <see cref="MirVitalOrb"/> so drained HP/MP reads as dark glass.
    /// </summary>
    private static RgbaImage BuildDragonOrbBack(int widthLogical, int heightLogical)
    {
        int w = widthLogical * Scale, h = heightLogical * Scale;
        float cx = 52.0f * Scale;
        float cy = 71.0f * Scale;
        float r = 41.5f * Scale;
        float feather = 1.4f * Scale;
        byte[] dst = new byte[w * h * 4];

        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dx = x - cx, dy = y - cy;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist > r) continue;

            float nr = dist / r;
            float dome = 1f - nr * nr * 0.55f;
            float hx = (dx + r * 0.34f) / (r * 0.52f);
            float hy = (dy + r * 0.36f) / (r * 0.46f);
            float spec = MathF.Max(0f, 1f - (hx * hx + hy * hy));
            spec = spec * spec * 36f;

            float edgeA = dist > r - feather ? 1f - SmoothStep((dist - (r - feather)) / feather) : 1f;
            int off = (y * w + x) * 4;
            dst[off + 0] = ClampByte(15f * dome + spec);
            dst[off + 1] = ClampByte(16f * dome + spec);
            dst[off + 2] = ClampByte(22f * dome + spec * 1.15f);
            dst[off + 3] = ClampByte(244f * edgeA);
        }
        return new RgbaImage(w, h, dst);
    }

    /// <summary>
    /// Extracts the iconic fiery golden Dragon-Crest &amp; 3D sculpted gold orb bezel from
    /// <c>Prguse#1</c> (<c>104x124</c>, centered at <c>(52, 71)</c>) as a foreground overlay:
    /// preserves 100% of the dragon crown + mane (<c>y=0..36</c>) and dragon chin overlap, keeps
    /// the full 360° gleaming sculpted gold ring (<c>r=39.2..50.6</c>), strips the detached left
    /// HUD ribbon stub, and punches the circular glass window transparent so liquid shines through.
    /// </summary>
    private static RgbaImage ExtractDragonOrbFrame(RgbaImage hud1)
    {
        var raw = CropLogical(hud1, 0, 0, 104, 124);
        int w = raw.Width, h = raw.Height;
        // Source orb circle center in Prguse#1 is (50.5, 70.0); shift +1.5,+1.0 to center cleanly at (52, 71)
        const float shiftX = 1.5f * Scale;
        const float shiftY = 1.0f * Scale;
        float cx = 52.0f * Scale;
        float cy = 71.0f * Scale;
        float innerR = 39.4f * Scale;
        float innerFeather = 1.4f * Scale;
        float outerR = 50.6f * Scale;
        float outerFeather = 1.6f * Scale;

        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int srcX = (int)MathF.Round(x - shiftX);
                int srcY = (int)MathF.Round(y - shiftY);
                if (srcX < 0 || srcX >= w || srcY < 0 || srcY >= h)
                    continue;

                int sOff = (srcY * w + srcX) * 4;
                byte r = raw.Pixels[sOff + 0];
                byte g = raw.Pixels[sOff + 1];
                byte b = raw.Pixels[sOff + 2];
                byte a = raw.Pixels[sOff + 3];
                if (a <= 4) continue;

                float dx = x - cx;
                float dy = y - cy;
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                float srcLogX = srcX / (float)Scale;
                float srcLogY = srcY / (float)Scale;

                // Region 1: Fiery golden dragon head + mane crowning the top (src x=15..87, y=0..36)
                bool inDragonZone = srcLogY <= 36.5f && srcLogX >= 15.0f && srcLogX <= 87.0f;
                // Preserve the warm golden dragon chin even where it dips slightly into the top of the glass
                bool isDragonChin = inDragonZone && dist < innerR + innerFeather && (r - b) > 28 && r > 70;

                float alphaFactor = 0f;
                if (isDragonChin)
                {
                    alphaFactor = 1f;
                }
                else if (inDragonZone && dist >= innerR)
                {
                    // Dragon crown above/on the top arc of the ring (fade smoothly at left/right mane bounds)
                    float edgeX = MathF.Min(srcLogX - 15.0f, 87.0f - srcLogX);
                    float maneFade = edgeX < 2.5f ? SmoothStep(edgeX / 2.5f) : 1f;
                    // On the ring itself keep full alpha; above outerR keep full dragon flames
                    alphaFactor = dist <= outerR ? 1f : maneFade;
                }
                else if (dist >= innerR - innerFeather && dist <= outerR)
                {
                    // Region 2: Full 360° sculpted 3D gold bezel ring
                    float inA = dist < innerR ? SmoothStep((dist - (innerR - innerFeather)) / innerFeather) : 1f;
                    float outA = dist > outerR - outerFeather ? 1f - SmoothStep((dist - (outerR - outerFeather)) / outerFeather) : 1f;
                    alphaFactor = inA * outA;
                }

                if (alphaFactor <= 0.005f) continue;

                int off = (y * w + x) * 4;
                dst[off + 0] = r;
                dst[off + 1] = g;
                dst[off + 2] = b;
                dst[off + 3] = ClampByte(a * alphaFactor);
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage ApplyCircularMask(RgbaImage src)
    {
        int w = src.Width, h = src.Height;
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float r = MathF.Min(w, h) * 0.5f - 0.4f * Scale;
        float feather = 1.2f * Scale;
        byte[] dst = (byte[])src.Pixels.Clone();

        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dx = x - cx, dy = y - cy;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            int off = (y * w + x) * 4;
            if (dist > r)
            {
                dst[off] = 0; dst[off + 1] = 0; dst[off + 2] = 0; dst[off + 3] = 0;
            }
            else if (dist > r - feather)
            {
                float fade = 1f - SmoothStep((dist - (r - feather)) / feather);
                dst[off + 3] = ClampByte(dst[off + 3] * fade);
            }
        }
        return new RgbaImage(w, h, dst);
    }

    /// <summary>
    /// Resamples the authentic Mir2 HP/MP sphere (<c>Prguse#4</c> or <c>#6</c>, 104x80) into a
    /// true circular <paramref name="diameterLogical"/>×<paramref name="diameterLogical"/> orb
    /// with anti-aliased edge so it sits cleanly inside the circular <c>orb_frame</c> gold bezel.
    /// </summary>
    private static RgbaImage BuildCircularOrbSphere(RgbaImage src, int diameterLogical)
    {
        int w = diameterLogical * Scale;
        int h = diameterLogical * Scale;
        // Measure tight opaque bounding box in source so resampling fills the sphere edge-to-edge
        int minX = src.Width, maxX = 0, minY = src.Height, maxY = 0;
        for (int y = 0; y < src.Height; y++)
        for (int x = 0; x < src.Width; x++)
        {
            if (src.Pixels[(y * src.Width + x) * 4 + 3] > 20)
            {
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (maxX <= minX || maxY <= minY)
        {
            minX = 0; maxX = src.Width - 1; minY = 0; maxY = src.Height - 1;
        }

        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float radius = (w * 0.5f) - 0.6f * Scale;
        float feather = 1.4f * Scale;
        byte[] dst = new byte[w * h * 4];

        for (int y = 0; y < h; y++)
        {
            float v = y / (float)Math.Max(1, h - 1);
            float sy = minY + v * (maxY - minY);
            int y0 = Math.Clamp((int)MathF.Floor(sy), 0, src.Height - 1);
            int y1 = Math.Clamp(y0 + 1, 0, src.Height - 1);
            float fy = sy - y0;

            for (int x = 0; x < w; x++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist > radius) continue;

                float u = x / (float)Math.Max(1, w - 1);
                float sx = minX + u * (maxX - minX);
                int x0 = Math.Clamp((int)MathF.Floor(sx), 0, src.Width - 1);
                int x1 = Math.Clamp(x0 + 1, 0, src.Width - 1);
                float fx = sx - x0;

                int o00 = (y0 * src.Width + x0) * 4;
                int o10 = (y0 * src.Width + x1) * 4;
                int o01 = (y1 * src.Width + x0) * 4;
                int o11 = (y1 * src.Width + x1) * 4;

                float w00 = (1f - fx) * (1f - fy);
                float w10 = fx * (1f - fy);
                float w01 = (1f - fx) * fy;
                float w11 = fx * fy;

                float r = src.Pixels[o00 + 0] * w00 + src.Pixels[o10 + 0] * w10 + src.Pixels[o01 + 0] * w01 + src.Pixels[o11 + 0] * w11;
                float g = src.Pixels[o00 + 1] * w00 + src.Pixels[o10 + 1] * w10 + src.Pixels[o01 + 1] * w01 + src.Pixels[o11 + 1] * w11;
                float b = src.Pixels[o00 + 2] * w00 + src.Pixels[o10 + 2] * w10 + src.Pixels[o01 + 2] * w01 + src.Pixels[o11 + 2] * w11;
                float a = src.Pixels[o00 + 3] * w00 + src.Pixels[o10 + 3] * w10 + src.Pixels[o01 + 3] * w01 + src.Pixels[o11 + 3] * w11;

                // Subtle circular rim darken for spherical depth inside gold bezel
                float rimShade = 1f - SmoothStep((dist - radius * 0.78f) / (radius * 0.22f)) * 0.28f;
                float edgeAlpha = dist > radius - feather ? 1f - SmoothStep((dist - (radius - feather)) / feather) : 1f;

                int off = (y * w + x) * 4;
                dst[off + 0] = ClampByte(r * rimShade);
                dst[off + 1] = ClampByte(g * rimShade);
                dst[off + 2] = ClampByte(b * rimShade);
                dst[off + 3] = ClampByte(MathF.Min(255f, a * 1.15f) * edgeAlpha);
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage MakeSeamlessX(RgbaImage src, int targetLogicalW, int overlapLogical)
    {
        int outW = targetLogicalW * Scale;
        int ov = Math.Min(overlapLogical * Scale, Math.Min(outW / 2, src.Width - outW));
        int h = src.Height;
        byte[] dst = new byte[outW * h * 4];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < outW; x++)
            {
                int dstOff = (y * outW + x) * 4;
                int mainOff = (y * src.Width + x) * 4;
                if (ov > 0 && x < ov)
                {
                    float t = 0.5f - 0.5f * MathF.Cos(MathF.PI * x / ov);
                    int tailOff = (y * src.Width + (outW + x)) * 4;
                    dst[dstOff + 0] = LerpByte(src.Pixels[tailOff + 0], src.Pixels[mainOff + 0], t);
                    dst[dstOff + 1] = LerpByte(src.Pixels[tailOff + 1], src.Pixels[mainOff + 1], t);
                    dst[dstOff + 2] = LerpByte(src.Pixels[tailOff + 2], src.Pixels[mainOff + 2], t);
                    dst[dstOff + 3] = LerpByte(src.Pixels[tailOff + 3], src.Pixels[mainOff + 3], t);
                }
                else
                {
                    dst[dstOff + 0] = src.Pixels[mainOff + 0];
                    dst[dstOff + 1] = src.Pixels[mainOff + 1];
                    dst[dstOff + 2] = src.Pixels[mainOff + 2];
                    dst[dstOff + 3] = src.Pixels[mainOff + 3];
                }
            }
        }
        return new RgbaImage(outW, h, dst);
    }

    private static RgbaImage MakeSeamlessY(RgbaImage src, int targetLogicalH, int overlapLogical)
    {
        int outH = targetLogicalH * Scale;
        int ov = Math.Min(overlapLogical * Scale, Math.Min(outH / 2, src.Height - outH));
        int w = src.Width;
        byte[] dst = new byte[w * outH * 4];

        for (int y = 0; y < outH; y++)
        {
            bool blend = ov > 0 && y < ov;
            float t = blend ? 0.5f - 0.5f * MathF.Cos(MathF.PI * y / ov) : 1f;
            for (int x = 0; x < w; x++)
            {
                int dstOff = (y * w + x) * 4;
                int mainOff = (y * w + x) * 4;
                if (blend)
                {
                    int tailOff = ((outH + y) * w + x) * 4;
                    dst[dstOff + 0] = LerpByte(src.Pixels[tailOff + 0], src.Pixels[mainOff + 0], t);
                    dst[dstOff + 1] = LerpByte(src.Pixels[tailOff + 1], src.Pixels[mainOff + 1], t);
                    dst[dstOff + 2] = LerpByte(src.Pixels[tailOff + 2], src.Pixels[mainOff + 2], t);
                    dst[dstOff + 3] = LerpByte(src.Pixels[tailOff + 3], src.Pixels[mainOff + 3], t);
                }
                else
                {
                    dst[dstOff + 0] = src.Pixels[mainOff + 0];
                    dst[dstOff + 1] = src.Pixels[mainOff + 1];
                    dst[dstOff + 2] = src.Pixels[mainOff + 2];
                    dst[dstOff + 3] = src.Pixels[mainOff + 3];
                }
            }
        }
        return new RgbaImage(w, outH, dst);
    }

    private static RgbaImage MakeSeamless2D(RgbaImage src, int targetLogicalW, int targetLogicalH, int overlapLogical) =>
        MakeSeamlessY(MakeSeamlessX(src, targetLogicalW, overlapLogical), targetLogicalH, overlapLogical);

    private static void AlignEdgeToColumn(RgbaImage strip, RgbaImage corner, int blendLogicalW)
    {
        int bw = Math.Min(blendLogicalW * Scale, corner.Width / 3);
        int h = Math.Min(strip.Height, corner.Height);
        for (int y = 0; y < h; y++)
        {
            int stripEdge = (y * strip.Width + 0) * 4;
            int cornerEdge = (y * corner.Width + (corner.Width - 1)) * 4;
            int dr = strip.Pixels[stripEdge + 0] - corner.Pixels[cornerEdge + 0];
            int dg = strip.Pixels[stripEdge + 1] - corner.Pixels[cornerEdge + 1];
            int db = strip.Pixels[stripEdge + 2] - corner.Pixels[cornerEdge + 2];

            for (int k = 0; k < bw; k++)
            {
                int cx = corner.Width - bw + k;
                float u = (float)(k + 1) / bw;
                float w = u * u * (3f - 2f * u);
                int off = (y * corner.Width + cx) * 4;
                corner.Pixels[off + 0] = ClampByte(corner.Pixels[off + 0] + dr * w);
                corner.Pixels[off + 1] = ClampByte(corner.Pixels[off + 1] + dg * w);
                corner.Pixels[off + 2] = ClampByte(corner.Pixels[off + 2] + db * w);
            }
        }
    }

    private static RgbaImage ExtractWatermark(RgbaImage src, int bgR, int bgG, int bgB, float boost, int featherLogical)
    {
        int w = src.Width, h = src.Height;
        int f = featherLogical * Scale;
        byte[] dst = new byte[w * h * 4];

        for (int y = 0; y < h; y++)
        {
            float fy = Math.Min(Math.Min(y, h - 1 - y) / (float)Math.Max(1, f), 1f);
            fy = fy * fy * (3f - 2f * fy);
            for (int x = 0; x < w; x++)
            {
                float fx = Math.Min(Math.Min(x, w - 1 - x) / (float)Math.Max(1, f), 1f);
                fx = fx * fx * (3f - 2f * fx);
                float mask = fx * fy;

                int off = (y * w + x) * 4;
                int dr = Math.Max(0, src.Pixels[off + 0] - bgR);
                int dg = Math.Max(0, src.Pixels[off + 1] - bgG);
                int db = Math.Max(0, src.Pixels[off + 2] - bgB);
                int peak = Math.Max(dr, Math.Max(dg, db));

                if (peak <= 3 || mask <= 0.001f)
                    continue;

                float strength = Math.Clamp((peak - 3f) / 30f, 0f, 1f) * mask;
                byte a = ClampByte(strength * 210f);
                if (a <= 2) continue;

                dst[off + 0] = ClampByte(Math.Min(255f, (bgR + dr * boost) * 1.45f));
                dst[off + 1] = ClampByte(Math.Min(255f, (bgG + dg * boost) * 1.40f));
                dst[off + 2] = ClampByte(Math.Min(255f, (bgB + db * boost) * 1.35f));
                dst[off + 3] = a;
            }
        }
        return new RgbaImage(w, h, dst);
    }

    /// <summary>
    /// Builds a clean 44×36 heavy jade footer bottom-left corner without the diagonal golden
    /// corner filigree triangle: keeps the authentic vertical bronze/gold left rail, top
    /// horizontal divider molding, seamless mottled jade body, and a crisp 45° miter joining
    /// the left and bottom outer gold bevels.
    /// </summary>
    private static RgbaImage BuildBronzeCleanFooterCorner(RgbaImage winLeft, RgbaImage footerMid, RgbaImage footerBl, int widthLogical, int heightLogical)
    {
        int w = widthLogical * Scale;
        int h = heightLogical * Scale;
        byte[] dst = new byte[w * h * 4];

        // Fill base from footerMid aligned so right edge (x = w - 1) joins footerMid[0] seamlessly
        int xShift = ((footerMid.Width - w) % footerMid.Width + footerMid.Width) % footerMid.Width;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                CopyPixel(footerMid.Pixels, footerMid.Width, (xShift + x) % footerMid.Width, y, dst, w, x, y);

        int railW = 7 * Scale;      // logical x=0..6 (outer bronze + gold ridge + dark groove)
        int miterH = 6 * Scale;     // logical y=30..35 (bottom gold bevel)
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < railW; x++)
            {
                bool useLeft = y < h - miterH || x < (h - 1 - y);
                if (useLeft)
                    CopyPixel(winLeft.Pixels, winLeft.Width, x, y % winLeft.Height, dst, w, x, y);
            }
        }

        // Preserve the clean 90° L-join of the subtle inner hairline (x=7 logical, y=0..1 logical)
        for (int y = 0; y < 2 * Scale; y++)
            for (int x = 7 * Scale; x < 8 * Scale; x++)
                CopyPixel(winLeft.Pixels, winLeft.Width, x, y % winLeft.Height, dst, w, x, y);

        // Match outer bottom-left 1px corner bevel alpha from footerBl
        for (int y = h - Scale; y < h; y++)
        {
            for (int x = 0; x < Scale; x++)
            {
                int off = (y * w + x) * 4;
                dst[off + 3] = footerBl.Pixels[off + 3];
            }
        }

        return new RgbaImage(w, h, dst);
    }

    /// <summary>
    /// Builds a matching 18×18 circular bronze-rimmed Yuanbao / Credit medallion (<c>ico_credit</c>)
    /// by mounting the authentic glowing sapphire crystal cluster from <c>Title#749</c> (GameShop
    /// Credits readout) inside the circular bronze bezel of <c>ico_weight</c> (<c>Prguse#1</c>).
    /// </summary>
    private static RgbaImage BuildCreditIcon(RgbaImage baseMedallion, RgbaImage f749)
    {
        int w = baseMedallion.Width;
        int h = baseMedallion.Height;
        byte[] dst = (byte[])baseMedallion.Pixels.Clone();

        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float wellR = 6.2f * Scale;
        float feather = 0.8f * Scale;

        // 1. Replace inner circular well with smoked deep-sapphire velvet backdrop inside the bronze bezel
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dx = x - cx, dy = y - cy;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist >= wellR) continue;

            float nr = dist / wellR;
            float dome = 1f - nr * nr * 0.55f;
            float t = dist > wellR - feather ? 1f - SmoothStep((dist - (wellR - feather)) / feather) : 1f;

            byte wellRCol = ClampByte(10f + 12f * dome);
            byte wellGCol = ClampByte(20f + 22f * dome);
            byte wellBCol = ClampByte(38f + 38f * dome);

            int off = (y * w + x) * 4;
            dst[off + 0] = LerpByte(dst[off + 0], wellRCol, t);
            dst[off + 1] = LerpByte(dst[off + 1], wellGCol, t);
            dst[off + 2] = LerpByte(dst[off + 2], wellBCol, t);
        }

        // 2. Extract authentic sapphire crystal cluster from Title#749 (logical 104..120, 452..462)
        var rawGem = CropLogical(f749, 104, 452, 16, 10);
        int minX = rawGem.Width, maxX = -1, minY = rawGem.Height, maxY = -1;
        for (int y = 0; y < rawGem.Height; y++)
        for (int x = 0; x < rawGem.Width; x++)
        {
            int o = (y * rawGem.Width + x) * 4;
            int r = rawGem.Pixels[o], g = rawGem.Pixels[o + 1], b = rawGem.Pixels[o + 2];
            if (b > 50 && b > r + 10)
            {
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (maxX <= minX || maxY <= minY)
        {
            minX = 0; maxX = rawGem.Width - 1; minY = 0; maxY = rawGem.Height - 1;
        }

        // Fit centered inside the 24x24px circular well (target ~21x14px preserving aspect ratio)
        float srcW = maxX - minX + 1;
        float srcH = maxY - minY + 1;
        float fitScale = MathF.Min((10.5f * Scale) / srcW, (7.4f * Scale) / srcH);
        float dstW = srcW * fitScale;
        float dstH = srcH * fitScale;
        float left = cx - dstW * 0.5f;
        float top = cy - dstH * 0.5f;

        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float dx = x - cx, dy = y - cy;
            if (MathF.Sqrt(dx * dx + dy * dy) > wellR - 0.5f * Scale) continue;

            float u = (x - left) / dstW;
            float v = (y - top) / dstH;
            if (u < 0f || u > 1f || v < 0f || v > 1f) continue;

            float sx = minX + u * (srcW - 1f);
            float sy = minY + v * (srcH - 1f);
            int x0 = Math.Clamp((int)MathF.Floor(sx), 0, rawGem.Width - 1);
            int y0 = Math.Clamp((int)MathF.Floor(sy), 0, rawGem.Height - 1);
            int x1 = Math.Clamp(x0 + 1, 0, rawGem.Width - 1);
            int y1 = Math.Clamp(y0 + 1, 0, rawGem.Height - 1);
            float fx = sx - x0, fy = sy - y0;

            int o00 = (y0 * rawGem.Width + x0) * 4;
            int o10 = (y0 * rawGem.Width + x1) * 4;
            int o01 = (y1 * rawGem.Width + x0) * 4;
            int o11 = (y1 * rawGem.Width + x1) * 4;
            float w00 = (1f - fx) * (1f - fy), w10 = fx * (1f - fy), w01 = (1f - fx) * fy, w11 = fx * fy;

            float r = rawGem.Pixels[o00 + 0] * w00 + rawGem.Pixels[o10 + 0] * w10 + rawGem.Pixels[o01 + 0] * w01 + rawGem.Pixels[o11 + 0] * w11;
            float g = rawGem.Pixels[o00 + 1] * w00 + rawGem.Pixels[o10 + 1] * w10 + rawGem.Pixels[o01 + 1] * w01 + rawGem.Pixels[o11 + 1] * w11;
            float b = rawGem.Pixels[o00 + 2] * w00 + rawGem.Pixels[o10 + 2] * w10 + rawGem.Pixels[o01 + 2] * w01 + rawGem.Pixels[o11 + 2] * w11;

            float chroma = MathF.Max(b - 18f, g - 18f);
            float alpha = SmoothStep((chroma - 16f) / 38f);
            if (alpha <= 0.01f) continue;

            // Gentle crisp specular lift so sapphire/cyan crystal facets gleam cleanly at 18-22px
            byte gr = ClampByte(r * 1.10f + 8f);
            byte gg = ClampByte(g * 1.18f + 16f);
            byte gb = ClampByte(b * 1.24f + 22f);

            int off = (y * w + x) * 4;
            dst[off + 0] = LerpByte(dst[off + 0], gr, alpha);
            dst[off + 1] = LerpByte(dst[off + 1], gg, alpha);
            dst[off + 2] = LerpByte(dst[off + 2], gb, alpha);
        }

        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildBronzeSlimBottomMid(RgbaImage f961, int widthLogical, int heightLogical)
    {
        int w = widthLogical * Scale;
        int h = heightLogical * Scale;
        var topHairline = MakeSeamlessX(CropLogical(f961, 48, 430, 176, 4), widthLogical, 48);
        var botBevel = MakeSeamlessX(CropLogical(f961, 48, 460, 176, 6), widthLogical, 48);
        var bronzeBand = MakeSeamlessX(CropLogical(f961, 48, 8, 176, 4), widthLogical, 48);

        byte[] dst = new byte[w * h * 4];
        BlitInto(dst, w, h, topHairline, 0, 0);
        BlitInto(dst, w, h, bronzeBand, 0, 4 * Scale);
        BlitInto(dst, w, h, botBevel, 0, 8 * Scale);
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildBronzeSlimBottomCorner(RgbaImage f961, RgbaImage slimMid, int widthLogical, int heightLogical)
    {
        int w = widthLogical * Scale;
        int h = heightLogical * Scale;
        byte[] dst = new byte[w * h * 4];

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                CopyPixel(slimMid.Pixels, slimMid.Width, x % slimMid.Width, y, dst, w, x, y);

        var leftRail = CropLogical(f961, 0, 200, 10, heightLogical);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < leftRail.Width; x++)
                if (x < (h - 1 - y) || y < 8 * Scale)
                    CopyPixel(leftRail.Pixels, leftRail.Width, x, y % leftRail.Height, dst, w, x, y);

        var blTip = CropLogical(f961, 0, 452, widthLogical, heightLogical);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int off = (y * w + x) * 4;
                int r = blTip.Pixels[off], g = blTip.Pixels[off + 1], b = blTip.Pixels[off + 2];
                bool isOuterBevel = y >= 9 * Scale || x <= 5 * Scale;
                bool isWarmGoldFiligree = (r > 152 && g > 125 && r - b > 38 && r > g + 6);
                if (isOuterBevel || isWarmGoldFiligree)
                {
                    dst[off + 0] = (byte)r;
                    dst[off + 1] = (byte)g;
                    dst[off + 2] = (byte)b;
                    dst[off + 3] = blTip.Pixels[off + 3];
                }
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildDividerFromFrame(RgbaImage f950, int srcYLogical, int srcHLogical, int widthLogical, int capLogical)
    {
        int w = widthLogical * Scale;
        int h = srcHLogical * Scale;
        int cap = capLogical * Scale;
        var raw = MakeSeamlessX(CropLogical(f950, 48, srcYLogical, 176, srcHLogical), widthLogical, 48);
        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float fade = 1f;
                if (x < cap) fade = (float)x / cap;
                else if (x >= w - cap) fade = (float)(w - 1 - x) / cap;
                fade = fade * fade * (3f - 2f * fade);
                int off = (y * w + x) * 4;
                dst[off + 0] = raw.Pixels[off + 0];
                dst[off + 1] = raw.Pixels[off + 1];
                dst[off + 2] = raw.Pixels[off + 2];
                dst[off + 3] = ClampByte(255f * fade);
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildSectionBar(RgbaImage headerStrip, int srcYStart, int srcH, int widthLogical, int heightLogical,
        (byte R, byte G, byte B) topLine, (byte R, byte G, byte B) botLine, (byte R, byte G, byte B) sideCap)
    {
        int w = widthLogical * Scale;
        int h = heightLogical * Scale;
        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int sy = Math.Clamp(srcYStart * Scale + (y * srcH * Scale) / h, 0, headerStrip.Height - 1);
            for (int x = 0; x < w; x++)
            {
                int sx = x % headerStrip.Width;
                int sOff = (sy * headerStrip.Width + sx) * 4;
                int dOff = (y * w + x) * 4;
                dst[dOff + 0] = ClampByte(headerStrip.Pixels[sOff + 0] * 0.92f);
                dst[dOff + 1] = ClampByte(headerStrip.Pixels[sOff + 1] * 0.92f);
                dst[dOff + 2] = ClampByte(headerStrip.Pixels[sOff + 2] * 0.92f);
                dst[dOff + 3] = 255;

                if (y < Scale)
                {
                    dst[dOff + 0] = topLine.R; dst[dOff + 1] = topLine.G; dst[dOff + 2] = topLine.B;
                }
                else if (y >= h - Scale)
                {
                    dst[dOff + 0] = botLine.R; dst[dOff + 1] = botLine.G; dst[dOff + 2] = botLine.B;
                }
                else if (x < Scale || x >= w - Scale)
                {
                    dst[dOff + 0] = sideCap.R; dst[dOff + 1] = sideCap.G; dst[dOff + 2] = sideCap.B;
                }
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildRecessedNineSlice(int widthLogical, int heightLogical,
        (byte R, byte G, byte B, byte A) outerRim,
        (byte R, byte G, byte B, byte A) outerGlow,
        (byte R, byte G, byte B, byte A) innerShadow,
        RgbaImage fillBase, byte fillAlpha)
    {
        int w = widthLogical * Scale;
        int h = heightLogical * Scale;
        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int d = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                int off = (y * w + x) * 4;
                if (d < Scale)
                {
                    dst[off] = outerRim.R; dst[off + 1] = outerRim.G; dst[off + 2] = outerRim.B; dst[off + 3] = outerRim.A;
                }
                else if (d < 2 * Scale)
                {
                    dst[off] = outerGlow.R; dst[off + 1] = outerGlow.G; dst[off + 2] = outerGlow.B; dst[off + 3] = outerGlow.A;
                }
                else if (d < 3 * Scale)
                {
                    dst[off] = innerShadow.R; dst[off + 1] = innerShadow.G; dst[off + 2] = innerShadow.B; dst[off + 3] = innerShadow.A;
                }
                else
                {
                    int bOff = ((y % fillBase.Height) * fillBase.Width + (x % fillBase.Width)) * 4;
                    float depth = d < 5 * Scale ? 0.68f : 0.80f;
                    dst[off + 0] = ClampByte(fillBase.Pixels[bOff + 0] * depth);
                    dst[off + 1] = ClampByte(fillBase.Pixels[bOff + 1] * depth);
                    dst[off + 2] = ClampByte(fillBase.Pixels[bOff + 2] * depth);
                    dst[off + 3] = fillAlpha;
                }
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildTooltipNineSlice(int widthLogical, int heightLogical,
        (byte R, byte G, byte B, byte A) outerEdge,
        (byte R, byte G, byte B, byte A) goldRim,
        (byte R, byte G, byte B, byte A) innerRim,
        RgbaImage fillBase, byte fillAlpha)
    {
        int w = widthLogical * Scale;
        int h = heightLogical * Scale;
        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int d = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                int off = (y * w + x) * 4;
                if (d < Scale)
                {
                    dst[off] = outerEdge.R; dst[off + 1] = outerEdge.G; dst[off + 2] = outerEdge.B; dst[off + 3] = outerEdge.A;
                }
                else if (d < 2 * Scale)
                {
                    dst[off] = goldRim.R; dst[off + 1] = goldRim.G; dst[off + 2] = goldRim.B; dst[off + 3] = goldRim.A;
                }
                else if (d < 3 * Scale)
                {
                    dst[off] = innerRim.R; dst[off + 1] = innerRim.G; dst[off + 2] = innerRim.B; dst[off + 3] = innerRim.A;
                }
                else
                {
                    int bOff = ((y % fillBase.Height) * fillBase.Width + (x % fillBase.Width)) * 4;
                    dst[off + 0] = ClampByte(fillBase.Pixels[bOff + 0] * 0.90f);
                    dst[off + 1] = ClampByte(fillBase.Pixels[bOff + 1] * 0.90f);
                    dst[off + 2] = ClampByte(fillBase.Pixels[bOff + 2] * 0.90f);
                    dst[off + 3] = fillAlpha;
                }
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildScrollTrack(int widthLogical, int heightLogical)
    {
        int w = widthLogical * Scale, h = heightLogical * Scale;
        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int off = (y * w + x) * 4;
                bool border = x < Scale || x >= w - Scale || y < Scale || y >= h - Scale;
                if (border)
                {
                    dst[off + 0] = 92; dst[off + 1] = 78; dst[off + 2] = 54; dst[off + 3] = 255;
                }
                else
                {
                    dst[off + 0] = 10; dst[off + 1] = 9; dst[off + 2] = 10; dst[off + 3] = 230;
                }
            }
        }
        return new RgbaImage(w, h, dst);
    }

    /// <summary>
    /// Extracts the clean square bronze checkbox frame from <c>Prguse#2086</c> (trimming the
    /// trailing transparent columns and expanding the dark center well by 1 logical pixel to
    /// an exact <c>28x28</c> physical / <c>14x14</c> logical square with crisp 4-sided rims).
    /// </summary>
    private static RgbaImage BuildCheckboxOff(RgbaImage src)
    {
        const int targetLogical = 14;
        int w = targetLogical * Scale; // 28
        int h = targetLogical * Scale; // 28
        int boxW = Math.Min(26, src.Width);
        int boxH = Math.Min(26, src.Height);
        byte[] dst = new byte[w * h * 4];

        for (int y = 0; y < h; y++)
        {
            int sy = y < 13 ? y : (y >= h - 13 ? boxH - (h - y) : 12);
            sy = Math.Clamp(sy, 0, src.Height - 1);
            for (int x = 0; x < w; x++)
            {
                int sx = x < 13 ? x : (x >= w - 13 ? boxW - (w - x) : 12);
                sx = Math.Clamp(sx, 0, src.Width - 1);

                int sOff = (sy * src.Width + sx) * 4;
                int dOff = (y * w + x) * 4;
                byte r = src.Pixels[sOff + 0];
                byte g = src.Pixels[sOff + 1];
                byte b = src.Pixels[sOff + 2];
                byte a = src.Pixels[sOff + 3];

                // Restore crisp full opacity along the right rim (Prguse#2086's x=25 had soft alpha from upscaling)
                bool isOuterCorner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                if (!isOuterCorner && x >= w - Scale)
                {
                    int mirrorOff = (sy * src.Width + (w - 1 - x)) * 4;
                    a = Math.Max(a, src.Pixels[mirrorOff + 3]);
                }

                dst[dOff + 0] = r;
                dst[dOff + 1] = g;
                dst[dOff + 2] = b;
                dst[dOff + 3] = a;
            }
        }
        return new RgbaImage(w, h, dst);
    }

    /// <summary>
    /// Composites the authentic golden checkmark (<c>Prguse#2087</c>) centered over <paramref name="chkOff"/>
    /// so checked checkboxes always keep their bronze box frame.
    /// </summary>
    private static RgbaImage BuildCheckboxOn(RgbaImage chkOff, RgbaImage tickRaw)
    {
        int w = chkOff.Width, h = chkOff.Height;
        byte[] dst = (byte[])chkOff.Pixels.Clone();

        // Tight opaque bounds of the raw checkmark glyph
        int minX = tickRaw.Width, maxX = -1, minY = tickRaw.Height, maxY = -1;
        for (int y = 0; y < tickRaw.Height; y++)
        for (int x = 0; x < tickRaw.Width; x++)
        {
            if (tickRaw.Pixels[(y * tickRaw.Width + x) * 4 + 3] > 16)
            {
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (maxX <= minX || maxY <= minY)
            return new RgbaImage(w, h, dst);

        float srcW = maxX - minX + 1;
        float srcH = maxY - minY + 1;
        // Fit snugly inside the 22x22 inner well of the 28x28 bronze frame (2px rim preserved on all 4 sides)
        float maxFit = w - 6f;
        float fit = MathF.Min(maxFit / srcW, maxFit / srcH);
        float dstW = srcW * fit;
        float dstH = srcH * fit;
        float left = (w - dstW) * 0.5f;
        float top = (h - dstH) * 0.5f;

        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f - left) / dstW;
            float v = (y + 0.5f - top) / dstH;
            if (u < 0f || u > 1f || v < 0f || v > 1f) continue;

            float sx = minX + u * (srcW - 1f);
            float sy = minY + v * (srcH - 1f);
            int x0 = Math.Clamp((int)MathF.Floor(sx), 0, tickRaw.Width - 1);
            int y0 = Math.Clamp((int)MathF.Floor(sy), 0, tickRaw.Height - 1);
            int x1 = Math.Clamp(x0 + 1, 0, tickRaw.Width - 1);
            int y1 = Math.Clamp(y0 + 1, 0, tickRaw.Height - 1);
            float fx = sx - x0, fy = sy - y0;

            int o00 = (y0 * tickRaw.Width + x0) * 4;
            int o10 = (y0 * tickRaw.Width + x1) * 4;
            int o01 = (y1 * tickRaw.Width + x0) * 4;
            int o11 = (y1 * tickRaw.Width + x1) * 4;
            float w00 = (1f - fx) * (1f - fy), w10 = fx * (1f - fy), w01 = (1f - fx) * fy, w11 = fx * fy;

            float sr = tickRaw.Pixels[o00 + 0] * w00 + tickRaw.Pixels[o10 + 0] * w10 + tickRaw.Pixels[o01 + 0] * w01 + tickRaw.Pixels[o11 + 0] * w11;
            float sg = tickRaw.Pixels[o00 + 1] * w00 + tickRaw.Pixels[o10 + 1] * w10 + tickRaw.Pixels[o01 + 1] * w01 + tickRaw.Pixels[o11 + 1] * w11;
            float sb = tickRaw.Pixels[o00 + 2] * w00 + tickRaw.Pixels[o10 + 2] * w10 + tickRaw.Pixels[o01 + 2] * w01 + tickRaw.Pixels[o11 + 2] * w11;
            float sa = (tickRaw.Pixels[o00 + 3] * w00 + tickRaw.Pixels[o10 + 3] * w10 + tickRaw.Pixels[o01 + 3] * w01 + tickRaw.Pixels[o11 + 3] * w11) / 255f;
            if (sa <= 0.01f) continue;

            int dOff = (y * w + x) * 4;
            float da = dst[dOff + 3] / 255f;
            float outA = sa + da * (1f - sa);
            if (outA <= 0.001f) continue;

            dst[dOff + 0] = ClampByte((sr * sa + dst[dOff + 0] * da * (1f - sa)) / outA);
            dst[dOff + 1] = ClampByte((sg * sa + dst[dOff + 1] * da * (1f - sa)) / outA);
            dst[dOff + 2] = ClampByte((sb * sa + dst[dOff + 2] * da * (1f - sa)) / outA);
            dst[dOff + 3] = ClampByte(outA * 255f);
        }

        return new RgbaImage(w, h, dst);
    }

    /// <summary>
    /// Converts <c>Title#196</c>'s grid-shared slot cell (which only draws bottom/right gridlines)
    /// into a balanced 4-sided antique-gold bevelled item slot so both standalone slots and grids
    /// have complete, crisp borders on all four edges.
    /// </summary>
    private static RgbaImage BuildSymmetricItemSlotBg(RgbaImage cell)
    {
        int w = cell.Width, h = cell.Height;
        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int off = (y * w + x) * 4;
            bool outerTop = y < Scale;
            bool outerLeft = x < Scale;
            bool outerBot = y >= h - Scale;
            bool outerRight = x >= w - Scale;

            if (outerTop || outerLeft || outerBot || outerRight)
            {
                // Complete 4-sided antique bronze-gold 1px logical rim matching Mir2's palette
                bool lit = outerTop || outerLeft;
                dst[off + 0] = lit ? (byte)132 : (byte)108;
                dst[off + 1] = lit ? (byte)114 : (byte)92;
                dst[off + 2] = lit ? (byte)76  : (byte)62;
                dst[off + 3] = 255;
            }
            else if (x < 2 * Scale || y < 2 * Scale || x >= w - 2 * Scale || y >= h - 2 * Scale)
            {
                // Crisp 1px recessed inner shadow ring
                dst[off + 0] = 10; dst[off + 1] = 9; dst[off + 2] = 8; dst[off + 3] = 248;
            }
            else
            {
                // Preserve authentic dark oiled interior from Title#196
                int sx = Math.Clamp(x, 2 * Scale, w - 3 * Scale);
                int sy = Math.Clamp(y, 2 * Scale, h - 3 * Scale);
                int sOff = (sy * w + sx) * 4;
                dst[off + 0] = cell.Pixels[sOff + 0];
                dst[off + 1] = cell.Pixels[sOff + 1];
                dst[off + 2] = cell.Pixels[sOff + 2];
                dst[off + 3] = 242;
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage ExtractPaperdollBody(RgbaImage page340)
    {
        // Base character silhouette inside Prguse#340/#341 sits cleanly at (80, 70, 96x166),
        // completely free of surrounding baked equipment slots, matching StateItems offsets at origin+(88,160).
        var crop = CropLogical(page340, 80, 70, 96, 166);
        int w = crop.Width, h = crop.Height;
        int trimTop = 8 * Scale;
        byte[] dst = (byte[])crop.Pixels.Clone();
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = (y * w + x) * 4;
            if (y < trimTop)
            {
                dst[i + 0] = 0; dst[i + 1] = 0; dst[i + 2] = 0; dst[i + 3] = 0;
                continue;
            }
            byte r = dst[i + 0], g = dst[i + 1], b = dst[i + 2], a = dst[i + 3];
            int peak = Math.Max(r, Math.Max(g, b));
            if (a == 0 || peak <= 12)
            {
                dst[i + 0] = 0; dst[i + 1] = 0; dst[i + 2] = 0; dst[i + 3] = 0;
            }
            else if (peak < 26)
            {
                float t = SmoothStep((peak - 12f) / 14f);
                dst[i + 3] = ClampByte(a * t);
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildSlotSelectedOverlay(int widthLogical, int heightLogical)
    {
        int w = widthLogical * Scale, h = heightLogical * Scale;
        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int d = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                if (d >= 2 * Scale) continue;
                int off = (y * w + x) * 4;
                if (d < Scale)
                {
                    dst[off + 0] = 248; dst[off + 1] = 216; dst[off + 2] = 118; dst[off + 3] = 242;
                }
                else
                {
                    dst[off + 0] = 188; dst[off + 1] = 148; dst[off + 2] = 68; dst[off + 3] = 165;
                }
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildSlimBarFrame(int widthLogical, int heightLogical)
    {
        int w = widthLogical * Scale, h = heightLogical * Scale;
        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int d = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                int off = (y * w + x) * 4;
                if (d < Scale)
                {
                    dst[off + 0] = 176; dst[off + 1] = 148; dst[off + 2] = 96; dst[off + 3] = 255;
                }
                else
                {
                    dst[off + 0] = 12; dst[off + 1] = 10; dst[off + 2] = 10; dst[off + 3] = 235;
                }
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildCleanBarFrame(RgbaImage src)
    {
        int w = src.Width, h = src.Height;
        int rimX = 4 * Scale;
        int rimTop = 4 * Scale;
        int rimBot = h - 3 * Scale;
        byte[] dst = new byte[w * h * 4];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int off = (y * w + x) * 4;
                bool inside = x >= rimX && x < w - rimX && y >= rimTop && y < rimBot;
                if (inside)
                {
                    float v = (float)(y - rimTop) / Math.Max(1, rimBot - rimTop - 1);
                    float shade = v < 0.28f ? (0.55f + v / 0.28f * 0.45f) : (1.0f - (v - 0.28f) * 0.18f);
                    dst[off + 0] = ClampByte(15f * shade);
                    dst[off + 1] = ClampByte(14f * shade);
                    dst[off + 2] = ClampByte(16f * shade);
                    dst[off + 3] = 255;
                }
                else
                {
                    byte r = src.Pixels[off + 0];
                    byte g = src.Pixels[off + 1];
                    byte b = src.Pixels[off + 2];
                    byte a = src.Pixels[off + 3];
                    if (g > r + 4 && g > b + 4)
                    {
                        byte neutral = (byte)((r + b) / 2);
                        g = LerpByte(g, neutral, 0.85f);
                    }
                    dst[off + 0] = ClampByte(r * 1.04f);
                    dst[off + 1] = ClampByte(g * 1.00f);
                    dst[off + 2] = ClampByte(b * 0.90f);
                    dst[off + 3] = a;
                }
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildMirGlossBarFill(int widthLogical, int heightLogical,
        (byte R, byte G, byte B) mid, (byte R, byte G, byte B) dark, (byte R, byte G, byte B) hi)
    {
        int w = widthLogical * Scale, h = heightLogical * Scale;
        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / Math.Max(1, h - 1);
            byte r, g, b;
            if (v < 0.16f)
            {
                float t = v / 0.16f;
                r = LerpByte(mid.R, hi.R, t * 0.85f);
                g = LerpByte(mid.G, hi.G, t * 0.85f);
                b = LerpByte(mid.B, hi.B, t * 0.85f);
            }
            else if (v < 0.34f)
            {
                float t = (v - 0.16f) / 0.18f;
                r = LerpByte(hi.R, mid.R, t);
                g = LerpByte(hi.G, mid.G, t);
                b = LerpByte(hi.B, mid.B, t);
            }
            else if (v < 0.78f)
            {
                float t = (v - 0.34f) / 0.44f;
                r = LerpByte(mid.R, dark.R, t);
                g = LerpByte(mid.G, dark.G, t);
                b = LerpByte(mid.B, dark.B, t);
            }
            else
            {
                float t = (v - 0.78f) / 0.22f;
                float bounce = MathF.Sin(t * MathF.PI) * 0.28f;
                r = LerpByte(dark.R, mid.R, bounce);
                g = LerpByte(dark.G, mid.G, bounce);
                b = LerpByte(dark.B, mid.B, bounce);
            }
            for (int x = 0; x < w; x++)
            {
                int off = (y * w + x) * 4;
                dst[off + 0] = r; dst[off + 1] = g; dst[off + 2] = b; dst[off + 3] = 255;
            }
        }
        return new RgbaImage(w, h, dst);
    }

    // ------------------------------------------------------------------
    // Pixel & Color Utilities
    // ------------------------------------------------------------------

    private static RgbaImage CropLogical(RgbaImage src, int lx, int ly, int lw, int lh) =>
        CropPhys(src, lx * Scale, ly * Scale, lw * Scale, lh * Scale);

    private static RgbaImage CropPhys(RgbaImage src, int sx, int sy, int sw, int sh)
    {
        sx = Math.Clamp(sx, 0, Math.Max(0, src.Width - 1));
        sy = Math.Clamp(sy, 0, Math.Max(0, src.Height - 1));
        sw = Math.Clamp(sw, 1, src.Width - sx);
        sh = Math.Clamp(sh, 1, src.Height - sy);
        byte[] dst = new byte[sw * sh * 4];
        for (int y = 0; y < sh; y++)
            Buffer.BlockCopy(src.Pixels, ((sy + y) * src.Width + sx) * 4, dst, y * sw * 4, sw * 4);
        return new RgbaImage(sw, sh, dst);
    }

    private static RgbaImage FlipX(RgbaImage src)
    {
        byte[] dst = new byte[src.Pixels.Length];
        for (int y = 0; y < src.Height; y++)
            for (int x = 0; x < src.Width; x++)
                CopyPixel(src.Pixels, src.Width, src.Width - 1 - x, y, dst, src.Width, x, y);
        return new RgbaImage(src.Width, src.Height, dst);
    }

    private static RgbaImage Rotate90(RgbaImage src)
    {
        int nw = src.Height, nh = src.Width;
        byte[] dst = new byte[nw * nh * 4];
        for (int y = 0; y < src.Height; y++)
            for (int x = 0; x < src.Width; x++)
                CopyPixel(src.Pixels, src.Width, x, y, dst, nw, src.Height - 1 - y, x);
        return new RgbaImage(nw, nh, dst);
    }

    private static RgbaImage ScaleTone(RgbaImage src, float rMul, float gMul, float bMul, int rAdd = 0, int gAdd = 0, int bAdd = 0)
    {
        byte[] dst = new byte[src.Pixels.Length];
        for (int i = 0; i < dst.Length; i += 4)
        {
            dst[i + 0] = ClampByte(src.Pixels[i + 0] * rMul + rAdd);
            dst[i + 1] = ClampByte(src.Pixels[i + 1] * gMul + gAdd);
            dst[i + 2] = ClampByte(src.Pixels[i + 2] * bMul + bAdd);
            dst[i + 3] = src.Pixels[i + 3];
        }
        return new RgbaImage(src.Width, src.Height, dst);
    }

    private static RgbaImage TintAccent(RgbaImage src, float rMul, float gMul, float bMul, bool preserveGoldRim)
    {
        byte[] dst = new byte[src.Pixels.Length];
        int w = src.Width, h = src.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                byte r = src.Pixels[i], g = src.Pixels[i + 1], b = src.Pixels[i + 2], a = src.Pixels[i + 3];
                bool onEdge = x < 3 * Scale || x >= w - 3 * Scale || y < 2 * Scale || y >= h - 2 * Scale;
                if (preserveGoldRim && onEdge && r > 125 && g > 95)
                {
                    dst[i] = ClampByte(r * 1.08f);
                    dst[i + 1] = ClampByte(g * 1.02f);
                    dst[i + 2] = ClampByte(b * 0.88f);
                    dst[i + 3] = a;
                }
                else
                {
                    float lum = 0.299f * r + 0.587f * g + 0.114f * b;
                    dst[i + 0] = ClampByte(lum * rMul + 18f);
                    dst[i + 1] = ClampByte(lum * gMul);
                    dst[i + 2] = ClampByte(lum * bMul);
                    dst[i + 3] = a;
                }
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage BuildPressedVariant(RgbaImage src)
    {
        int w = src.Width, h = src.Height;
        byte[] dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int sy = Math.Max(0, y - Scale);
            for (int x = 0; x < w; x++)
            {
                int sOff = (sy * w + x) * 4;
                int dOff = (y * w + x) * 4;
                float mul = y < 2 * Scale ? 0.65f : 0.80f;
                dst[dOff + 0] = ClampByte(src.Pixels[sOff + 0] * mul);
                dst[dOff + 1] = ClampByte(src.Pixels[sOff + 1] * mul);
                dst[dOff + 2] = ClampByte(src.Pixels[sOff + 2] * mul);
                dst[dOff + 3] = src.Pixels[sOff + 3];
            }
        }
        return new RgbaImage(w, h, dst);
    }

    private static RgbaImage DesaturateDim(RgbaImage src, float brightness)
    {
        byte[] dst = new byte[src.Pixels.Length];
        for (int i = 0; i < dst.Length; i += 4)
        {
            float lum = (0.299f * src.Pixels[i] + 0.587f * src.Pixels[i + 1] + 0.114f * src.Pixels[i + 2]) * brightness;
            byte v = ClampByte(lum);
            dst[i] = v; dst[i + 1] = v; dst[i + 2] = v; dst[i + 3] = src.Pixels[i + 3];
        }
        return new RgbaImage(src.Width, src.Height, dst);
    }

    private static void BlitInto(byte[] dst, int dstW, int dstH, RgbaImage src, int dx, int dy)
    {
        for (int y = 0; y < src.Height; y++)
        {
            int ty = dy + y;
            if (ty < 0 || ty >= dstH) continue;
            for (int x = 0; x < src.Width; x++)
            {
                int tx = dx + x;
                if (tx < 0 || tx >= dstW) continue;
                CopyPixel(src.Pixels, src.Width, x, y, dst, dstW, tx, ty);
            }
        }
    }

    private static void CopyPixel(byte[] src, int srcW, int sx, int sy, byte[] dst, int dstW, int dx, int dy)
    {
        int s = (sy * srcW + sx) * 4;
        int d = (dy * dstW + dx) * 4;
        dst[d + 0] = src[s + 0];
        dst[d + 1] = src[s + 1];
        dst[d + 2] = src[s + 2];
        dst[d + 3] = src[s + 3];
    }

    private static void BlitWithBleed(byte[] pageBuffer, int pageW, int pageH, byte[] rgba, int w, int h, AtlasRect rect, int bleed)
    {
        for (int y = 0; y < h; y++)
            Buffer.BlockCopy(rgba, y * w * 4, pageBuffer, ((rect.Y + y) * pageW + rect.X) * 4, w * 4);

        if (bleed <= 0) return;
        int x0 = Math.Max(0, rect.X - bleed);
        int y0 = Math.Max(0, rect.Y - bleed);
        int x1 = Math.Min(pageW, rect.Right + bleed);
        int y1 = Math.Min(pageH, rect.Bottom + bleed);
        for (int y = y0; y < y1; y++)
        {
            int sy = Math.Clamp(y, rect.Y, rect.Bottom - 1);
            for (int x = x0; x < x1; x++)
            {
                if (x >= rect.X && x < rect.Right && y >= rect.Y && y < rect.Bottom) continue;
                int sx = Math.Clamp(x, rect.X, rect.Right - 1);
                CopyPixel(pageBuffer, pageW, sx, sy, pageBuffer, pageW, x, y);
            }
        }
    }

    private static float SmoothStep(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static byte LerpByte(byte a, byte b, float t) => ClampByte(a + (b - a) * t);
    private static byte ClampByte(float v) => (byte)Math.Clamp((int)MathF.Round(v), 0, 255);
}
