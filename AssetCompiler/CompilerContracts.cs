using Shared.Assets;

namespace AssetCompiler;

public sealed record DecodedFrame(
    int Index,
    int Width,
    int Height,
    short OffsetX,
    short OffsetY,
    short ShadowX,
    short ShadowY,
    byte Shadow,
    byte[] RgbaPixels,
    bool HasMask,
    int MaskWidth,
    int MaskHeight,
    short MaskOffsetX,
    short MaskOffsetY,
    byte[]? MaskRgbaPixels);

public sealed record DecodedLibrary(
    string LibName,
    int Version,
    int FrameCount,
    List<DecodedFrame> Frames,
    Dictionary<string, AtlasActionFrame>? FrameSet);

public sealed record AtlasCompileOptions(
    int MaxPageSize = 2048,
    float WebPQuality = 90f,
    bool Lossless = false,
    int Scale = 1,
    bool IsTileSet = false,
    string? ExternalUpscalerCmd = null);

public sealed record AtlasCompileResult(
    string LibName,
    int FrameCount,
    int PageCount,
    long TotalBytes,
    string ManifestPath,
    List<string> OutputFiles);

public interface ILibAtlasCompiler
{
    AtlasCompileResult CompileLibrary(string libPath, string libName, string outputDir, AtlasCompileOptions options);
}
