#nullable enable
namespace Shared.Assets;

public sealed class AtlasManifest
{
    public int Version { get; set; } = 1;
    public string LibName { get; set; } = string.Empty;
    public float PixelScale { get; set; } = 1.0f;
    public int FrameCount { get; set; }
    public List<string> Pages { get; set; } = new();
    public List<AtlasFrameEntry> Frames { get; set; } = new();
    public Dictionary<string, AtlasActionFrame>? FrameSet { get; set; }
}

public sealed class AtlasFrameEntry
{
    public int Index { get; set; }
    public int Page { get; set; } = -1;
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public int LogicalW { get; set; }
    public int LogicalH { get; set; }
    public short OffsetX { get; set; }
    public short OffsetY { get; set; }
    public short ShadowX { get; set; }
    public short ShadowY { get; set; }
    public byte Shadow { get; set; }

    public bool HasMask { get; set; }
    public int MaskPage { get; set; } = -1;
    public int MaskX { get; set; }
    public int MaskY { get; set; }
    public int MaskW { get; set; }
    public int MaskH { get; set; }
    public short MaskOffsetX { get; set; }
    public short MaskOffsetY { get; set; }
}

public sealed class AtlasActionFrame
{
    public int Start { get; set; }
    public int Count { get; set; }
    public int Skip { get; set; }
    public int Interval { get; set; }
    public int EffectStart { get; set; }
    public int EffectCount { get; set; }
    public int EffectSkip { get; set; }
    public int EffectInterval { get; set; }
    public bool Reverse { get; set; }
    public bool Blend { get; set; }
}

public sealed class SoundManifest
{
    public int Version { get; set; } = 1;
    public Dictionary<int, string> IndexToFile { get; set; } = new();
    public Dictionary<string, string> StemToFile { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class MonsterEffectDef
{
    public string Action { get; set; } = string.Empty;
    public string LibraryKey { get; set; } = string.Empty;
    public int BaseIndex { get; set; }
    public int DirectionStride { get; set; }
    public int FrameCount { get; set; }
    public int DurationMs { get; set; }
    public bool Blend { get; set; } = true;
}

public sealed class MonsterCatalogEntry
{
    public int MonsterId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string LibraryKey { get; set; } = string.Empty;
    public int SoundBase { get; set; }
    public string? FrameSetKey { get; set; }
    public List<MonsterEffectDef> Effects { get; set; } = new();
}

public sealed class EntityCatalogManifest
{
    public int Version { get; set; } = 1;
    public Dictionary<int, MonsterCatalogEntry> Monsters { get; set; } = new();
    public Dictionary<string, Dictionary<string, AtlasActionFrame>> FrameSets { get; set; } = new();
}

public sealed class AssetBundleEntry
{
    public string Key { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty; // "atlas" | "audio" | "catalog"
    public string BundleGroup { get; set; } = string.Empty; // "bootstrap" | "map" | "monster" | "gear" | "audio"
    public string Sha256 { get; set; } = string.Empty;
    public long TotalBytes { get; set; }
    public List<string> Files { get; set; } = new();
}

public sealed class AssetBundleCatalog
{
    public int Version { get; set; } = 1;
    public DateTime GeneratedUtc { get; set; }
    public long TotalCompiledBytes { get; set; }
    public int TotalAtlasLibraries { get; set; }
    public int TotalAudioFiles { get; set; }
    public List<AssetBundleEntry> Bundles { get; set; } = new();
}
