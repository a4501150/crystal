#nullable enable
namespace Shared.Assets;

/// <summary>
/// Manifest for the compiled modular UI kit atlas (<c>GameData/AssetsCompiled/atlases/UiKit/uikit.json</c>).
/// Maps semantic part keys (e.g. <c>"bronze/win_tl"</c>, <c>"blue/btn_normal"</c>) to frame indices
/// inside the sibling <c>atlas.json</c> and stores theme layout metrics so runtime controls never
/// hardcode magic pixel offsets.
/// </summary>
public sealed class UiKitManifest
{
    public int Version { get; set; } = 1;
    public float PixelScale { get; set; } = 2.0f;
    public Dictionary<string, UiKitPartEntry> Parts { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, UiKitThemeMetrics> Themes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class UiKitPartEntry
{
    public int Index { get; set; }
    public int LogicalW { get; set; }
    public int LogicalH { get; set; }
    public int SliceLeft { get; set; }
    public int SliceRight { get; set; }
    public int SliceTop { get; set; }
    public int SliceBottom { get; set; }
}

public sealed class UiKitThemeMetrics
{
    public string Name { get; set; } = string.Empty;
    public int HeaderHeight { get; set; } = 34;
    public int FooterHeight { get; set; } = 36;
    public int SlimBottomHeight { get; set; } = 14;
    public int SideBorderWidth { get; set; } = 10;
    public int HeaderCornerWidth { get; set; } = 32;
    public int FooterCornerWidth { get; set; } = 44;
    public int SlimCornerWidth { get; set; } = 26;
    public int ButtonHeight { get; set; } = 22;
    public int ButtonCapWidth { get; set; } = 14;
    public int HeroButtonHeight { get; set; } = 33;
    public int HeroButtonCapWidth { get; set; } = 28;
    public int SlimButtonHeight { get; set; } = 17;
    public int SlimButtonCapWidth { get; set; } = 10;
    public int TabHeight { get; set; } = 22;
    public int TabCapWidth { get; set; } = 12;
    public int InsetMargin { get; set; } = 6;
    public int TooltipMargin { get; set; } = 8;
    public int InputMargin { get; set; } = 5;
    public int DividerThickness { get; set; } = 6;
    public int DividerCap { get; set; } = 12;
    public int SectionBarHeight { get; set; } = 22;
    public int SectionBarCap { get; set; } = 12;
    public int SlotWidth { get; set; } = 38;
    public int SlotHeight { get; set; } = 34;
}
