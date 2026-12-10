using Concentus;
using Concentus.Oggfile;
using Microsoft.Xna.Framework.Audio;
using Shared.Assets;
using System.Text.Json;

namespace Client.MirSounds
{
    /// <summary>
    /// Compiled-audio tier loader: decodes Ogg/Opus files
    /// (<c>GameData/AssetsCompiled/audio/*.opus</c>) into XNA
    /// <see cref="SoundEffect"/>s with the pure-C# Concentus decoder
    /// (cross-platform — no native audio dependency), and resolves sound
    /// indices/stems through <c>sound_manifest.json</c>.
    ///
    /// Resolution order used by the wired call sites
    /// (<see cref="CachedSound"/>, <see cref="LoopProvider"/>,
    /// <see cref="SoundManager"/>):
    ///   1. sound_manifest.json index → compiled .opus file
    ///   2. sound_manifest.json stem  → compiled .opus file
    ///   3. direct probe of AssetsCompiled/audio/&lt;stem&gt;.opus
    ///   4. legacy GameData/Assets/Sound/*.wav (handled by the callers)
    ///
    /// When anything in the compiled tier is missing the callers fall back to
    /// the legacy .wav path unchanged.
    /// </summary>
    internal static class OpusAudioLoader
    {
        public const string OpusExtension = ".opus";
        private const int OpusSampleRate = 48000;

        private static SoundManifest _manifest;
        private static bool _manifestLoaded;

        public static string AudioRoot =>
            Path.Combine(Settings.GameDataPath, "AssetsCompiled", "audio");

        public static string SoundManifestPath => Path.Combine(AudioRoot, "sound_manifest.json");

        /// <summary>True once <c>sound_manifest.json</c> is loaded and usable.</summary>
        public static bool ManifestAvailable
        {
            get { return EnsureManifestLoaded(); }
        }

        #region Index/stem resolution

        /// <summary>
        /// One-stop helper for the wired call sites: resolves the compiled .opus
        /// for a sound index (via manifest / stem probing) and decodes it.
        /// Returns false when the compiled tier has nothing for this sound, so
        /// the caller proceeds with the legacy .wav path.
        /// </summary>
        public static bool TryLoadForIndex(int index, string legacyFileName, out SoundEffect effect)
        {
            effect = null;

            if (!TryGetOpusPath(index, legacyFileName, out string opusPath))
                return false;

            return TryLoadSoundEffect(opusPath, out effect);
        }

        /// <summary>
        /// Resolves the compiled .opus file for a sound index. Checks the
        /// manifest by index, then by stem, then probes
        /// <c>AssetsCompiled/audio/&lt;stem&gt;.opus</c> directly. The stem is the
        /// legacy sound file name without extension (e.g. "100-0", "M3-1").
        /// </summary>
        public static bool TryGetOpusPath(int index, string legacyFileName, out string opusPath)
        {
            opusPath = null;

            if (EnsureManifestLoaded())
            {
                // 1. manifest index → file
                if (_manifest.IndexToFile != null &&
                    _manifest.IndexToFile.TryGetValue(index, out string file) &&
                    (opusPath = ResolveManifestFile(file)) != null)
                    return true;

                // 2. manifest stem → file
                string stem = StemOf(legacyFileName);
                if (_manifest.StemToFile != null &&
                    !string.IsNullOrEmpty(stem) &&
                    _manifest.StemToFile.TryGetValue(stem, out file) &&
                    (opusPath = ResolveManifestFile(file)) != null)
                    return true;

                // 3. direct probe by stem
                if (!string.IsNullOrEmpty(stem))
                {
                    string probe = Path.Combine(AudioRoot, stem + OpusExtension);
                    if (File.Exists(probe))
                    {
                        opusPath = probe;
                        return true;
                    }
                }

                return false;
            }

            // manifest missing entirely — still probe by stem so a compiled
            // pack without a manifest keeps working
            string stemProbe = StemOf(legacyFileName);
            if (!string.IsNullOrEmpty(stemProbe))
            {
                string probe = Path.Combine(AudioRoot, stemProbe + OpusExtension);
                if (File.Exists(probe))
                {
                    opusPath = probe;
                    return true;
                }
            }

            return false;
        }

        private static string ResolveManifestFile(string file)
        {
            if (string.IsNullOrEmpty(file))
                return null;

            string normalized = file.Replace('\\', Path.DirectorySeparatorChar)
                                    .Replace('/', Path.DirectorySeparatorChar);
            if (!normalized.EndsWith(OpusExtension, StringComparison.OrdinalIgnoreCase))
                normalized += OpusExtension;

            string path = Path.IsPathRooted(normalized) ? normalized : Path.Combine(AudioRoot, normalized);
            return File.Exists(path) ? path : null;
        }

        private static string StemOf(string legacyFileName)
        {
            return string.IsNullOrEmpty(legacyFileName)
                ? null
                : Path.GetFileNameWithoutExtension(legacyFileName.Replace('\\', '/'));
        }

        #endregion

        #region Ogg/Opus decoding

        /// <summary>
        /// Decodes an Ogg/Opus file into a 48 kHz 16-bit PCM
        /// <see cref="SoundEffect"/>. Returns false when the file is missing or
        /// undecodable (callers then fall back to the legacy .wav tier).
        /// </summary>
        public static bool TryLoadSoundEffect(string opusPath, out SoundEffect effect)
        {
            effect = null;

            if (string.IsNullOrEmpty(opusPath) || !File.Exists(opusPath))
                return false;

            try
            {
                using FileStream stream = File.OpenRead(opusPath);

                // the Ogg container is sniffed for the OpusHead channel count
                // before constructing the decoder — OpusOggReadStream does not
                // expose it, and the decoder must be built with matching channels
                if (!SniffOpusHead(stream, out int channels, out int preSkip))
                    return false;

                if (channels < 1 || channels > 2)
                    return false;

                IOpusDecoder decoder = OpusCodecFactory.CreateDecoder(OpusSampleRate, channels);
                var oggStream = new OpusOggReadStream(decoder, stream);

                // decode packet by packet into 16-bit LE interleaved PCM,
                // trimming the encoder's pre-skip priming samples as we go
                using var pcm = new MemoryStream();
                int pendingPreSkip = preSkip;

                while (oggStream.HasNextPacket)
                {
                    short[] packet = oggStream.DecodeNextPacket();
                    if (packet == null)
                        continue;

                    int start = 0;
                    if (pendingPreSkip > 0)
                    {
                        int sampleFrames = packet.Length / channels;
                        int skip = Math.Min(pendingPreSkip, sampleFrames);
                        start = skip * channels;
                        pendingPreSkip -= skip;

                        if (start >= packet.Length)
                            continue;
                    }

                    for (int i = start; i < packet.Length; i++)
                    {
                        pcm.WriteByte((byte)(packet[i] & 0xFF));
                        pcm.WriteByte((byte)((packet[i] >> 8) & 0xFF));
                    }
                }

                if (pcm.Length == 0)
                    return false;

                effect = new SoundEffect(pcm.ToArray(), OpusSampleRate,
                    channels == 2 ? AudioChannels.Stereo : AudioChannels.Mono);
                return true;
            }
            catch
            {
                effect = null;
                return false;
            }
        }

        /// <summary>
        /// Minimal Ogg page reader that locates the OpusHead identification
        /// header in the first logical stream and reports its channel count and
        /// pre-skip. Rewinds the stream before returning.
        /// </summary>
        private static bool SniffOpusHead(Stream stream, out int channels, out int preSkip)
        {
            channels = 0;
            preSkip = 0;

            if (stream.Length < 64)
                return false;

            long restore = stream.Position;
            try
            {
                stream.Position = 0;
                using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);

                if (reader.ReadInt32() != 0x5367674F) // "OggS" little-endian
                    return false;

                reader.ReadByte(); // stream structure version
                reader.ReadByte(); // header type flags
                reader.ReadBytes(8); // granule position
                reader.ReadBytes(4); // serial number
                reader.ReadBytes(4); // page sequence number
                reader.ReadBytes(4); // CRC checksum
                int segmentCount = reader.ReadByte();

                int payloadLength = 0;
                for (int i = 0; i < segmentCount; i++)
                    payloadLength += reader.ReadByte();

                // first page payload must be the OpusHead identification packet
                byte[] payload = reader.ReadBytes(payloadLength);
                if (payload.Length < 19 ||
                    payload[0] != (byte)'O' || payload[1] != (byte)'p' ||
                    payload[2] != (byte)'u' || payload[3] != (byte)'s' ||
                    payload[4] != (byte)'H' || payload[5] != (byte)'e' ||
                    payload[6] != (byte)'a' || payload[7] != (byte)'d')
                    return false;

                channels = payload[9];
                preSkip = payload[10] | (payload[11] << 8);
                return channels >= 1;
            }
            catch
            {
                return false;
            }
            finally
            {
                stream.Position = restore;
            }
        }

        #endregion

        #region Manifest

        /// <summary>Drops the loaded sound manifest so the next use reloads from disk.</summary>
        public static void InvalidateManifest()
        {
            _manifest = null;
            _manifestLoaded = false;
        }

        private static bool EnsureManifestLoaded()
        {
            if (_manifestLoaded)
                return _manifest != null;

            _manifestLoaded = true;

            try
            {
                if (!File.Exists(SoundManifestPath))
                    return false;

                _manifest = JsonSerializer.Deserialize<SoundManifest>(
                    File.ReadAllBytes(SoundManifestPath));
            }
            catch (Exception)
            {
                _manifest = null;
            }

            return _manifest != null;
        }

        #endregion
    }
}
