using System;
using System.Collections.Generic;
using System.Threading;
using Populous.Conversion.Audio;
using Populous.Formats.Audio;
using Populous.Formats.Import;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>
    /// Every sound under its clip key (<see cref="AudioConverter"/>) and the drums of the music (<see cref="MusicConverter"/>). A
    /// file that is not 16-bit PCM, such as the 1.5's Ogg music, is kept as it is, its extension added to the key.
    /// </summary>
    public sealed class AudioStep : IConversionStep
    {
        /// <inheritdoc/>
        public string Id => PackFamilies.Audio;

        /// <inheritdoc/>
        public int Weight => 10;

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel)
        {
            AudioImportResult audio = AudioConverter.Convert(sources.Files);
            sources.Note(audio.Warnings);
            var keys = new HashSet<string>();
            foreach (ImportedClip clip in audio.Clips)
            {
                cancel.ThrowIfCancellationRequested();
                keys.Add(clip.Key);
                if (clip.Extension == MusicConverter.RemasterExtension)
                {
                    continue; // below, with the drums, or in a step of its own
                }

                Write(writer, clip.Key, clip.Extension, AudioConverter.BytesOf(sources.Files, clip));
            }

            foreach (KeyValuePair<string, byte[]> voice in sources.Supplement.Voices)
            {
                if (!keys.Contains(voice.Key))
                {
                    Write(writer, voice.Key, ".wav", voice.Value);
                }
            }

            for (int bank = 1; bank <= MusicConverter.DrumBanks; bank++)
            {
                cancel.ThrowIfCancellationRequested();
                IReadOnlyDictionary<string, SoundData> loops = MusicConverter.Drums(sources.Files, bank);
                if (loops.Count == 0)
                {
                    sources.Note("no drums " + bank);
                }

                foreach (KeyValuePair<string, SoundData> loop in loops)
                {
                    byte[] remaster = MusicConverter.Remaster(sources.Files, loop.Key);
                    if (remaster != null)
                    {
                        writer.Data(loop.Key + MusicConverter.RemasterExtension, remaster);
                    }
                    else
                    {
                        writer.Sound(loop.Key, loop.Value);
                    }
                }
            }
        }

        private static void Write(IPackWriter writer, string key, string extension, byte[] file)
        {
            if (WaveFile.TryReadPcm16(file, out int channels, out int rate, out short[] samples))
            {
                writer.Sound(key, new SoundData(channels, rate, samples));
            }
            else
            {
                writer.Data(key + extension, file);
            }
        }
    }
}
