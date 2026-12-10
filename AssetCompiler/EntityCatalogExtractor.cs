using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Shared.Assets;

namespace AssetCompiler;

/// <summary>
/// Builds the entity catalog (<c>monsters.json</c>) by parsing client sources:
/// <list type="bullet">
///   <item><see cref="Monster"/> enum values (via reflection on the referenced Shared assembly),</item>
///   <item>body-library overrides and hardcoded per-monster attack effects in
///   <c>Client.KNI/MirObjects/MonsterObject.cs</c>,</item>
///   <item>the <c>FrameSet.DefaultNPC</c> / <c>DefaultMonster</c> / <c>Player</c> definitions in
///   <c>Client.KNI/MirObjects/Frames.cs</c>.</item>
/// </list>
/// </summary>
public static class EntityCatalogExtractor
{
    private const string AmbientAction = "Ambient";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static EntityCatalogManifest ExtractFromClientSources(string clientKniDir, string outputCatalogPath)
    {
        string monsterObjectPath = Path.Combine(clientKniDir, "MirObjects", "MonsterObject.cs");
        string framesPath = Path.Combine(clientKniDir, "MirObjects", "Frames.cs");
        string source = File.ReadAllText(monsterObjectPath);
        string framesSource = File.ReadAllText(framesPath);

        var idByName = BuildMonsterIdMap();
        var bodyLibraries = ParseBodyLibraries(source, idByName);
        var effects = ParseEffects(source, idByName);
        var frameSets = ParseFrameSets(framesSource);

        var manifest = new EntityCatalogManifest { FrameSets = frameSets };
        foreach (var value in Enum.GetValues<Monster>().OrderBy(v => (ushort)v))
        {
            ushort id = (ushort)value;
            string name = Enum.GetName(value)!;
            string libraryKey = bodyLibraries.TryGetValue(name, out var key) ? key : $"Monster/{id:000}";
            var entry = new MonsterCatalogEntry
            {
                MonsterId = id,
                Name = name,
                LibraryKey = libraryKey,
                SoundBase = id * 10,
                FrameSetKey = libraryKey.StartsWith("Monster/", StringComparison.Ordinal) ? "DefaultMonster" : null,
                Effects = effects.TryGetValue(name, out var list) ? list : new List<MonsterEffectDef>(),
            };
            manifest.Monsters[id] = entry;
        }

        string? outputDir = Path.GetDirectoryName(Path.GetFullPath(outputCatalogPath));
        if (!string.IsNullOrEmpty(outputDir))
            Directory.CreateDirectory(outputDir);
        File.WriteAllText(outputCatalogPath, JsonSerializer.Serialize(manifest, JsonOptions));
        return manifest;
    }

    private static Dictionary<string, ushort> BuildMonsterIdMap()
    {
        var map = new Dictionary<string, ushort>(StringComparer.Ordinal);
        foreach (var value in Enum.GetValues<Monster>())
            map[Enum.GetName(value)!] = (ushort)value;
        return map;
    }

    // ------------------------------------------------------------------
    // Body-library overrides (MonsterObject.Load, "//Library" switch)
    // ------------------------------------------------------------------

    private static Dictionary<string, string> ParseBodyLibraries(string source, Dictionary<string, ushort> idByName)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);

        int marker = source.IndexOf("//Library", StringComparison.Ordinal);
        int switchAt = marker >= 0 ? source.IndexOf("switch (BaseImage)", marker, StringComparison.Ordinal) : -1;
        if (switchAt < 0)
        {
            Console.WriteLine("[WARN] body-library switch not found in MonsterObject.cs");
            return result;
        }

        var pendingCases = new List<string>();
        foreach (var raw in EnumerateSwitchBodyLines(source, switchAt))
        {
            var caseMatch = Regex.Match(raw, @"^case Monster\.(\w+)\s*:$");
            if (caseMatch.Success)
            {
                pendingCases.Add(caseMatch.Groups[1].Value);
                continue;
            }

            var assignMatch = Regex.Match(raw, @"BodyLibrary\s*=\s*([^;]+);");
            if (assignMatch.Success)
            {
                string expr = assignMatch.Groups[1].Value.Trim();
                foreach (var name in pendingCases)
                    result[name] = LibraryKeyForBody(expr, name, idByName);
                pendingCases.Clear();
                continue;
            }

            if (raw == "break;" && pendingCases.Count > 0)
            {
                // Case falls through without a library (e.g. EvilMirBody has no body).
                foreach (var name in pendingCases)
                    result[name] = string.Empty;
                pendingCases.Clear();
            }
        }

        return result;
    }

    /// <summary>Yields comment-stripped, trimmed lines of the switch body starting at <c>switchAt</c>,
    /// stopping once the switch's braces close.</summary>
    private static IEnumerable<string> EnumerateSwitchBodyLines(string source, int switchAt)
    {
        int depth = 0;
        bool started = false;
        foreach (var rawLine in source[switchAt..].Split('\n'))
        {
            string line = StripLineComment(rawLine).Trim();
            foreach (var c in line)
            {
                if (c == '{')
                {
                    depth++;
                    started = true;
                }
                else if (c == '}')
                {
                    depth--;
                }
            }

            if (line.Length > 0)
                yield return line;

            if (started && depth == 0)
                yield break;
        }
    }

    private static string LibraryKeyForBody(string expr, string monsterName, Dictionary<string, ushort> idByName)
    {
        ushort id = idByName.TryGetValue(monsterName, out var v) ? v : (ushort)0;
        if (expr.Contains("Libraries.Dragon", StringComparison.Ordinal))
            return "Dragon";
        if (expr.Contains("Libraries.Siege", StringComparison.Ordinal))
            return $"Siege/{id - (ExtractOffset(expr) ?? 940):00}";
        if (expr.Contains("Libraries.Gates", StringComparison.Ordinal))
            return $"Gate/{id - (ExtractOffset(expr) ?? 950):00}";
        if (expr.Contains("Libraries.Pets", StringComparison.Ordinal))
            return $"Pet/{id - (ExtractOffset(expr) ?? 10000):00}";

        var refMatch = Regex.Match(expr, @"Libraries\.Monsters\[\(?ushort\)?Monster\.(\w+)\]");
        if (refMatch.Success && idByName.TryGetValue(refMatch.Groups[1].Value, out var refId))
            return $"Monster/{refId:000}";
        return $"Monster/{id:000}";
    }

    private static int? ExtractOffset(string expr)
    {
        var m = Regex.Match(expr, @"-\s*(\d+)");
        return m.Success ? int.Parse(m.Groups[1].Value) : null;
    }

    // ------------------------------------------------------------------
    // Hardcoded per-monster effects (case Monster.X blocks with new Effect(...))
    // ------------------------------------------------------------------

    private sealed class SwitchFrame
    {
        /// <summary>Monster case labels accumulated since the last group terminator
        /// (stacked <c>case Monster.A: case Monster.B:</c> labels share one group).</summary>
        public List<string> Monsters { get; } = new();

        public string? Action;
    }

    private static Dictionary<string, List<MonsterEffectDef>> ParseEffects(
        string source, Dictionary<string, ushort> idByName)
    {
        var result = new Dictionary<string, List<MonsterEffectDef>>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var stack = new List<SwitchFrame>();

        foreach (var rawLine in source.Split('\n'))
        {
            string line = StripLineComment(rawLine);
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
                continue;

            // Case labels belong to the innermost open switch frame and must be
            // processed before the same line's braces.
            var actionMatch = Regex.Match(trimmed, @"case MirAction\.(\w+)\s*:");
            if (actionMatch.Success && stack.Count > 0)
                stack[^1].Action = actionMatch.Groups[1].Value;

            var monsterMatch = Regex.Match(trimmed, @"case Monster\.(\w+)\s*:");
            if (monsterMatch.Success && stack.Count > 0)
                stack[^1].Monsters.Add(monsterMatch.Groups[1].Value);

            if (trimmed.Contains("new Effect(", StringComparison.Ordinal))
                RecordEffect(trimmed, stack, idByName, result, seen);

            // A case group ends at a break/return/default on the frame's own level
            // (nested breaks belong to inner if/for blocks and keep the group).
            bool groupEndsHere = trimmed == "break;" || trimmed == "return;" || trimmed == "default:";
            if (groupEndsHere && stack.Count > 0)
                stack[^1].Monsters.Clear();

            foreach (var c in line)
            {
                if (c == '{')
                    stack.Add(new SwitchFrame());
                else if (c == '}' && stack.Count > 0)
                    stack.RemoveAt(stack.Count - 1);
            }
        }

        return result;
    }

    private static void RecordEffect(
        string line,
        List<SwitchFrame> stack,
        Dictionary<string, ushort> idByName,
        Dictionary<string, List<MonsterEffectDef>> result,
        HashSet<string> seen)
    {
        // Attribute the call: nearest enclosing switch frame with pending Monster
        // cases supplies the monster(s); the nearest frame at or outside it with a
        // MirAction case supplies the action (falls back to "Ambient").
        List<string>? monsters = null;
        int monsterFrame = -1;
        for (int i = stack.Count - 1; i >= 0; i--)
        {
            if (stack[i].Monsters.Count == 0)
                continue;
            monsters = stack[i].Monsters;
            monsterFrame = i;
            break;
        }

        if (monsters is null)
            return;

        string action = AmbientAction;
        for (int i = monsterFrame; i >= 0; i--)
        {
            if (stack[i].Action is null)
                continue;
            action = stack[i].Action!;
            break;
        }

        int callAt = line.IndexOf("new Effect(", StringComparison.Ordinal);
        int open = callAt + "new Effect(".Length;
        int close = FindMatchingDelimiter(line, open - 1, '(', ')');
        if (close < 0)
            return;

        var args = SplitTopLevel(line.Substring(open, close - open));
        if (args.Count < 4)
            return;

        var libMatch = Regex.Match(args[0], @"^Libraries\.(\w+)");
        if (!libMatch.Success)
            return;

        string libraryKey = ResolveLibraryKey(libMatch.Groups[1].Value, args[0], monsters[^1], idByName);
        ParseBaseIndex(args[1], out int baseIndex, out int stride);
        int frameCount = ParseIntOr(args[2], 0);
        int durationMs = TryEvalArithmetic(args[3]) ?? 0;
        string tail = close + 1 <= line.Length ? line[(close + 1)..] : string.Empty;
        bool blend = !tail.Contains("Blend = false", StringComparison.Ordinal);

        foreach (var monsterName in monsters)
        {
            if (!idByName.ContainsKey(monsterName))
                continue;

            var def = new MonsterEffectDef
            {
                Action = action,
                LibraryKey = libraryKey,
                BaseIndex = baseIndex,
                DirectionStride = stride,
                FrameCount = frameCount,
                DurationMs = durationMs,
                Blend = blend,
            };

            string dedupeKey =
                $"{monsterName}|{def.Action}|{def.LibraryKey}|{def.BaseIndex}|{def.DirectionStride}" +
                $"|{def.FrameCount}|{def.DurationMs}|{def.Blend}";
            if (!seen.Add(dedupeKey))
                continue;

            if (!result.TryGetValue(monsterName, out var list))
                result[monsterName] = list = new List<MonsterEffectDef>();
            list.Add(def);
        }
    }

    /// <summary>Maps a <c>Libraries.X[...]</c> reference to the compiled atlas library key.</summary>
    private static string ResolveLibraryKey(
        string lib, string arg, string monsterName, Dictionary<string, ushort> idByName)
    {
        var indexMatch = Regex.Match(arg, @"\[([^\]]*)\]");
        if (!indexMatch.Success)
            return lib; // Libraries.Dragon / Magic2 / Effect — the library is the key

        string expr = indexMatch.Groups[1].Value;
        expr = Regex.Replace(expr, @"\(ushort\)Monster\.(\w+)|Monster\.(\w+)", m =>
        {
            string name = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            return idByName.TryGetValue(name, out var v) ? v.ToString() : m.Value;
        });
        expr = Regex.Replace(expr, @"\(ushort\)BaseImage|BaseImage",
            _ => idByName.TryGetValue(monsterName, out var v) ? v.ToString() : "BaseImage");
        expr = expr.Replace("(", "").Replace(")", "").Trim();

        int index;
        if (int.TryParse(expr, out int direct))
        {
            index = direct;
        }
        else
        {
            int? evaluated = TryEvalArithmetic(expr);
            if (evaluated is null)
                return $"{lib}[{indexMatch.Groups[1].Value}]"; // unresolved — keep raw expression
            index = evaluated.Value;
        }

        return FormatLibraryKey(lib, index);
    }

    private static string FormatLibraryKey(string lib, int index) => lib switch
    {
        "Monsters" => $"Monster/{index:000}",
        "Gates" => $"Gate/{index:00}",
        "Pets" => $"Pet/{index:00}",
        "Siege" => $"Siege/{index:00}",
        _ => lib,
    };

    private static void ParseBaseIndex(string expr, out int baseIndex, out int stride)
    {
        var directional = Regex.Match(expr, @"^\s*(\d+)\s*\+\s*\(int\)Direction\s*\*\s*(\d+)\s*$");
        if (directional.Success)
        {
            baseIndex = int.Parse(directional.Groups[1].Value);
            stride = int.Parse(directional.Groups[2].Value);
            return;
        }

        var literal = Regex.Match(expr, @"^\s*(\d+)\s*$");
        if (literal.Success)
        {
            baseIndex = int.Parse(literal.Groups[1].Value);
            stride = 0;
            return;
        }

        // Complex expression (random offsets, divided strides) — keep the first
        // literal as a best-effort base and drop the stride.
        var first = Regex.Match(expr, @"\d+");
        baseIndex = first.Success ? int.Parse(first.Value) : 0;
        stride = 0;
    }

    private static int ParseIntOr(string expr, int fallback) =>
        int.TryParse(expr.Trim(), out int value) ? value : fallback;

    /// <summary>Evaluates plain integer arithmetic (digits, +, -, *); returns null for any
    /// runtime-dependent expression (e.g. <c>Frame.Count * Frame.Interval</c>).</summary>
    private static int? TryEvalArithmetic(string expr)
    {
        string t = expr.Trim();
        if (t.Length == 0 || t.Any(char.IsLetter))
            return null;
        t = t.Replace("(", "").Replace(")", "");
        if (t.Any(c => c != '+' && c != '-' && c != '*' && c != ' ' && !char.IsDigit(c)))
            return null;

        string[] tokens = Regex.Replace(t, @"\s+", " ").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0 || tokens.Length % 2 == 0)
            return null;
        if (!int.TryParse(tokens[0], out int value))
            return null;

        // Multiplication first, then left-to-right addition/subtraction.
        var terms = new List<int> { value };
        var termOps = new List<char>();
        for (int i = 1; i < tokens.Length; i += 2)
        {
            char op = tokens[i][0];
            if (!int.TryParse(tokens[i + 1], out int operand))
                return null;
            if (op == '*')
            {
                checked
                {
                    terms[^1] *= operand;
                }
            }
            else
            {
                termOps.Add(op);
                terms.Add(operand);
            }
        }

        int result = terms[0];
        for (int i = 0; i < termOps.Count; i++)
        {
            checked
            {
                result = termOps[i] == '+' ? result + terms[i + 1] : result - terms[i + 1];
            }
        }

        return result;
    }

    private static string StripLineComment(string line)
    {
        int idx = line.IndexOf("//", StringComparison.Ordinal);
        return idx >= 0 ? line[..idx] : line;
    }

    private static int FindMatchingDelimiter(string text, int openIdx, char openChar, char closeChar)
    {
        int depth = 0;
        for (int i = openIdx; i < text.Length; i++)
        {
            char c = text[i];
            if (c == openChar)
                depth++;
            else if (c == closeChar && --depth == 0)
                return i;
        }

        return -1;
    }

    private static List<string> SplitTopLevel(string text)
    {
        var parts = new List<string>();
        var sb = new StringBuilder();
        int depth = 0;
        foreach (var c in text)
        {
            if (c == '(' || c == '[')
                depth++;
            else if (c == ')' || c == ']')
                depth--;
            if (c == ',' && depth == 0)
            {
                parts.Add(sb.ToString().Trim());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }

        if (sb.Length > 0)
            parts.Add(sb.ToString().Trim());
        return parts;
    }

    // ------------------------------------------------------------------
    // Frame sets (Frames.cs)
    // ------------------------------------------------------------------

    private static Dictionary<string, Dictionary<string, AtlasActionFrame>> ParseFrameSets(string source)
    {
        var frameSets = new Dictionary<string, Dictionary<string, AtlasActionFrame>>(StringComparer.Ordinal);
        AddInitializerFrameSet(frameSets, "DefaultNPC", source);
        AddInitializerFrameSet(frameSets, "DefaultMonster", source);
        AddPlayerFrameSet(frameSets, source);
        return frameSets;
    }

    private static void AddInitializerFrameSet(
        Dictionary<string, Dictionary<string, AtlasActionFrame>> frameSets, string setName, string source)
    {
        int start = source.IndexOf(setName + " = new FrameSet", StringComparison.Ordinal);
        if (start < 0)
        {
            Console.WriteLine($"[WARN] FrameSet {setName} not found in Frames.cs");
            return;
        }

        int open = source.IndexOf('{', start);
        int close = FindMatchingDelimiter(source, open, '{', '}');
        string body = source[(open + 1)..close];

        var frames = new Dictionary<string, AtlasActionFrame>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(
                     body,
                     @"\{\s*MirAction\.(\w+)\s*,\s*new Frame\(([^)]*)\)\s*(?:\{([^}]*)\})?\s*\}"))
        {
            frames[m.Groups[1].Value] = BuildFrame(m.Groups[2].Value, m.Groups[3].Value);
        }

        frameSets[setName] = frames;
    }

    private static void AddPlayerFrameSet(
        Dictionary<string, Dictionary<string, AtlasActionFrame>> frameSets, string source)
    {
        int start = source.IndexOf("Player = new FrameSet();", StringComparison.Ordinal);
        if (start < 0)
        {
            Console.WriteLine("[WARN] FrameSet Player not found in Frames.cs");
            return;
        }

        // Slice the "//Player" region only — earlier #endregion blocks belong to
        // other frame sets.
        int region = source.IndexOf("#region Player", start, StringComparison.Ordinal);
        int end = source.IndexOf("#endregion", region >= 0 ? region : start, StringComparison.Ordinal);
        string body = end > start ? source[start..end] : source[start..];

        var frames = new Dictionary<string, AtlasActionFrame>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(
                     body,
                     @"Player\.Add\(MirAction\.(\w+)\s*,\s*new Frame\(([^)]*)\)\s*(?:\{([^}]*)\})?\s*\)"))
        {
            frames[m.Groups[1].Value] = BuildFrame(m.Groups[2].Value, m.Groups[3].Value);
        }

        frameSets["Player"] = frames;
    }

    private static AtlasActionFrame BuildFrame(string argsText, string initializer)
    {
        var parts = argsText.Split(',').Select(p => p.Trim()).ToArray();
        int Get(int i) => i < parts.Length && int.TryParse(parts[i], out var v) ? v : 0;

        var frame = new AtlasActionFrame
        {
            Start = Get(0),
            Count = Get(1),
            Skip = Get(2),
            Interval = Get(3),
            EffectStart = Get(4),
            EffectCount = Get(5),
            EffectSkip = Get(6),
            EffectInterval = Get(7),
        };

        if (initializer.Contains("Reverse = true", StringComparison.Ordinal))
            frame.Reverse = true;
        if (initializer.Contains("Blend = false", StringComparison.Ordinal))
            frame.Blend = false;
        else if (initializer.Contains("Blend = true", StringComparison.Ordinal))
            frame.Blend = true;

        return frame;
    }
}
