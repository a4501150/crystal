using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Text.Json;
using Shared.Assets;

namespace AssetCompiler;

public sealed record AudioTranscodeSummary(
    int TotalWav,
    int Converted,
    int Skipped,
    int Failed,
    long InputBytes,
    long OutputBytes,
    string ManifestPath);

/// <summary>
/// Transcodes every <c>*.wav</c> under the game sound directory to Opus
/// (<c>libopus</c>, 64k VBR) and emits a <c>sound_manifest.json</c> that maps
/// the <c>SoundList.lst</c> indexes (plus every file stem) to the compiled
/// <c>.opus</c> relative paths.
/// </summary>
public sealed class AudioTranscoder
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public AudioTranscodeSummary TranscodeAll(
        string soundInputDir,
        string soundOutputDir,
        int maxParallelism,
        bool resume = true,
        string ffmpegPath = "/opt/homebrew/bin/ffmpeg")
    {
        if (!Directory.Exists(soundInputDir))
            throw new DirectoryNotFoundException($"Sound input directory not found: {soundInputDir}");
        Directory.CreateDirectory(soundOutputDir);

        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var wavs = Directory.EnumerateFiles(soundInputDir, "*.wav", options)
            .Where(f => Path.GetExtension(f).Equals(".wav", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();

        int converted = 0, skipped = 0, failed = 0;
        long inputBytes = 0, outputBytes = 0;

        Parallel.ForEach(wavs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, maxParallelism) }, wav =>
        {
            string relWav = ToRelative(Path.GetRelativePath(soundInputDir, wav));
            string relOpus = ToRelative(Path.ChangeExtension(relWav, ".opus"));
            string outputPath = Path.Combine(soundOutputDir, relOpus);

            Interlocked.Add(ref inputBytes, new FileInfo(wav).Length);

            if (resume && File.Exists(outputPath) && new FileInfo(outputPath).Length > 0)
            {
                Interlocked.Increment(ref skipped);
                Interlocked.Add(ref outputBytes, new FileInfo(outputPath).Length);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            if (RunFfmpeg(ffmpegPath, wav, outputPath))
            {
                Interlocked.Increment(ref converted);
                Interlocked.Add(ref outputBytes, new FileInfo(outputPath).Length);
            }
            else
            {
                try { File.Delete(outputPath); } catch (IOException) { }
                Interlocked.Increment(ref failed);
            }
        });

        string manifestPath = WriteManifest(soundInputDir, soundOutputDir, wavs);

        return new AudioTranscodeSummary(
            wavs.Count, converted, skipped, failed, inputBytes, outputBytes, manifestPath);
    }

    private static bool RunFfmpeg(string ffmpegPath, string input, string output)
    {
        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments =
                $"-y -v error -i \"{input}\" -c:a libopus -b:a 64k -vbr on -application audio \"{output}\"",
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        using var process = Process.Start(psi);
        if (process == null)
        {
            Console.WriteLine($"[WARN] could not start ffmpeg for {Path.GetFileName(input)}");
            return false;
        }

        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        bool ok = process.ExitCode == 0 && File.Exists(output) && new FileInfo(output).Length > 0;
        if (!ok)
            Console.WriteLine(
                $"[WARN] ffmpeg failed for {Path.GetFileName(input)} (exit {process.ExitCode}): {stderr.Trim()}");
        return ok;
    }

    private static string WriteManifest(string soundInputDir, string soundOutputDir, List<string> wavs)
    {
        // Every discovered wav maps to its .opus counterpart.
        var opusByWavName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var stemToFile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var wav in wavs)
        {
            string relWav = ToRelative(Path.GetRelativePath(soundInputDir, wav));
            string relOpus = ToRelative(Path.ChangeExtension(relWav, ".opus"));
            opusByWavName[Path.GetFileName(relWav)] = relOpus;
            stemToFile[Path.GetFileNameWithoutExtension(relOpus).ToLowerInvariant()] = relOpus;
        }

        var indexToFile = new Dictionary<int, string>();
        string lstPath = Path.Combine(soundInputDir, "SoundList.lst");
        if (File.Exists(lstPath))
        {
            foreach (var raw in File.ReadAllLines(lstPath))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#'))
                    continue;

                var match = Regex.Match(line, @"^(\d+)\s*:\s*(.+)$");
                if (!match.Success)
                    continue;

                int index = int.Parse(match.Groups[1].Value);
                string fileName = match.Groups[2].Value.Trim();
                if (opusByWavName.TryGetValue(fileName, out var relOpus))
                    indexToFile[index] = relOpus;
            }
        }
        else
        {
            Console.WriteLine("[WARN] SoundList.lst not found; sound manifest will only contain stems");
        }

        var manifest = new SoundManifest
        {
            IndexToFile = indexToFile,
            StemToFile = stemToFile,
        };

        string manifestPath = Path.Combine(soundOutputDir, "sound_manifest.json");
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, JsonOptions));
        return manifestPath;
    }

    private static string ToRelative(string path) => path.Replace('\\', '/');
}
