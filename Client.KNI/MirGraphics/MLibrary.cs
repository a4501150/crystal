using SlimDX;
using SlimDX.Direct3D9;
using System.IO.Compression;
using Frame = Client.MirObjects.Frame;
using Client.MirObjects;
using System.Text.RegularExpressions;
using Shared.Assets;
using XnaRectangle = Microsoft.Xna.Framework.Rectangle;
using XnaTexture2D = Microsoft.Xna.Framework.Graphics.Texture2D;

namespace Client.MirGraphics
{
    public static class Libraries
    {
        public static bool Loaded;
        public static int Count, Progress;

        public static readonly MLibrary
            ChrSel = new MLibrary(Settings.DataPath + "ChrSel"),
            Prguse = new MLibrary(Settings.DataPath + "Prguse"),
            Prguse2 = new MLibrary(Settings.DataPath + "Prguse2"),
            Prguse3 = new MLibrary(Settings.DataPath + "Prguse3"),
            UI_32bit = new MLibrary(Settings.DataPath + "UI_32bit"),
            BuffIcon = new MLibrary(Settings.DataPath + "BuffIcon"),
            Help = new MLibrary(Settings.DataPath + "Help"),
            MiniMap = new MLibrary(Settings.DataPath + "MMap"),
            MapLinkIcon = new MLibrary(Settings.DataPath + "MapLinkIcon"),
            Title = new MLibrary(Settings.DataPath + "Title"),
            MagIcon = new MLibrary(Settings.DataPath + "MagIcon"),
            MagIcon2 = new MLibrary(Settings.DataPath + "MagIcon2"),
            Magic = new MLibrary(Settings.DataPath + "Magic"),
            Magic2 = new MLibrary(Settings.DataPath + "Magic2"),
            Magic3 = new MLibrary(Settings.DataPath + "Magic3"),
            Effect = new MLibrary(Settings.DataPath + "Effect"),
            MagicC = new MLibrary(Settings.DataPath + "MagicC"),
            GuildSkill = new MLibrary(Settings.DataPath + "GuildSkill"),
            Weather = new MLibrary(Settings.DataPath + "Weather");

        public static readonly MLibrary
            Background = new MLibrary(Settings.DataPath + "Background");


        public static readonly MLibrary
            Dragon = new MLibrary(Settings.DataPath + "Dragon");

        //Map
        public static readonly MLibrary[] MapLibs = new MLibrary[400];

        //Items
        public static readonly MLibrary
            Items = new MLibrary(Settings.DataPath + "Items"),
            StateItems = new MLibrary(Settings.DataPath + "StateItem"),
            FloorItems = new MLibrary(Settings.DataPath + "DNItems"),
            Items_Tooltip_32bit = new MLibrary(Settings.DataPath + "Items_Tooltip_32bit");

        //Deco
        public static readonly MLibrary
            Deco = new MLibrary(Settings.DataPath + "Deco");

        public static MLibrary[] CArmours,
                                          CWeapons,
										  CWeaponEffect,
										  CHair,
                                          CHumEffect,
                                          AArmours,
                                          AWeaponsL,
                                          AWeaponsR,
                                          AHair,
                                          AHumEffect,
                                          ARArmours,
                                          ARWeapons,
                                          ARWeaponsS,
                                          ARHair,
                                          ARHumEffect,
                                          Monsters,
                                          Gates,
                                          Flags,
                                          Siege,
                                          Mounts,
                                          NPCs,
                                          Fishing,
                                          Pets,
                                          Transform,
                                          TransformMounts,
                                          TransformEffect,
                                          TransformWeaponEffect;

        static Libraries()
        {
            //Wiz/War/Tao
            InitLibrary(ref CArmours, Settings.CArmourPath, "00");
            InitLibrary(ref CHair, Settings.CHairPath, "00");
            InitLibrary(ref CWeapons, Settings.CWeaponPath, "00");
            InitLibrary(ref CWeaponEffect, Settings.CWeaponEffectPath, "00");
            InitLibrary(ref CHumEffect, Settings.CHumEffectPath, "00");

            //Assassin
            InitLibrary(ref AArmours, Settings.AArmourPath, "00");
            InitLibrary(ref AHair, Settings.AHairPath, "00");
            InitLibrary(ref AWeaponsL, Settings.AWeaponPath, "00", " L");
            InitLibrary(ref AWeaponsR, Settings.AWeaponPath, "00", " R");
            InitLibrary(ref AHumEffect, Settings.AHumEffectPath, "00");

            //Archer
            InitLibrary(ref ARArmours, Settings.ARArmourPath, "00");
            InitLibrary(ref ARHair, Settings.ARHairPath, "00");
            InitLibrary(ref ARWeapons, Settings.ARWeaponPath, "00");
            InitLibrary(ref ARWeaponsS, Settings.ARWeaponPath, "00", " S");
            InitLibrary(ref ARHumEffect, Settings.ARHumEffectPath, "00");

            //Other
            InitLibrary(ref Monsters, Settings.MonsterPath, "000");
            InitLibrary(ref Gates, Settings.GatePath, "00");
            InitLibrary(ref Flags, Settings.FlagPath, "00");
            InitLibrary(ref Siege, Settings.SiegePath, "00");
            InitLibrary(ref NPCs, Settings.NPCPath, "00");
            InitLibrary(ref Mounts, Settings.MountPath, "00");
            InitLibrary(ref Fishing, Settings.FishingPath, "00");
            InitLibrary(ref Pets, Settings.PetsPath, "00");
            InitLibrary(ref Transform, Settings.TransformPath, "00");
            InitLibrary(ref TransformMounts, Settings.TransformMountsPath, "00");
            InitLibrary(ref TransformEffect, Settings.TransformEffectPath, "00");
            InitLibrary(ref TransformWeaponEffect, Settings.TransformWeaponEffectPath, "00");

            #region Maplibs
            //wemade mir2 (allowed from 0-99)
            MapLibs[0] = new MLibrary(Settings.DataPath + "Map/WemadeMir2/Tiles");
            MapLibs[1] = new MLibrary(Settings.DataPath + "Map/WemadeMir2/Smtiles");
            MapLibs[2] = new MLibrary(Settings.DataPath + "Map/WemadeMir2/Objects");
            for (int i = 2; i < 28; i++)
            {
                MapLibs[i + 1] = new MLibrary(Settings.DataPath + "Map/WemadeMir2/Objects" + i.ToString());
            }
            MapLibs[90] = new MLibrary(Settings.DataPath + "Map/WemadeMir2/Objects_32bit");

            //shanda mir2 (allowed from 100-199)
            MapLibs[100] = new MLibrary(Settings.DataPath + "Map/ShandaMir2/Tiles");
            for (int i = 1; i < 10; i++)
            {
                MapLibs[100 + i] = new MLibrary(Settings.DataPath + "Map/ShandaMir2/Tiles" + (i + 1));
            }
            MapLibs[110] = new MLibrary(Settings.DataPath + "Map/ShandaMir2/SmTiles");
            for (int i = 1; i < 10; i++)
            {
                MapLibs[110 + i] = new MLibrary(Settings.DataPath + "Map/ShandaMir2/SmTiles" + (i + 1));
            }
            MapLibs[120] = new MLibrary(Settings.DataPath + "Map/ShandaMir2/Objects");
            for (int i = 1; i < 31; i++)
            {
                MapLibs[120 + i] = new MLibrary(Settings.DataPath + "Map/ShandaMir2/Objects" + (i + 1));
            }
            MapLibs[190] = new MLibrary(Settings.DataPath + "Map/ShandaMir2/AniTiles1");
            //wemade mir3 (allowed from 200-299)
            string[] Mapstate = { "", "wood/", "sand/", "snow/", "forest/"};
            for (int i = 0; i < Mapstate.Length; i++)
            {
                MapLibs[200 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Tilesc");
                MapLibs[201 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Tiles30c");
                MapLibs[202 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Tiles5c");
                MapLibs[203 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Smtilesc");
                MapLibs[204 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Housesc");
                MapLibs[205 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Cliffsc");
                MapLibs[206 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Dungeonsc");
                MapLibs[207 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Innersc");
                MapLibs[208 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Furnituresc");
                MapLibs[209 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Wallsc");
                MapLibs[210 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "smObjectsc");
                MapLibs[211 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Animationsc");
                MapLibs[212 +(i*15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Object1c");
                MapLibs[213 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/WemadeMir3/" + Mapstate[i] + "Object2c");
            }
            Mapstate = new string[] { "", "wood", "sand", "snow", "forest"};
            //shanda mir3 (allowed from 300-399)
            for (int i = 0; i < Mapstate.Length; i++)
            {
                MapLibs[300 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Tilesc" + Mapstate[i]);
                MapLibs[301 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Tiles30c" + Mapstate[i]);
                MapLibs[302 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Tiles5c" + Mapstate[i]);
                MapLibs[303 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Smtilesc" + Mapstate[i]);
                MapLibs[304 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Housesc" + Mapstate[i]);
                MapLibs[305 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Cliffsc" + Mapstate[i]);
                MapLibs[306 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Dungeonsc" + Mapstate[i]);
                MapLibs[307 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Innersc" + Mapstate[i]);
                MapLibs[308 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Furnituresc" + Mapstate[i]);
                MapLibs[309 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Wallsc" + Mapstate[i]);
                MapLibs[310 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "smObjectsc" + Mapstate[i]);
                MapLibs[311 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Animationsc" + Mapstate[i]);
                MapLibs[312 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Object1c" + Mapstate[i]);
                MapLibs[313 + (i * 15)] = new MLibrary(Settings.DataPath + "Map/ShandaMir3/" + "Object2c" + Mapstate[i]);
            }
            #endregion

            LoadLibraries();

            Thread thread = new Thread(LoadGameLibraries) { IsBackground = true };
            thread.Start();
        }

        static void InitLibrary(ref MLibrary[] library, string path, string toStringValue, string suffix = "")
        {
            // Settings paths use Windows separators; normalize for the host OS
            path = path.Replace('/', System.IO.Path.DirectorySeparatorChar);

            int maxIndex = 0;

            if (Directory.Exists(path))
            {
                foreach (string file in Directory.GetFiles(path, "*" + suffix + MLibrary.Extention, SearchOption.TopDirectoryOnly))
                {
                    var match = Regex.Match(Path.GetFileName(file), @"\d+");
                    if (match.Success && int.TryParse(match.Value, out int num) && num > maxIndex)
                        maxIndex = num;
                }
            }

            // Also discover libraries from compiled atlases so the client works even without raw .Lib files.
            string subKey = AssetLibraryResolver.NormalizeKey(path);
            if (!string.IsNullOrEmpty(subKey))
            {
                string atlasDir = Path.Combine(AssetLibraryResolver.AtlasRoot, subKey.Replace('/', Path.DirectorySeparatorChar));
                if (Directory.Exists(atlasDir))
                {
                    foreach (string dir in Directory.GetDirectories(atlasDir))
                    {
                        string name = Path.GetFileName(dir);
                        if (!string.IsNullOrEmpty(suffix) && !name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                            continue;
                        var match = Regex.Match(name, @"\d+");
                        if (match.Success && int.TryParse(match.Value, out int num) && num > maxIndex)
                            maxIndex = num;
                    }
                }
            }

            var count = maxIndex + 1;

            library = new MLibrary[count];

            for (int i = 0; i < count; i++)
            {
                library[i] = new MLibrary(path + i.ToString(toStringValue) + suffix);
            }
        }

        static void LoadLibraries()
        {
            ChrSel.Initialize();
            Progress++;

            Prguse.Initialize();
            Progress++;

            Prguse2.Initialize();
            Progress++;

            Prguse3.Initialize();
            Progress++;

            UI_32bit.Initialize();
            Progress++;

            Title.Initialize();
            Progress++;
        }

        private static void LoadGameLibraries()
        {
            Count = MapLibs.Length + Monsters.Length + Gates.Length + Flags.Length + Siege.Length + NPCs.Length + CArmours.Length +
                CHair.Length + CWeapons.Length + CWeaponEffect.Length + AArmours.Length + AHair.Length + AWeaponsL.Length + AWeaponsR.Length +
                ARArmours.Length + ARHair.Length + ARWeapons.Length + ARWeaponsS.Length +
                CHumEffect.Length + AHumEffect.Length + ARHumEffect.Length + Mounts.Length + Fishing.Length + Pets.Length +
                Transform.Length + TransformMounts.Length + TransformEffect.Length + TransformWeaponEffect.Length + 19;

            Dragon.Initialize();
            Progress++;

            BuffIcon.Initialize();
            Progress++;

            Help.Initialize();
            Progress++;

            MiniMap.Initialize();
            Progress++;
            MapLinkIcon.Initialize();
            Progress++;

            MagIcon.Initialize();
            Progress++;
            MagIcon2.Initialize();
            Progress++;

            Magic.Initialize();
            Progress++;
            Magic2.Initialize();
            Progress++;
            Magic3.Initialize();
            Progress++;
            MagicC.Initialize();
            Progress++;

            Effect.Initialize();
            Progress++;

            Weather.Initialize();
            Progress++;

            GuildSkill.Initialize();
            Progress++;

            Background.Initialize();
            Progress++;

            Deco.Initialize();
            Progress++;

            Items.Initialize();
            Progress++;
            StateItems.Initialize();
            Progress++;
            FloorItems.Initialize();
            Progress++;
            Items_Tooltip_32bit.Initialize();
            Progress++;

            for (int i = 0; i < MapLibs.Length; i++)
            {
                if (MapLibs[i] == null)
                    MapLibs[i] = new MLibrary("");
                else
                    MapLibs[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < Monsters.Length; i++)
            {
                Monsters[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < Gates.Length; i++)
            {
                Gates[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < Flags.Length; i++)
            {
                Flags[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < Siege.Length; i++)
            {
                Siege[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < NPCs.Length; i++)
            {
                NPCs[i].Initialize();
                Progress++;
            }


            for (int i = 0; i < CArmours.Length; i++)
            {
                CArmours[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < CHair.Length; i++)
            {
                CHair[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < CWeapons.Length; i++)
            {
                CWeapons[i].Initialize();
                Progress++;
            }

			for (int i = 0; i < CWeaponEffect.Length; i++)
			{
				CWeaponEffect[i].Initialize();
				Progress++;
			}

			for (int i = 0; i < AArmours.Length; i++)
            {
                AArmours[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < AHair.Length; i++)
            {
                AHair[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < AWeaponsL.Length; i++)
            {
                AWeaponsL[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < AWeaponsR.Length; i++)
            {
                AWeaponsR[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < ARArmours.Length; i++)
            {
                ARArmours[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < ARHair.Length; i++)
            {
                ARHair[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < ARWeapons.Length; i++)
            {
                ARWeapons[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < ARWeaponsS.Length; i++)
            {
                ARWeaponsS[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < CHumEffect.Length; i++)
            {
                CHumEffect[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < AHumEffect.Length; i++)
            {
                AHumEffect[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < ARHumEffect.Length; i++)
            {
                ARHumEffect[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < Mounts.Length; i++)
            {
                Mounts[i].Initialize();
                Progress++;
            }


            for (int i = 0; i < Fishing.Length; i++)
            {
                Fishing[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < Pets.Length; i++)
            {
                Pets[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < Transform.Length; i++)
            {
                Transform[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < TransformEffect.Length; i++)
            {
                TransformEffect[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < TransformWeaponEffect.Length; i++)
            {
                TransformWeaponEffect[i].Initialize();
                Progress++;
            }

            for (int i = 0; i < TransformMounts.Length; i++)
            {
                TransformMounts[i].Initialize();
                Progress++;
            }
            
            Loaded = true;
            Console.WriteLine($"[Libraries] Ready: {MLibrary.AtlasBackedCount} compiled WebP atlases, {MLibrary.LegacyLibCount} legacy .Lib fallback");
        }

    }

    public sealed class MLibrary
    {
        public const string Extention = ".Lib";
        public const int LibVersion = 3;

        private static int _atlasBackedCount;
        private static int _legacyLibCount;
        public static int AtlasBackedCount => Volatile.Read(ref _atlasBackedCount);
        public static int LegacyLibCount => Volatile.Read(ref _legacyLibCount);

        private readonly string _fileName;
        private readonly object _initLock = new object();

        private AtlasLibrary _atlas;
        private Size[] _atlasTrueSizes;
        private bool _hasSkinOverrides;

        private MImage[] _images;
        private FrameSet _frames;
        private int[] _indexList;
        private int _count;
        private volatile bool _initialized;

        private BinaryReader _reader;
        private FileStream _fStream;

        public FrameSet Frames
        {
            get
            {
                if (!_initialized) Initialize();
                return _frames;
            }
        }

        public MLibrary(string filename)
        {
            // paths built from Settings use Windows separators; normalize for the host OS
            filename = filename.Replace('/', System.IO.Path.DirectorySeparatorChar);
            _fileName = string.IsNullOrWhiteSpace(filename) ? string.Empty : Path.ChangeExtension(filename, Extention);
        }

        public void Initialize()
        {
            if (_initialized)
                return;

            lock (_initLock)
            {
                if (_initialized)
                    return;

                if (string.IsNullOrWhiteSpace(_fileName))
                {
                    _initialized = true;
                    return;
                }

                // Prefer compiled 2x HD WebP atlases (GameData/AssetsCompiled/atlases) over raw .Lib streams.
                if (AssetLibraryResolver.TryGetAtlas(_fileName, out AtlasLibrary atlas))
                {
                    _atlas = atlas;
                    _count = atlas.Count;
                    _atlasTrueSizes = new Size[_count];
                    _hasSkinOverrides = SkinOverrides.HasAnyForLibrary(_fileName);

                    Dictionary<string, AtlasActionFrame> embedded = atlas.EmbeddedFrameSet;
                    if (embedded != null && embedded.Count > 0)
                    {
                        var fs = new FrameSet();
                        foreach (var kv in embedded)
                        {
                            if (!Enum.TryParse<MirAction>(kv.Key, ignoreCase: true, out MirAction action))
                                continue;
                            AtlasActionFrame af = kv.Value;
                            fs[action] = new Frame(af.Start, af.Count, af.Skip, af.Interval,
                                af.EffectStart, af.EffectCount, af.EffectSkip, af.EffectInterval)
                            {
                                Reverse = af.Reverse,
                                Blend = af.Blend,
                            };
                        }
                        if (fs.Count > 0)
                            _frames = fs;
                    }

                    Interlocked.Increment(ref _atlasBackedCount);
                    _initialized = true;
                    return;
                }

                if (!File.Exists(_fileName))
                {
                    _initialized = true;
                    return;
                }

                try
                {
                    _fStream = new FileStream(_fileName, FileMode.Open, FileAccess.Read);
                    _reader = new BinaryReader(_fStream);
                    int currentVersion = _reader.ReadInt32();
                    if (currentVersion < 2)
                    {
                        System.Windows.Forms.MessageBox.Show("Wrong version, expecting lib version: " + LibVersion.ToString() + " found version: " + currentVersion.ToString() + ".", _fileName, System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error, System.Windows.Forms.MessageBoxDefaultButton.Button1);
                        System.Windows.Forms.Application.Exit();
                        _initialized = true;
                        return;
                    }
                    _count = _reader.ReadInt32();

                    int frameSeek = 0;
                    if (currentVersion >= 3)
                    {
                        frameSeek = _reader.ReadInt32();
                    }

                    _images = new MImage[_count];
                    _indexList = new int[_count];

                    for (int i = 0; i < _count; i++)
                        _indexList[i] = _reader.ReadInt32();

                    if (currentVersion >= 3)
                    {
                        _fStream.Seek(frameSeek, SeekOrigin.Begin);

                        var frameCount = _reader.ReadInt32();

                        if (frameCount > 0)
                        {
                            _frames = new FrameSet();
                            for (int i = 0; i < frameCount; i++)
                            {
                                _frames.Add((MirAction)_reader.ReadByte(), new Frame(_reader));
                            }
                        }
                    }

                    Interlocked.Increment(ref _legacyLibCount);
                    _initialized = true;
                }
                catch (Exception)
                {
                    _initialized = false;
                    throw;
                }
            }
        }

        private bool TryResolveAtlas(int index,
            out XnaTexture2D texture,
            out XnaRectangle srcRect,
            out Point offset,
            out Size logicalSize,
            out float pixelScale)
        {
            texture = null;
            srcRect = XnaRectangle.Empty;
            offset = Point.Empty;
            logicalSize = Size.Empty;
            pixelScale = 1f;

            if (_atlas == null)
                return false;

            if (_hasSkinOverrides &&
                SkinOverrides.TryGetAtlasOverride(_fileName, index, out XnaTexture2D skinTex, out int skinW, out int skinH))
            {
                texture = skinTex;
                srcRect = new XnaRectangle(0, 0, skinW, skinH);
                offset = _atlas.GetOffSet(index);
                logicalSize = new Size(skinW, skinH);
                pixelScale = 1f;
                return skinW > 0 && skinH > 0;
            }

            if (!_atlas.TryGetTextureRegion(index, out texture, out srcRect, out offset, out pixelScale))
                return false;

            logicalSize = _atlas.GetSize(index);
            return logicalSize.Width > 0 && logicalSize.Height > 0;
        }

        private bool AtlasVisiblePixelExact(int index, Point p)
        {
            if (_hasSkinOverrides &&
                SkinOverrides.TryGetAtlasOverrideAlpha(_fileName, index, out byte[] skinAlpha, out int sw, out int sh))
            {
                if (p.X < 0 || p.Y < 0 || p.X >= sw || p.Y >= sh)
                    return false;
                return skinAlpha[p.Y * sw + p.X] != 0;
            }

            return _atlas.VisiblePixel(index, p.X, p.Y);
        }

        // Raw atlas region of a whole frame — lets custom draw code build
        // 9-slice sub-rects (e.g. OrnatePanel stretched edge strips).
        internal bool TryGetAtlasFrameRegion(int index, out XnaTexture2D texture, out XnaRectangle frameRect, out float pixelScale)
        {
            texture = null;
            frameRect = XnaRectangle.Empty;
            pixelScale = 1f;
            return TryResolveAtlas(index, out texture, out frameRect, out _, out _, out pixelScale);
        }

        private bool CheckImage(int index)
        {
            if (!_initialized)
                Initialize();

            if (_images == null || index < 0 || index >= _images.Length)
                return false;

            if (_images[index] == null)
            {
                _fStream.Position = _indexList[index];
                _images[index] = new MImage(_reader);
            }
            MImage mi = _images[index];
            if (!mi.TextureValid)
            {
                if ((mi.Width == 0) || (mi.Height == 0))
                    return false;
                _fStream.Seek(_indexList[index] + 17, SeekOrigin.Begin);
                mi.CreateTexture(_reader, SkinOverrides.Load(_fileName, index, mi.Width, mi.Height));
            }

            return true;
        }

        public Point GetOffSet(int index)
        {
            if (!_initialized) Initialize();

            if (_atlas != null)
                return _atlas.GetOffSet(index);

            if (_images == null || index < 0 || index >= _images.Length)
                return Point.Empty;

            if (_images[index] == null)
            {
                _fStream.Seek(_indexList[index], SeekOrigin.Begin);
                _images[index] = new MImage(_reader);
            }

            return new Point(_images[index].X, _images[index].Y);
        }
        public Size GetSize(int index)
        {
            if (!_initialized) Initialize();

            if (_atlas != null)
            {
                if (_hasSkinOverrides &&
                    SkinOverrides.TryGetAtlasOverride(_fileName, index, out _, out int sw, out int sh))
                    return new Size(sw, sh);
                return _atlas.GetSize(index);
            }

            if (_images == null || index < 0 || index >= _images.Length)
                return Size.Empty;

            if (_images[index] == null)
            {
                _fStream.Seek(_indexList[index], SeekOrigin.Begin);
                _images[index] = new MImage(_reader);
            }

            return new Size(_images[index].Width, _images[index].Height);
        }
        public Size GetTrueSize(int index)
        {
            if (!_initialized)
                Initialize();

            if (_atlas != null)
            {
                if (index < 0 || _atlasTrueSizes == null || index >= _atlasTrueSizes.Length)
                    return Size.Empty;

                if (!_atlasTrueSizes[index].IsEmpty)
                    return _atlasTrueSizes[index];

                Size size = GetSize(index);
                if (size.Width <= 0 || size.Height <= 0)
                    return Size.Empty;

                int l = 0, t = 0, r = size.Width, b = size.Height;

                bool visible = false;
                for (int x = 0; x < r; x++)
                {
                    for (int y = 0; y < b; y++)
                    {
                        if (!AtlasVisiblePixelExact(index, new Point(x, y))) continue;
                        visible = true;
                        break;
                    }
                    if (!visible) continue;
                    l = x;
                    break;
                }

                visible = false;
                for (int y = 0; y < b; y++)
                {
                    for (int x = l; x < r; x++)
                    {
                        if (!AtlasVisiblePixelExact(index, new Point(x, y))) continue;
                        visible = true;
                        break;
                    }
                    if (!visible) continue;
                    t = y;
                    break;
                }

                visible = false;
                for (int x = r - 1; x >= l; x--)
                {
                    for (int y = 0; y < b; y++)
                    {
                        if (!AtlasVisiblePixelExact(index, new Point(x, y))) continue;
                        visible = true;
                        break;
                    }
                    if (!visible) continue;
                    r = x + 1;
                    break;
                }

                visible = false;
                for (int y = b - 1; y >= t; y--)
                {
                    for (int x = l; x < r; x++)
                    {
                        if (!AtlasVisiblePixelExact(index, new Point(x, y))) continue;
                        visible = true;
                        break;
                    }
                    if (!visible) continue;
                    b = y + 1;
                    break;
                }

                Size trueSize = Rectangle.FromLTRB(l, t, r, b).Size;
                _atlasTrueSizes[index] = trueSize;
                return trueSize;
            }

            if (_images == null || index < 0 || index >= _images.Length)
                return Size.Empty;

            if (_images[index] == null)
            {
                _fStream.Position = _indexList[index];
                _images[index] = new MImage(_reader);
            }
            MImage mi = _images[index];
            if (mi.TrueSize.IsEmpty)
            {
                if (!mi.TextureValid)
                {
                    if ((mi.Width == 0) || (mi.Height == 0))
                        return Size.Empty;

                    _fStream.Seek(_indexList[index] + 17, SeekOrigin.Begin);
                    mi.CreateTexture(_reader, SkinOverrides.Load(_fileName, index, mi.Width, mi.Height));
                }
                return mi.GetTrueSize();
            }
            return mi.TrueSize;
        }

        public void Draw(int index, int x, int y)
        {
            if (x >= Settings.ScreenWidth || y >= Settings.ScreenHeight)
                return;

            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (!TryResolveAtlas(index, out XnaTexture2D tex, out XnaRectangle src, out _, out Size sz, out float ps))
                    return;
                if (x + sz.Width < 0 || y + sz.Height < 0)
                    return;

                DXManager.DrawAtlas(tex, src, new XnaRectangle(x, y, sz.Width, sz.Height), Color.White, 1f, ps > 1.01f);
                return;
            }

            if (!CheckImage(index))
                return;

            MImage mi = _images[index];

            if (x + mi.Width < 0 || y + mi.Height < 0)
                return;


            DXManager.Draw(mi.Image, new Rectangle(0, 0, mi.Width, mi.Height), new Vector3((float)x, (float)y, 0.0F), Color.White);

            mi.CleanTime = CMain.Time + Settings.CleanDelay;
        }
        public void Draw(int index, Point point, Color colour, bool offSet = false)
        {
            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (!TryResolveAtlas(index, out XnaTexture2D tex, out XnaRectangle src, out Point off, out Size sz, out float ps))
                    return;
                if (offSet) point.Offset(off.X, off.Y);
                if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + sz.Width < 0 || point.Y + sz.Height < 0)
                    return;

                DXManager.DrawAtlas(tex, src, new XnaRectangle(point.X, point.Y, sz.Width, sz.Height), colour, 1f, ps > 1.01f);
                return;
            }

            if (!CheckImage(index))
                return;

            MImage mi = _images[index];

            if (offSet) point.Offset(mi.X, mi.Y);

            if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + mi.Width < 0 || point.Y + mi.Height < 0)
                return;

            DXManager.Draw(mi.Image, new Rectangle(0, 0, mi.Width, mi.Height), new Vector3((float)point.X, (float)point.Y, 0.0F), colour);

            mi.CleanTime = CMain.Time + Settings.CleanDelay;
        }

        public void Draw(int index, Point point, Color colour, bool offSet, float opacity)
        {
            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (!TryResolveAtlas(index, out XnaTexture2D tex, out XnaRectangle src, out Point off, out Size sz, out float ps))
                    return;
                if (offSet) point.Offset(off.X, off.Y);
                if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + sz.Width < 0 || point.Y + sz.Height < 0)
                    return;

                DXManager.DrawAtlas(tex, src, new XnaRectangle(point.X, point.Y, sz.Width, sz.Height), colour, opacity, ps > 1.01f);
                return;
            }

            if (!CheckImage(index))
                return;

            MImage mi = _images[index];

            if (offSet) point.Offset(mi.X, mi.Y);

            if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + mi.Width < 0 || point.Y + mi.Height < 0)
                return;

            DXManager.DrawOpaque(mi.Image, new Rectangle(0, 0, mi.Width, mi.Height), new Vector3((float)point.X, (float)point.Y, 0.0F), colour, opacity); 

            mi.CleanTime = CMain.Time + Settings.CleanDelay;
        }

        public void DrawBlend(int index, Point point, Color colour, bool offSet = false, float rate = 1)
        {
            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (!TryResolveAtlas(index, out XnaTexture2D tex, out XnaRectangle src, out Point off, out Size sz, out float ps))
                    return;
                if (offSet) point.Offset(off.X, off.Y);
                if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + sz.Width < 0 || point.Y + sz.Height < 0)
                    return;

                bool prevBlend = DXManager.Blending;
                float prevRate = DXManager.BlendingRate;
                DXManager.SetBlend(true, rate);
                DXManager.DrawAtlas(tex, src, new XnaRectangle(point.X, point.Y, sz.Width, sz.Height), colour, 1f, ps > 1.01f);
                DXManager.SetBlend(prevBlend, prevRate);
                return;
            }

            if (!CheckImage(index))
                return;

            MImage mi = _images[index];

            if (offSet) point.Offset(mi.X, mi.Y);

            if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + mi.Width < 0 || point.Y + mi.Height < 0)
                return;

            bool oldBlend = DXManager.Blending;
            DXManager.SetBlend(true, rate);

            DXManager.Draw(mi.Image, new Rectangle(0, 0, mi.Width, mi.Height), new Vector3((float)point.X, (float)point.Y, 0.0F), colour);

            DXManager.SetBlend(oldBlend);
            mi.CleanTime = CMain.Time + Settings.CleanDelay;
        }
        public void Draw(int index, Rectangle section, Point point, Color colour, bool offSet)
        {
            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (!TryResolveAtlas(index, out XnaTexture2D tex, out XnaRectangle baseSrc, out Point off, out Size sz, out float ps))
                    return;
                if (offSet) point.Offset(off.X, off.Y);
                if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + sz.Width < 0 || point.Y + sz.Height < 0)
                    return;

                if (section.Right > sz.Width)
                    section.Width -= section.Right - sz.Width;
                if (section.Bottom > sz.Height)
                    section.Height -= section.Bottom - sz.Height;
                if (section.Width <= 0 || section.Height <= 0)
                    return;

                XnaRectangle subSrc = SliceAtlasRect(baseSrc, section, ps);
                DXManager.DrawAtlas(tex, subSrc, new XnaRectangle(point.X, point.Y, section.Width, section.Height), colour, 1f, ps > 1.01f);
                return;
            }

            if (!CheckImage(index))
                return;

            MImage mi = _images[index];

            if (offSet) point.Offset(mi.X, mi.Y);


            if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + mi.Width < 0 || point.Y + mi.Height < 0)
                return;

            if (section.Right > mi.Width)
                section.Width -= section.Right - mi.Width;

            if (section.Bottom > mi.Height)
                section.Height -= section.Bottom - mi.Height;

            DXManager.Draw(mi.Image, section, new Vector3((float)point.X, (float)point.Y, 0.0F), colour);

            mi.CleanTime = CMain.Time + Settings.CleanDelay;
        }
        public void Draw(int index, Rectangle section, Point point, Color colour, float opacity)
        {
            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (!TryResolveAtlas(index, out XnaTexture2D tex, out XnaRectangle baseSrc, out _, out Size sz, out float ps))
                    return;
                if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + sz.Width < 0 || point.Y + sz.Height < 0)
                    return;

                if (section.Right > sz.Width)
                    section.Width -= section.Right - sz.Width;
                if (section.Bottom > sz.Height)
                    section.Height -= section.Bottom - sz.Height;
                if (section.Width <= 0 || section.Height <= 0)
                    return;

                XnaRectangle subSrc = SliceAtlasRect(baseSrc, section, ps);
                DXManager.DrawAtlas(tex, subSrc, new XnaRectangle(point.X, point.Y, section.Width, section.Height), colour, opacity, ps > 1.01f);
                return;
            }

            if (!CheckImage(index))
                return;

            MImage mi = _images[index];


            if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + mi.Width < 0 || point.Y + mi.Height < 0)
                return;

            if (section.Right > mi.Width)
                section.Width -= section.Right - mi.Width;

            if (section.Bottom > mi.Height)
                section.Height -= section.Bottom - mi.Height;

            DXManager.DrawOpaque(mi.Image, section, new Vector3((float)point.X, (float)point.Y, 0.0F), colour, opacity); 

            mi.CleanTime = CMain.Time + Settings.CleanDelay;
        }
        public void Draw(int index, Point point, Size size, Color colour)
        {
            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (size.Width <= 0 || size.Height <= 0)
                    return;
                if (!TryResolveAtlas(index, out XnaTexture2D tex, out XnaRectangle src, out _, out _, out _))
                    return;
                if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + size.Width < 0 || point.Y + size.Height < 0)
                    return;

                DXManager.DrawAtlas(tex, src, new XnaRectangle(point.X, point.Y, size.Width, size.Height), colour, 1f, useLinear: true);
                return;
            }

            if (!CheckImage(index))
                return;

            MImage mi = _images[index];

            if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + size.Width < 0 || point.Y + size.Height < 0)
                return;

            float scaleX = (float)size.Width / mi.Width;
            float scaleY = (float)size.Height / mi.Height;

            if (scaleX <= 0 || scaleY <= 0)
                return;

            DXManager.DrawScaled(mi.Image, new Rectangle(0, 0, mi.Width, mi.Height), point, size, colour);

            mi.CleanTime = CMain.Time + Settings.CleanDelay;
        }

        public void DrawTinted(int index, Point point, Color colour, Color Tint, bool offSet = false)
        {
            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (!TryResolveAtlas(index, out XnaTexture2D tex, out XnaRectangle src, out Point off, out Size sz, out float ps))
                    return;
                if (offSet) point.Offset(off.X, off.Y);
                if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + sz.Width < 0 || point.Y + sz.Height < 0)
                    return;

                var dest = new XnaRectangle(point.X, point.Y, sz.Width, sz.Height);
                DXManager.DrawAtlas(tex, src, dest, colour, 1f, ps > 1.01f);

                if (_atlas.TryGetMaskTextureRegion(index, out XnaTexture2D maskTex, out XnaRectangle maskSrc, out _, out float maskPs))
                {
                    DXManager.DrawAtlas(maskTex, maskSrc, dest, Tint, 1f, maskPs > 1.01f);
                }
                return;
            }

            if (!CheckImage(index))
                return;

            MImage mi = _images[index];

            if (offSet) point.Offset(mi.X, mi.Y);

            if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + mi.Width < 0 || point.Y + mi.Height < 0)
                return;

            DXManager.Draw(mi.Image, new Rectangle(0, 0, mi.Width, mi.Height), new Vector3((float)point.X, (float)point.Y, 0.0F), colour);

            if (mi.HasMask)
            {
                DXManager.Draw(mi.MaskImage, new Rectangle(0, 0, mi.Width, mi.Height), new Vector3((float)point.X, (float)point.Y, 0.0F), Tint);
            }

            mi.CleanTime = CMain.Time + Settings.CleanDelay;
        }

        public void DrawUp(int index, int x, int y)
        {
            if (x >= Settings.ScreenWidth)
                return;

            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (!TryResolveAtlas(index, out XnaTexture2D tex, out XnaRectangle src, out _, out Size sz, out float ps))
                    return;
                y -= sz.Height;
                if (y >= Settings.ScreenHeight || x + sz.Width < 0 || y + sz.Height < 0)
                    return;

                DXManager.DrawAtlas(tex, src, new XnaRectangle(x, y, sz.Width, sz.Height), Color.White, 1f, ps > 1.01f);
                return;
            }

            if (!CheckImage(index))
                return;

            MImage mi = _images[index];
            y -= mi.Height;
            if (y >= Settings.ScreenHeight)
                return;
            if (x + mi.Width < 0 || y + mi.Height < 0)
                return;

            DXManager.Draw(mi.Image, new Rectangle(0, 0, mi.Width, mi.Height), new Vector3(x, y, 0.0F), Color.White);

            mi.CleanTime = CMain.Time + Settings.CleanDelay;
        }
        public void DrawUpBlend(int index, Point point)
        {
            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (!TryResolveAtlas(index, out XnaTexture2D tex, out XnaRectangle src, out _, out Size sz, out float ps))
                    return;
                point.Y -= sz.Height;
                if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + sz.Width < 0 || point.Y + sz.Height < 0)
                    return;

                bool prevBlend = DXManager.Blending;
                float prevRate = DXManager.BlendingRate;
                DXManager.SetBlend(true, 1f);
                DXManager.DrawAtlas(tex, src, new XnaRectangle(point.X, point.Y, sz.Width, sz.Height), Color.White, 1f, ps > 1.01f);
                DXManager.SetBlend(prevBlend, prevRate);
                return;
            }

            if (!CheckImage(index))
                return;

            MImage mi = _images[index];

            point.Y -= mi.Height;


            if (point.X >= Settings.ScreenWidth || point.Y >= Settings.ScreenHeight || point.X + mi.Width < 0 || point.Y + mi.Height < 0)
                return;

            bool oldBlend = DXManager.Blending;
            DXManager.SetBlend(true, 1);

            DXManager.Draw(mi.Image, new Rectangle(0, 0, mi.Width, mi.Height), new Vector3((float)point.X, (float)point.Y, 0.0F), Color.White);

            DXManager.SetBlend(oldBlend);
            mi.CleanTime = CMain.Time + Settings.CleanDelay;
        }

        private static XnaRectangle SliceAtlasRect(XnaRectangle baseSrc, Rectangle section, float pixelScale)
        {
            int sx = baseSrc.X + (int)MathF.Floor(section.X * pixelScale);
            int sy = baseSrc.Y + (int)MathF.Floor(section.Y * pixelScale);
            int sw = Math.Max(1, (int)MathF.Round(section.Width * pixelScale));
            int sh = Math.Max(1, (int)MathF.Round(section.Height * pixelScale));

            if (sx < baseSrc.X) sx = baseSrc.X;
            if (sy < baseSrc.Y) sy = baseSrc.Y;
            if (sx + sw > baseSrc.Right) sw = Math.Max(1, baseSrc.Right - sx);
            if (sy + sh > baseSrc.Bottom) sh = Math.Max(1, baseSrc.Bottom - sy);

            return new XnaRectangle(sx, sy, sw, sh);
        }

        public bool VisiblePixel(int index, Point point, bool accuate)
        {
            if (!_initialized) Initialize();
            if (_atlas != null)
            {
                if (accuate)
                    return AtlasVisiblePixelExact(index, point);

                int acc = 2;
                for (int x = -acc; x <= acc; x++)
                    for (int y = -acc; y <= acc; y++)
                        if (AtlasVisiblePixelExact(index, new Point(point.X + x, point.Y + y)))
                            return true;

                return false;
            }

            if (!CheckImage(index))
                return false;

            if (accuate)
                return _images[index].VisiblePixel(point);

            int accuracy = 2;

            for (int x = -accuracy; x <= accuracy; x++)
                for (int y = -accuracy; y <= accuracy; y++)
                    if (_images[index].VisiblePixel(new Point(point.X + x, point.Y + y)))
                        return true;

            return false;
        }
    }

    public sealed class MImage
    {
        public short Width, Height, X, Y, ShadowX, ShadowY;
        public byte Shadow;
        public int Length;

        public bool TextureValid;
        public Texture Image;
        //layer 2:
        public short MaskWidth, MaskHeight, MaskX, MaskY;
        public int MaskLength;

        public Texture MaskImage;
        public Boolean HasMask;

        public long CleanTime;
        public Size TrueSize;

        public byte[] Data;

        public MImage(BinaryReader reader)
        {
            //read layer 1
            Width = reader.ReadInt16();
            Height = reader.ReadInt16();
            X = reader.ReadInt16();
            Y = reader.ReadInt16();
            ShadowX = reader.ReadInt16();
            ShadowY = reader.ReadInt16();
            Shadow = reader.ReadByte();
            Length = reader.ReadInt32();

            //check if there's a second layer and read it
            HasMask = ((Shadow >> 7) == 1) ? true : false;
            if (HasMask)
            {
                reader.ReadBytes(Length);
                MaskWidth = reader.ReadInt16();
                MaskHeight = reader.ReadInt16();
                MaskX = reader.ReadInt16();
                MaskY = reader.ReadInt16();
                MaskLength = reader.ReadInt32();
            }
        }

        public void CreateTexture(BinaryReader reader, byte[] overrideData = null)
        {
            Data = overrideData ?? DecompressImage(reader.ReadBytes(Length));
            Image = CreateTexture(Data, Width, Height);

            if (HasMask)
            {
                reader.ReadBytes(12);
                var maskData = DecompressImage(reader.ReadBytes(MaskLength));
                MaskImage = CreateTexture(maskData, Width, Height);
            }

            DXManager.TextureList.Add(this);
            TextureValid = true;

            CleanTime = CMain.Time + Settings.CleanDelay;
        }

        private static Texture CreateTexture(byte[] bgra, int width, int height)
        {
            long required = (long)width * height * 4;
            if (width <= 0 || height <= 0 || bgra.Length < required)
                return null;

            // .Lib stores A8R8G8B8 (byte order B,G,R,A); XNA textures want R,G,B,A
            var pixels = new Microsoft.Xna.Framework.Graphics.Texture2D(
                DXManager.GraphicsDevice, width, height, false, Microsoft.Xna.Framework.Graphics.SurfaceFormat.Color);

            // some records carry more pixel bytes than W*H declares; SetData
            // demands an exact match, so size the buffer to the texture
            var rgba = new byte[required];
            for (int i = 0; i < required; i += 4)
            {
                rgba[i] = bgra[i + 2];
                rgba[i + 1] = bgra[i + 1];
                rgba[i + 2] = bgra[i];
                rgba[i + 3] = bgra[i + 3];
            }

            pixels.SetData(rgba);
            return new Texture(pixels);
        }

        public void DisposeTexture()
        {
            DXManager.TextureList.Remove(this);

            if (Image != null && !Image.Disposed)
            {
                Image.Dispose();
            }

            if (MaskImage != null && !MaskImage.Disposed)
            {
                MaskImage.Dispose();
            }

            TextureValid = false;
            Image = null;
            MaskImage = null;
            Data = null;
        }

        public bool VisiblePixel(Point p)
        {
            if (p.X < 0 || p.Y < 0 || p.X >= Width || p.Y >= Height)
                return false;

            int w = Width;

            bool result = false;
            if (Data != null)
            {
                int x = p.X;
                int y = p.Y;

                int index = (y * (w << 2)) + (x << 2) + 3;

                byte col = Data[index];

                if (col == 0) return false;
                else return true;
            }
            return result;
        }

        public Size GetTrueSize()
        {
            if (TrueSize != Size.Empty) return TrueSize;

            int l = 0, t = 0, r = Width, b = Height;

            bool visible = false;
            for (int x = 0; x < r; x++)
            {
                for (int y = 0; y < b; y++)
                {
                    if (!VisiblePixel(new Point(x, y))) continue;

                    visible = true;
                    break;
                }

                if (!visible) continue;

                l = x;
                break;
            }

            visible = false;
            for (int y = 0; y < b; y++)
            {
                for (int x = l; x < r; x++)
                {
                    if (!VisiblePixel(new Point(x, y))) continue;

                    visible = true;
                    break;

                }
                if (!visible) continue;

                t = y;
                break;
            }

            visible = false;
            for (int x = r - 1; x >= l; x--)
            {
                for (int y = 0; y < b; y++)
                {
                    if (!VisiblePixel(new Point(x, y))) continue;

                    visible = true;
                    break;
                }

                if (!visible) continue;

                r = x + 1;
                break;
            }

            visible = false;
            for (int y = b - 1; y >= t; y--)
            {
                for (int x = l; x < r; x++)
                {
                    if (!VisiblePixel(new Point(x, y))) continue;

                    visible = true;
                    break;

                }
                if (!visible) continue;

                b = y + 1;
                break;
            }

            TrueSize = Rectangle.FromLTRB(l, t, r, b).Size;

            return TrueSize;
        }

        private static byte[] DecompressImage(byte[] image)
        {
            using (GZipStream stream = new GZipStream(new MemoryStream(image), CompressionMode.Decompress))
            {
                const int size = 4096;
                byte[] buffer = new byte[size];
                using (MemoryStream memory = new MemoryStream())
                {
                    int count = 0;
                    do
                    {
                        count = stream.Read(buffer, 0, size);
                        if (count > 0)
                        {
                            memory.Write(buffer, 0, count);
                        }
                    }
                    while (count > 0);
                    return memory.ToArray();
                }
            }
        }

        private static void DecompressImage(byte[] data, Stream destination)
        {
            using (var stream = new GZipStream(new MemoryStream(data), CompressionMode.Decompress))
            {
                stream.CopyTo(destination);
            }
        }
    }
}

    // Per-image art overrides: GameData/Assets/Skins/<LibName>/<index>.png replaces the
    // baked-in (English) label art of that library image.
    public static class SkinOverrides
    {
        private sealed class AtlasSkinEntry
        {
            public XnaTexture2D Texture;
            public byte[] Alpha;
            public int Width;
            public int Height;
        }

        private static readonly Dictionary<string, Dictionary<int, byte[]>> Cache =
            new Dictionary<string, Dictionary<int, byte[]>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Dictionary<int, AtlasSkinEntry>> AtlasCache =
            new Dictionary<string, Dictionary<int, AtlasSkinEntry>>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> LibrariesWithSkins = DiscoverSkinLibraries();

        private static HashSet<string> DiscoverSkinLibraries()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string root = System.IO.Path.Combine(Client.Settings.GameDataPath, "Assets", "Skins");
                if (System.IO.Directory.Exists(root))
                {
                    foreach (string dir in System.IO.Directory.GetDirectories(root))
                    {
                        string name = System.IO.Path.GetFileName(dir);
                        if (!string.IsNullOrEmpty(name))
                            set.Add(name);
                    }
                }
            }
            catch (Exception) { }
            return set;
        }

        public static bool HasAnyForLibrary(string libFileName)
        {
            string lib = System.IO.Path.GetFileNameWithoutExtension(libFileName ?? "");
            return !string.IsNullOrEmpty(lib) && LibrariesWithSkins.Contains(lib);
        }

        public static bool TryGetAtlasOverride(string libFileName, int index,
            out XnaTexture2D texture, out int width, out int height)
        {
            AtlasSkinEntry entry = GetOrLoadAtlasEntry(libFileName, index);
            if (entry != null && entry.Texture != null && !entry.Texture.IsDisposed)
            {
                texture = entry.Texture;
                width = entry.Width;
                height = entry.Height;
                return true;
            }
            texture = null;
            width = 0;
            height = 0;
            return false;
        }

        public static bool TryGetAtlasOverrideAlpha(string libFileName, int index,
            out byte[] alpha, out int width, out int height)
        {
            AtlasSkinEntry entry = GetOrLoadAtlasEntry(libFileName, index);
            if (entry != null && entry.Alpha != null)
            {
                alpha = entry.Alpha;
                width = entry.Width;
                height = entry.Height;
                return true;
            }
            alpha = null;
            width = 0;
            height = 0;
            return false;
        }

        private static AtlasSkinEntry GetOrLoadAtlasEntry(string libFileName, int index)
        {
            string lib = System.IO.Path.GetFileNameWithoutExtension(libFileName ?? "");
            if (string.IsNullOrEmpty(lib) || !LibrariesWithSkins.Contains(lib))
                return null;

            lock (AtlasCache)
            {
                if (AtlasCache.TryGetValue(lib, out var byIndex) && byIndex.TryGetValue(index, out var cached))
                {
                    if (cached == null || (cached.Texture != null && !cached.Texture.IsDisposed))
                        return cached;
                }
            }

            try
            {
                string path = System.IO.Path.Combine(Client.Settings.GameDataPath, "Assets", "Skins", lib, index + ".png");
                if (!System.IO.File.Exists(path))
                    return RememberAtlas(lib, index, null);

                if (Client.MirGraphics.DXManager.GraphicsDevice == null)
                    return null;

                using var image = SixLabors.ImageSharp.Image.Load<SixLabors.ImageSharp.PixelFormats.Rgba32>(path);

                int w = image.Width;
                int h = image.Height;
                var rgba = new byte[w * h * 4];
                image.CopyPixelDataTo(rgba);

                var alpha = new byte[w * h];
                for (int i = 0; i < w * h; i++)
                {
                    int p = i * 4;
                    byte a = rgba[p + 3];
                    alpha[i] = a;
                    if (a == 0)
                    {
                        rgba[p] = rgba[p + 1] = rgba[p + 2] = 0;
                    }
                    else if (a < 255)
                    {
                        rgba[p] = (byte)((rgba[p] * a + 127) / 255);
                        rgba[p + 1] = (byte)((rgba[p + 1] * a + 127) / 255);
                        rgba[p + 2] = (byte)((rgba[p + 2] * a + 127) / 255);
                    }
                }

                var tex = new XnaTexture2D(Client.MirGraphics.DXManager.GraphicsDevice, w, h, false,
                    Microsoft.Xna.Framework.Graphics.SurfaceFormat.Color);
                tex.SetData(rgba);

                var entry = new AtlasSkinEntry { Texture = tex, Alpha = alpha, Width = w, Height = h };
                Console.WriteLine($"[Skin] applied atlas override {lib}/{index}.png ({w}x{h})");
                return RememberAtlas(lib, index, entry);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Skin] atlas override error: " + ex.Message);
                return RememberAtlas(lib, index, null);
            }
        }

        private static AtlasSkinEntry RememberAtlas(string lib, int index, AtlasSkinEntry entry)
        {
            lock (AtlasCache)
            {
                if (!AtlasCache.TryGetValue(lib, out var byIndex))
                    AtlasCache[lib] = byIndex = new Dictionary<int, AtlasSkinEntry>();
                byIndex[index] = entry;
                return entry;
            }
        }

        public static byte[] Load(string libFileName, int index, short width, short height)
        {
            try
            {
                string lib = System.IO.Path.GetFileNameWithoutExtension(libFileName ?? "");
                if (string.IsNullOrEmpty(lib)) return null;

                lock (Cache)
                {
                    if (Cache.TryGetValue(lib, out var byIndex) && byIndex.TryGetValue(index, out var cached))
                        return cached;
                }

                string path = System.IO.Path.Combine(Client.Settings.GameDataPath, "Assets", "Skins", lib, index + ".png");
                if (!System.IO.File.Exists(path)) return Remember(lib, index, null);

                using var image = SixLabors.ImageSharp.Image.Load<SixLabors.ImageSharp.PixelFormats.Rgba32>(path);
                if (image.Width != width || image.Height != height)
                {
                    Console.WriteLine($"[Skin] size mismatch {lib}/{index}.png {image.Width}x{image.Height} != {width}x{height}");
                    return Remember(lib, index, null);
                }

                image.ProcessPixelRows(accessor => { for (int y = 0; y < accessor.Height / 2; y++) { var s = accessor.GetRowSpan(y); var t = accessor.GetRowSpan(accessor.Height - 1 - y); for (int x = 0; x < accessor.Width; x++) (s[x], t[x]) = (t[x], s[x]); } });
                var pixels = new byte[width * height * 4];
                image.CopyPixelDataTo(pixels);
                // RGBA -> BGRA
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
                }
                Console.WriteLine($"[Skin] applied {lib}/{index}.png");
                return Remember(lib, index, pixels);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Skin] error: " + ex.Message);
                return null;
            }
        }

        private static byte[] Remember(string lib, int index, byte[] data)
        {
            lock (Cache)
            {
                if (!Cache.TryGetValue(lib, out var byIndex))
                    Cache[lib] = byIndex = new Dictionary<int, byte[]>();
                byIndex[index] = data;
                return data;
            }
        }
    }
