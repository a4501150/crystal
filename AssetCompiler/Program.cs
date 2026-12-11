using System.Diagnostics;
using System.Text.RegularExpressions;
using Shared.Assets;

namespace AssetCompiler;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h" or "help")
            return PrintUsage();

        string command = args[0];
        var opts = ParseOptions(args.Skip(1).ToArray());

        try
        {
            return command switch
            {
                "compile-all" => CompileAll(opts),
                "compile-libs" => CompileLibs(opts),
                "compile-audio" => CompileAudio(opts),
                "compile-uikit" => CompileUiKit(opts),
                "extract-entities" => ExtractEntities(opts),
                "build-catalog" => BuildCatalog(opts),
                _ => UnknownCommand(command),
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] {ex.Message}");
            return 1;
        }
    }

    // ------------------------------------------------------------------
    // Commands
    // ------------------------------------------------------------------

    private static int CompileAll(Dictionary<string, string> opts)
    {
        if (!RequireOption(opts, "assets") || !RequireOption(opts, "out"))
            return 1;
        string assets = opts["assets"];
        string outDir = opts["out"];

        string clientSrc = GetOption(opts, "client-src") ??
                           Path.GetFullPath(Path.Combine(assets, "..", "..", "Client.KNI"));

        var sw = Stopwatch.StartNew();

        Console.WriteLine("[compile-all] step 1/4: compile-libs");
        CompileLibs(opts);

        Console.WriteLine("[compile-all] step 2/4: compile-audio");
        CompileAudio(opts);

        Console.WriteLine("[compile-all] step 3/4: extract-entities");
        ExtractEntities(new Dictionary<string, string>
        {
            ["client-src"] = clientSrc,
            ["out"] = Path.Combine(outDir, "catalogs", "monsters.json"),
        });

        Console.WriteLine("[compile-all] step 4/4: build-catalog");
        BuildCatalog(new Dictionary<string, string>
        {
            ["root"] = outDir,
            ["out"] = Path.Combine(outDir, "catalog.json"),
        });

        Console.WriteLine($"[compile-all] complete in {FormatElapsed(sw.Elapsed)}");
        return 0;
    }

    private static int CompileLibs(Dictionary<string, string> opts)
    {
        if (!RequireOption(opts, "assets") || !RequireOption(opts, "out"))
            return 1;
        string assets = opts["assets"];
        string outDir = opts["out"];
        string dataDir = Path.Combine(assets, "Data");
        string atlasRoot = Path.Combine(outDir, "atlases");

        if (!Directory.Exists(dataDir))
        {
            Console.WriteLine($"[ERROR] Data directory not found: {dataDir}");
            return 1;
        }

        Regex? hdPattern = null;
        string? hdPatternText = GetOption(opts, "hd-pattern");
        if (hdPatternText is not null)
        {
            try
            {
                hdPattern = new Regex(hdPatternText, RegexOptions.IgnoreCase);
            }
            catch (ArgumentException ex)
            {
                Console.WriteLine($"[ERROR] invalid --hd-pattern: {ex.Message}");
                return 1;
            }
        }

        bool scale2 = GetOption(opts, "scale") == "2";
        float quality = float.TryParse(GetOption(opts, "quality"), out var q) ? q : 90f;
        int jobs = GetJobs(opts);
        bool resume = HasFlag(opts, "resume");

        var libs = Directory.EnumerateFiles(dataDir, "*", new EnumerationOptions
                { RecurseSubdirectories = true, IgnoreInaccessible = true })
            .Where(p => Path.GetExtension(p).Equals(".Lib", StringComparison.OrdinalIgnoreCase))
            .Where(p => !p.Contains("_crystal_backup", StringComparison.Ordinal))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();
        Console.WriteLine($"[libs] {libs.Count} libraries, jobs={jobs}, scale2={scale2}, resume={resume}");

        ILibAtlasCompiler compiler = new LibAtlasCompiler();
        int done = 0, converted = 0, skipped = 0, failed = 0;
        long inputBytes = 0, outputBytes = 0;
        var sw = Stopwatch.StartNew();

        Parallel.ForEach(libs, new ParallelOptions { MaxDegreeOfParallelism = jobs }, libPath =>
        {
            string libName = ToRelative(Path.GetRelativePath(dataDir, libPath));
            libName = libName[..^Path.GetExtension(libName).Length];

            string manifestPath = Path.Combine(atlasRoot, libName, "atlas.json");
            if (resume && File.Exists(manifestPath) && new FileInfo(manifestPath).Length > 0)
            {
                Interlocked.Increment(ref skipped);
            }
            else
            {
                try
                {
                    Interlocked.Add(ref inputBytes, new FileInfo(libPath).Length);
                    bool hd = scale2 || (hdPattern is not null && hdPattern.IsMatch(libName));
                    bool tileSet = IsTileSet(libName);
                    var options = new AtlasCompileOptions
                    {
                        WebPQuality = quality,
                        Scale = hd ? 2 : 1,
                        IsTileSet = tileSet,
                    };
                    var result = compiler.CompileLibrary(libPath, libName, Path.Combine(atlasRoot, libName), options);
                    Interlocked.Increment(ref converted);
                    Interlocked.Add(ref outputBytes, result.TotalBytes);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref failed);
                    Console.WriteLine($"[WARN] failed {libName}: {ex.Message}");
                }
            }

            int n = Interlocked.Increment(ref done);
            if (n % 50 == 0)
                Console.WriteLine($"[libs] {n}/{libs.Count} ({FormatElapsed(sw.Elapsed)})");
        });

        double ratio = inputBytes > 0 ? 100.0 * outputBytes / inputBytes : 0.0;
        Console.WriteLine(
            $"[libs] done in {FormatElapsed(sw.Elapsed)}: {converted} compiled, {skipped} skipped, {failed} failed");
        Console.WriteLine(
            $"[libs] {inputBytes:N0} bytes in -> {outputBytes:N0} bytes out ({ratio:F1}% of original)");
        return 0;
    }

    private static int CompileAudio(Dictionary<string, string> opts)
    {
        if (!RequireOption(opts, "assets") || !RequireOption(opts, "out"))
            return 1;

        var summary = new AudioTranscoder().TranscodeAll(
            Path.Combine(opts["assets"], "Sound"),
            Path.Combine(opts["out"], "audio"),
            GetJobs(opts),
            resume: HasFlag(opts, "resume"));

        Console.WriteLine(
            $"[audio] {summary.TotalWav} wav files: {summary.Converted} converted, {summary.Skipped} skipped, " +
            $"{summary.Failed} failed ({summary.InputBytes:N0} -> {summary.OutputBytes:N0} bytes)");
        Console.WriteLine($"[audio] manifest: {summary.ManifestPath}");
        return 0;
    }

    private static int ExtractEntities(Dictionary<string, string> opts)
    {
        if (!RequireOption(opts, "client-src") || !RequireOption(opts, "out"))
            return 1;

        var manifest = EntityCatalogExtractor.ExtractFromClientSources(opts["client-src"], opts["out"]);
        int effectCount = manifest.Monsters.Values.Sum(m => m.Effects.Count);
        Console.WriteLine(
            $"[entities] {manifest.Monsters.Count} monsters, {effectCount} hardcoded effects, " +
            $"{manifest.FrameSets.Count} frame sets -> {opts["out"]}");
        return 0;
    }

    private static int CompileUiKit(Dictionary<string, string> opts)
    {
        if (!RequireOption(opts, "assets") || !RequireOption(opts, "out"))
            return 1;
        var sw = Stopwatch.StartNew();
        var compiler = new UiKitCompiler();
        var (parts, pages, bytes) = compiler.Compile(opts["assets"], opts["out"]);
        Console.WriteLine($"[uikit] {parts} parts across {pages} lossless 2x page(s), {bytes:N0} bytes in {FormatElapsed(sw.Elapsed)}");
        return 0;
    }

    private static int BuildCatalog(Dictionary<string, string> opts)
    {
        if (!RequireOption(opts, "root") || !RequireOption(opts, "out"))
            return 1;

        var catalog = BundleCatalogBuilder.BuildCatalog(opts["root"], opts["out"]);
        Console.WriteLine(
            $"[catalog] {catalog.Bundles.Count} bundles ({catalog.TotalAtlasLibraries} atlas libraries, " +
            $"{catalog.TotalAudioFiles} audio files), {catalog.TotalCompiledBytes:N0} bytes -> {opts["out"]}");
        return 0;
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    /// <summary>Tile libraries live at <c>Map/*/Tiles*</c> and <c>Map/*/SmTiles*</c>.</summary>
    private static bool IsTileSet(string libName)
    {
        if (!libName.StartsWith("Map/", StringComparison.OrdinalIgnoreCase))
            return false;
        string fileName = Path.GetFileName(libName);
        return fileName.StartsWith("Tiles", StringComparison.OrdinalIgnoreCase) ||
               fileName.StartsWith("SmTiles", StringComparison.OrdinalIgnoreCase);
    }

    private static int GetJobs(Dictionary<string, string> opts) =>
        int.TryParse(GetOption(opts, "jobs"), out var jobs) && jobs > 0
            ? jobs
            : Environment.ProcessorCount;

    private static Dictionary<string, string> ParseOptions(string[] args)
    {
        var opts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
                continue;
            string name = args[i][2..];
            if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                opts[name] = args[++i];
            }
            else
            {
                opts[name] = "true";
            }
        }

        return opts;
    }

    private static string? GetOption(Dictionary<string, string> opts, string name) =>
        opts.TryGetValue(name, out var value) && value != "true" ? value : null;

    private static bool HasFlag(Dictionary<string, string> opts, string name) =>
        opts.TryGetValue(name, out var value) && value == "true";

    private static bool RequireOption(Dictionary<string, string> opts, string name)
    {
        if (GetOption(opts, name) is not null)
            return true;
        Console.WriteLine($"[ERROR] missing required option --{name}");
        return false;
    }

    private static int UnknownCommand(string command)
    {
        Console.WriteLine($"[ERROR] unknown command: {command}");
        Console.WriteLine();
        PrintUsage();
        return 1;
    }

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalMinutes >= 1 ? $"{elapsed.TotalMinutes:F1}m" : $"{elapsed.TotalSeconds:F1}s";

    private static int PrintUsage()
    {
        Console.WriteLine("""
            Crystal AssetCompiler

            Usage:
              AssetCompiler <command> [options]

            Commands:
              compile-all      Run every stage: libs, audio, entities, catalog
              compile-libs     Compile all *.Lib sprite libraries into WebP atlases
              compile-audio    Transcode all *.wav sound files to Opus
              compile-uikit    Extract & pack modular 2x UiKit themes (bronze + blue)
              extract-entities Extract the monster/entity catalog from client sources
              build-catalog    Build the asset bundle catalog over a compiled root

            compile-all options:
              --assets <dir>       GameData/Assets root (required)
              --out <dir>          Compiled output root (required)
              --client-src <dir>   Client.KNI source dir (default: <assets>/../../Client.KNI)
              --jobs <N>           Parallelism (default: CPU count)
              --scale <1|2>        Force 2x upscale for every library
              --hd-pattern <re>    Regex over library names that forces 2x upscale
              --quality <N>        WebP quality (default: 90)
              --resume             Skip libraries whose atlas.json already exists

            Individual commands:
              compile-libs     --assets <dir> --out <dir> [--jobs N] [--scale 1|2]
                                   [--hd-pattern <regex>] [--quality N] [--resume]
              compile-audio    --assets <dir> --out <dir> [--jobs N] [--resume]
              extract-entities --client-src <dir> --out <monsters.json path>
              build-catalog    --root <compiled root dir> --out <catalog.json path>
            """);
        return 0;
    }

    private static string ToRelative(string path) => path.Replace('\\', '/');
}
