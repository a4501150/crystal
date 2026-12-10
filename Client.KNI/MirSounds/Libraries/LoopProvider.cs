using Microsoft.Xna.Framework.Audio;

namespace Client.MirSounds.Libraries
{
    internal class LoopProvider : ISoundLibrary, IDisposable
    {
        public int Index { get; set; }
        public long ExpireTime { get; set; }

        private SoundEffectInstance _instance;

        private int _unscaledVolume;
        private string _fileName;
        private bool _loop;

        public static LoopProvider TryCreate(int index, string fileName, int volume, bool loop)
        {
            // compiled tier first: GameData/AssetsCompiled/audio/*.opus resolved
            // through sound_manifest.json (falls through when nothing is compiled)
            if (OpusAudioLoader.TryGetOpusPath(index, fileName, out string opusPath))
                return new LoopProvider(index, opusPath, volume, loop);

            // legacy tier: .wav under GameData/Assets/Sound
            fileName = Path.Combine(Settings.SoundPath, fileName);
            string fileType = Path.GetExtension(fileName);

            // attempt to find file
            if (String.IsNullOrEmpty(fileType))
            {
                foreach (String ext in SoundManager.SupportedFileTypes)
                {
                    if (File.Exists($"{fileName}{ext}"))
                    {
                        fileName = $"{fileName}{ext}";
                        fileType = ext;

                        break;
                    }
                }
            }

            if (SoundManager.SupportedFileTypes.Contains(fileType) &&
                File.Exists(fileName))
            {
                return new LoopProvider(index, fileName, volume, loop);
            }
            else
            {
                return null;
            }
        }

        public LoopProvider(int index, string fileName, int volume, bool loop)
        {
            Index = index;
            _loop = loop;
            _fileName = fileName;

            Play(volume);
        }

        public bool IsPlaying()
        {
            return _instance != null && _instance.State == SoundState.Playing;
        }

        public void Play(int volume)
        {
            // Apply volume changes even when an existing loop is already playing.
            SetVolume(volume);
            if (IsPlaying())
                return;

            ExpireTime = CMain.Time + Settings.SoundCleanMinutes * 60 * 1000;

            if (_instance == null)
            {
                var effect = LoadEffect(_fileName);
                if (effect == null)
                    return;

                _instance = effect.CreateInstance();
                _instance.IsLooped = _loop;
            }

            _instance.Volume = ScaleVolume(volume);
            _instance.Play();
        }

        // decodes by extension: compiled .opus via Concentus, legacy .wav via
        // the shared RIFF/PCM loader
        private static SoundEffect LoadEffect(string fileName)
        {
            if (string.Equals(Path.GetExtension(fileName), OpusAudioLoader.OpusExtension,
                StringComparison.OrdinalIgnoreCase))
            {
                return OpusAudioLoader.TryLoadSoundEffect(fileName, out SoundEffect effect)
                    ? effect
                    : null;
            }

            return CachedSound.LoadSound(fileName);
        }

        public void SetVolume(int vol)
        {
            float scaled = ScaleVolume(vol);
            if (_instance != null)
                _instance.Volume = scaled;
        }

        public void Stop()
        {
            Dispose();
        }

        public void Dispose()
        {
            _instance?.Stop();
            _instance?.Dispose();
            _instance = null;
        }

        private float ScaleVolume(int volume)
        {
            _unscaledVolume = volume;

            float scaled = 0.0f + (float)(volume - 0) / (100 - 0) * (1.0f - 0.0f);
            return scaled;
        }
    }
}
