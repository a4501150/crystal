using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Shared.Assets;

namespace AssetCompiler;

/// <summary>
/// Walks a compiled asset root (<c>atlases/</c>, <c>audio/</c>, <c>catalogs/</c>) and builds a
/// content-addressed bundle catalog: every atlas library directory becomes an
/// <c>atlas</c> bundle, the audio tree a single <c>audio</c> bundle, and the catalogs
/// tree a <c>bootstrap</c> catalog bundle.
/// </summary>
public static class BundleCatalogBuilder
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AssetBundleCatalog BuildCatalog(string compiledRootDir, string outputCatalogPath)
    {
        if (!Directory.Exists(compiledRootDir))
            throw new DirectoryNotFoundException($"Compiled root directory not found: {compiledRootDir}");

        var bundles = new List<AssetBundleEntry>();

        string atlasRoot = Path.Combine(compiledRootDir, "atlases");
        if (Directory.Exists(atlasRoot))
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
            var manifests = Directory.EnumerateFiles(atlasRoot, "atlas.json", options)
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToList();

            foreach (var manifest in manifests)
            {
                string libName = ToRelative(Path.GetRelativePath(atlasRoot, Path.GetDirectoryName(manifest)!));
                string libDir = Path.GetDirectoryName(manifest)!;
                var files = Directory.EnumerateFiles(libDir, "*", options)
                    .Select(f => ToRelative(Path.GetRelativePath(compiledRootDir, f)))
                    .OrderBy(f => f, StringComparer.Ordinal)
                    .ToList();

                bundles.Add(new AssetBundleEntry
                {
                    Key = libName,
                    Kind = "atlas",
                    BundleGroup = ClassifyGroup(libName),
                    Sha256 = ComputeSha256(compiledRootDir, files),
                    TotalBytes = files.Sum(f => new FileInfo(Path.Combine(compiledRootDir, f)).Length),
                    Files = files,
                });
            }
        }

        string audioRoot = Path.Combine(compiledRootDir, "audio");
        if (Directory.Exists(audioRoot))
        {
            bundles.Add(BuildDirectoryBundle(compiledRootDir, audioRoot, "audio/all", "audio", "audio"));
        }

        string catalogsRoot = Path.Combine(compiledRootDir, "catalogs");
        if (Directory.Exists(catalogsRoot))
        {
            bundles.Add(BuildDirectoryBundle(compiledRootDir, catalogsRoot, "catalog", "catalog", "bootstrap"));
        }

        var catalog = new AssetBundleCatalog
        {
            Version = 1,
            GeneratedUtc = DateTime.UtcNow,
            TotalCompiledBytes = bundles.Sum(b => b.TotalBytes),
            TotalAtlasLibraries = bundles.Count(b => b.Kind == "atlas"),
            TotalAudioFiles = bundles.Where(b => b.Kind == "audio").Sum(b => b.Files.Count),
            Bundles = bundles.OrderBy(b => b.Kind, StringComparer.Ordinal)
                .ThenBy(b => b.Key, StringComparer.Ordinal)
                .ToList(),
        };

        string? outputDir = Path.GetDirectoryName(Path.GetFullPath(outputCatalogPath));
        if (!string.IsNullOrEmpty(outputDir))
            Directory.CreateDirectory(outputDir);
        File.WriteAllText(outputCatalogPath, JsonSerializer.Serialize(catalog, JsonOptions));
        return catalog;
    }

    private static AssetBundleEntry BuildDirectoryBundle(
        string compiledRootDir, string dir, string key, string kind, string group)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var files = Directory.EnumerateFiles(dir, "*", options)
            .Select(f => ToRelative(Path.GetRelativePath(compiledRootDir, f)))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();

        return new AssetBundleEntry
        {
            Key = key,
            Kind = kind,
            BundleGroup = group,
            Sha256 = ComputeSha256(compiledRootDir, files),
            TotalBytes = files.Sum(f => new FileInfo(Path.Combine(compiledRootDir, f)).Length),
            Files = files,
        };
    }

    /// <summary>
    /// Groups an atlas library key into one of the download/pack bundle groups:
    /// <c>bootstrap</c> (UI, icons, magic, NPC), <c>map</c>, <c>monster</c>
    /// (bodies, pets, gates, siege) or <c>gear</c> (armour, weapon, hair, effects,
    /// mounts, transforms). Anything unrecognised is treated as bootstrap.
    /// </summary>
    public static string ClassifyGroup(string libName)
    {
        switch (libName)
        {
            case "Items":
            case "StateItem":
            case "DNItems":
            case "BuffIcon":
            case "MMap":
            case "MapLinkIcon":
            case "UI_32bit":
            case "Title":
            case "ChrSel":
            case "Effect":
                return "bootstrap";
        }

        if (StartsWithAny(libName, "MagIcon", "Magic", "Prguse", "NPC/", "mmap", "MMap"))
            return "bootstrap";
        if (libName.StartsWith("Map/", StringComparison.OrdinalIgnoreCase))
            return "map";
        if (libName == "Dragon" || StartsWithAny(libName, "Monster/", "Pet/", "Gate/", "Siege/"))
            return "monster";
        if (libName.Contains("Armour", StringComparison.OrdinalIgnoreCase) ||
            libName.Contains("Weapon", StringComparison.OrdinalIgnoreCase) ||
            libName.Contains("Hair", StringComparison.OrdinalIgnoreCase) ||
            libName.Contains("Effect", StringComparison.OrdinalIgnoreCase) ||
            StartsWithAny(libName, "Mount", "Transform"))
            return "gear";

        return "bootstrap";
    }

    private static bool StartsWithAny(string value, params string[] prefixes) =>
        prefixes.Any(p => value.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    /// <summary>SHA-256 over the sorted relative file paths and their contents.</summary>
    private static string ComputeSha256(string rootDir, List<string> files)
    {
        using var sha = SHA256.Create();
        foreach (var file in files)
        {
            byte[] pathBytes = Encoding.UTF8.GetBytes(file);
            sha.TransformBlock(pathBytes, 0, pathBytes.Length, null, 0);
            byte[] content = File.ReadAllBytes(Path.Combine(rootDir, file));
            sha.TransformBlock(content, 0, content.Length, null, 0);
        }

        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Convert.ToHexString(sha.Hash!);
    }

    private static string ToRelative(string path) => path.Replace('\\', '/');
}
