using Microsoft.Xna.Framework.Audio;

namespace Client.MirSounds.Libraries
{
    class CachedSound
    {
        public int Index { get; private set; }
        public long ExpireTime { get; set; }
        public SoundEffect Effect { get; private set; }

        public CachedSound(int index, string fileName)
        {
            Index = index;

            // compiled tier first: decode GameData/AssetsCompiled/audio/*.opus
            // via sound_manifest.json (falls through when nothing is compiled)
            if (OpusAudioLoader.TryLoadForIndex(index, fileName, out SoundEffect opusEffect))
            {
                Effect = opusEffect;
                return;
            }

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
                Effect = LoadSound(fileName);
            }
        }

        // shared RIFF/PCM loader producing an XNA SoundEffect
        internal static SoundEffect LoadSound(string fileName)
        {
            try
            {
                using FileStream stream = File.OpenRead(fileName);
                using BinaryReader reader = new BinaryReader(stream);

                if (stream.Length < 44 || reader.ReadInt32() != 0x46464952) // "RIFF"
                    return null;
                reader.ReadInt32(); // chunk size
                if (reader.ReadInt32() != 0x45564157) // "WAVE"
                    return null;

                short channels = 1, bitsPerSample = 16;
                int sampleRate = 44100;
                byte[] data = null;

                while (stream.Position + 8 <= stream.Length)
                {
                    int chunkId = reader.ReadInt32();
                    int chunkSize = reader.ReadInt32();

                    if (chunkId == 0x20746D66) // "fmt "
                    {
                        short format = reader.ReadInt16();
                        channels = reader.ReadInt16();
                        sampleRate = reader.ReadInt32();
                        reader.ReadInt32(); // byte rate
                        reader.ReadInt16(); // block align
                        bitsPerSample = reader.ReadInt16();
                        if (chunkSize > 16)
                            stream.Seek(chunkSize - 16, SeekOrigin.Current);
                    }
                    else if (chunkId == 0x61746164) // "data"
                    {
                        data = reader.ReadBytes(chunkSize);
                        break;
                    }
                    else
                    {
                        stream.Seek(chunkSize + (chunkSize & 1), SeekOrigin.Current);
                    }
                }

                if (data == null || data.Length == 0 || channels < 1)
                    return null;

                byte[] pcm = ConvertToPcm16(data, bitsPerSample);
                if (pcm == null)
                    return null;

                var audioChannels = channels >= 2 ? AudioChannels.Stereo : AudioChannels.Mono;
                return new SoundEffect(pcm, sampleRate, audioChannels);
            }
            catch
            {
                return null;
            }
        }

        static byte[] ConvertToPcm16(byte[] data, int bits)
        {
            switch (bits)
            {
                case 16:
                    return data;

                case 8: // unsigned 8-bit -> signed 16-bit
                {
                    byte[] pcm = new byte[data.Length * 2];
                    for (int i = 0; i < data.Length; i++)
                    {
                        short value = (short)((data[i] - 128) << 8);
                        pcm[i * 2] = (byte)value;
                        pcm[i * 2 + 1] = (byte)(value >> 8);
                    }
                    return pcm;
                }

                case 24: // 24-bit -> 16-bit
                {
                    int frames = data.Length / 3;
                    byte[] pcm = new byte[frames * 2];
                    for (int i = 0; i < frames; i++)
                    {
                        pcm[i * 2] = data[i * 3 + 1];
                        pcm[i * 2 + 1] = data[i * 3 + 2];
                    }
                    return pcm;
                }

                case 32: // IEEE float -> 16-bit
                {
                    int frames = data.Length / 4;
                    byte[] pcm = new byte[frames * 2];
                    for (int i = 0; i < frames; i++)
                    {
                        float value = BitConverter.ToSingle(data, i * 4);
                        short sample = (short)(Math.Clamp(value, -1f, 1f) * short.MaxValue);
                        pcm[i * 2] = (byte)sample;
                        pcm[i * 2 + 1] = (byte)(sample >> 8);
                    }
                    return pcm;
                }

                default:
                    return null;
            }
        }
    }
}
