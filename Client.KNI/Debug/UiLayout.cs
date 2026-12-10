using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.Json;
using Client.MirControls;
using Client.MirScenes;

namespace Client.Debug
{
    // Data-driven layout overrides. Positions/sizes are keyed by stable control
    // path (Scene/Type[n]/...), loaded from Layout/overrides.json next to the
    // config. Overrides are applied to scenes on construction and to controls
    // that appear later (dialogs created on demand).
    // The debug bridge's /move with save=1 records overrides into the same file.
    public static class UiLayout
    {
        public class Entry
        {
            public int? X { get; set; }
            public int? Y { get; set; }
            public int? W { get; set; }
            public int? H { get; set; }
            public int? I { get; set; }
        }

        static Dictionary<string, Entry> _overrides = new Dictionary<string, Entry>();
        static HashSet<MirControl> _applied = new HashSet<MirControl>();
        static string _filePath;
        static bool _loaded;

        static string FilePath =>
            _filePath ??= Path.Combine(Environment.CurrentDirectory, "Layout", "overrides.json");

        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (File.Exists(FilePath))
                {
                    var json = File.ReadAllText(FilePath);
                    _overrides = JsonSerializer.Deserialize<Dictionary<string, Entry>>(json)
                                 ?? new Dictionary<string, Entry>();
                    Console.WriteLine($"[UiLayout] loaded {_overrides.Count} overrides from {FilePath}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[UiLayout] load failed: " + ex.Message);
                _overrides = new Dictionary<string, Entry>();
            }
        }

        public static void Apply(MirScene scene)
        {
            Load();
            if (_overrides.Count == 0) return;
            WalkApply(scene, scene.GetType().Name);
        }

        // Called each tick from CMain. Applies overrides to controls that have
        // not been seen yet; re-walks periodically so dialogs created on demand
        // (message boxes, character dialogs) pick up their overrides too.
        static MirScene _lastScene;
        static int _tickCounter;

        public static void Tick(MirScene scene)
        {
            Load();
            if (_overrides.Count == 0) return;

            if (!ReferenceEquals(scene, _lastScene))
            {
                _lastScene = scene;
                _applied.Clear();
                WalkApply(scene, scene.GetType().Name);
                return;
            }

            bool pendingLeft;
            lock (_overrides)
            {
                pendingLeft = _applied.Count < _overrides.Count;
            }
            _tickCounter++;

            // walk every tick while overrides are still unapplied, otherwise
            // once a second to catch late-created dialogs
            if (pendingLeft || _tickCounter % 60 == 0)
                WalkApply(scene, scene.GetType().Name);
        }

        static void WalkApply(MirControl control, string path)
        {
            if (_overrides.TryGetValue(path, out var entry) && !_applied.Contains(control))
            {
                int x = entry.X ?? control.Location.X;
                int y = entry.Y ?? control.Location.Y;
                int w = entry.W ?? control.Size.Width;
                int h = entry.H ?? control.Size.Height;
                control.Location = new Point(x, y);
                control.Size = new Size(w, h);
                if (entry.I.HasValue && control is MirImageControl image)
                    image.Index = entry.I.Value;
                _applied.Add(control);
            }

            var counts = new Dictionary<string, int>();
            foreach (MirControl child in control.Controls)
            {
                string typeName = child.GetType().Name;
                counts.TryGetValue(typeName, out int ordinal);
                counts[typeName] = ordinal + 1;
                WalkApply(child, $"{path}/{typeName}[{ordinal}]");
            }
        }

        // Bridge support: record an override and persist the file.
        public static void SetOverride(string path, int? x, int? y, int? w, int? h, int? i = null)
        {
            Load();
            lock (_overrides)
            {
                if (!_overrides.TryGetValue(path, out var entry))
                    _overrides[path] = entry = new Entry();
                if (x.HasValue) entry.X = x;
                if (y.HasValue) entry.Y = y;
                if (w.HasValue) entry.W = w;
                if (h.HasValue) entry.H = h;
                if (i.HasValue) entry.I = i;
            }
            SaveFile();
        }

        public static void SaveFile()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                var options = new JsonSerializerOptions { WriteIndented = true };
                lock (_overrides)
                {
                    File.WriteAllText(FilePath, JsonSerializer.Serialize(_overrides, options));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[UiLayout] save failed: " + ex.Message);
            }
        }
    }
}
