using System.Text.Json;
using Shared.Assets;

namespace Client.MirGraphics
{
    /// <summary>
    /// Runtime for the data-driven entity catalog: loads
    /// <c>GameData/AssetsCompiled/catalogs/monsters.json</c> (an
    /// <see cref="EntityCatalogManifest"/>) so the renderer reads monster
    /// libraries, sound bases, action frame sets and attack effects from JSON
    /// instead of hardcoded C# switches.
    ///
    /// Pure lookup helper — when the catalog file is absent (compiled tier not
    /// built, or an entity is not catalogued) every Try method returns false
    /// and callers fall back to the legacy hardcoded behaviour, so the legacy
    /// tier stays fully functional.
    /// </summary>
    public static class DataDrivenEntityCatalog
    {
        private static EntityCatalogManifest _manifest;
        private static bool _loaded;

        public static string CatalogRoot =>
            Path.Combine(Settings.GameDataPath, "AssetsCompiled", "catalogs");

        public static string MonstersManifestPath => Path.Combine(CatalogRoot, "monsters.json");

        /// <summary>True once the catalog manifest is loaded and usable.</summary>
        public static bool Available
        {
            get { return EnsureLoaded(); }
        }

        /// <summary>
        /// Resolves a monster's catalog entry (library key, sound base, frame
        /// set key, attack effects) by its <see cref="Monster"/> enum value.
        /// </summary>
        public static bool TryGetMonster(Monster monster, out MonsterCatalogEntry entry)
        {
            return TryGetMonster((int)monster, out entry);
        }

        /// <summary>Resolves a monster catalog entry by its numeric monster id.</summary>
        public static bool TryGetMonster(int monsterId, out MonsterCatalogEntry entry)
        {
            entry = null;

            if (!EnsureLoaded() || _manifest.Monsters == null)
                return false;

            return _manifest.Monsters.TryGetValue(monsterId, out entry);
        }

        /// <summary>
        /// Resolves a named action frame set ("Walk", "Attack", ...) into its
        /// per-action <see cref="AtlasActionFrame"/> table.
        /// </summary>
        public static bool TryGetFrameSet(string name, out Dictionary<string, AtlasActionFrame> frames)
        {
            frames = null;

            if (!EnsureLoaded() || _manifest.FrameSets == null || string.IsNullOrEmpty(name))
                return false;

            return _manifest.FrameSets.TryGetValue(name, out frames);
        }

        /// <summary>
        /// Resolves the frame set a catalogued monster points at via its
        /// <see cref="MonsterCatalogEntry.FrameSetKey"/>.
        /// </summary>
        public static bool TryGetMonsterFrameSet(Monster monster, out Dictionary<string, AtlasActionFrame> frames)
        {
            frames = null;

            if (!TryGetMonster(monster, out MonsterCatalogEntry entry) ||
                string.IsNullOrEmpty(entry.FrameSetKey))
                return false;

            return TryGetFrameSet(entry.FrameSetKey, out frames);
        }

        /// <summary>Drops the loaded manifest so the next use reloads from disk.</summary>
        public static void Invalidate()
        {
            _manifest = null;
            _loaded = false;
        }

        private static bool EnsureLoaded()
        {
            if (_loaded)
                return _manifest != null;

            _loaded = true;

            try
            {
                if (!File.Exists(MonstersManifestPath))
                    return false;

                _manifest = JsonSerializer.Deserialize<EntityCatalogManifest>(
                    File.ReadAllBytes(MonstersManifestPath));
            }
            catch (Exception)
            {
                _manifest = null;
            }

            return _manifest != null;
        }
    }
}
