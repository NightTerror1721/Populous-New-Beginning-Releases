using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using Populous.Conversion.Pack;
using Populous.Formats.Audio;
using Populous.Formats.Import;

namespace Populous.Conversion.Audio
{
    /// <summary>
    /// The music from the original's own banks, under the names the 1.5 gives its remastered files, which <c>audio.json</c>
    /// uses. Every copy has the banks; only a patched one has the files, and then they are preferred (<see cref="Remaster"/>).
    /// </summary>
    public static class MusicConverter
    {
        /// <summary>Drum banks.</summary>
        public const int DrumBanks = 10;

        private const string DroneBank = AudioConverter.Folder + "/PopDrones22.sdt";

        private static readonly string[] DroneNames = { "0_idea11", "1_idea13", "2_idea16", "3_idea17", "4_idea19" };

        /// <summary>Long tracks: the menu's, then the four of the matches.</summary>
        public static int DroneCount => DroneNames.Length;

        /// <summary>Clip key of drone <paramref name="index"/>.</summary>
        public static string DroneKey(int index) => AudioImport.MusicFolder + DroneNames[index];

        /// <summary>Extension of the 1.5's files, which the pack keeps as they are.</summary>
        public const string RemasterExtension = ".ogg";

        /// <summary>The 1.5's file of the clip <paramref name="key"/>, or null when the copy lacks it.</summary>
        public static byte[] Remaster(IOriginalFiles files, string key)
        {
            string file = AudioConverter.Folder + "/" + key.Substring(AudioImport.MusicFolder.Length) + RemasterExtension;
            return files.Exists(file) ? files.Read(file) : null;
        }

        /// <summary>The index of the drone <paramref name="key"/>, or -1.</summary>
        public static int DroneOf(string key)
        {
            for (int i = 0; i < DroneNames.Length; i++)
            {
                if (string.Equals(key, DroneKey(i), StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Drone <paramref name="index"/>, or null when the copy lacks the bank or the bank lacks it.</summary>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">The bank is damaged.</exception>
        public static SoundData Drone(IOriginalFiles files, int index)
        {
            if (!files.Exists(DroneBank))
            {
                return null;
            }

            SoundBank bank = SoundBankReader.Read(files.Read(DroneBank), DroneBank);
            return index < bank.Count ? SoundOf(bank, index) : null;
        }

        /// <summary>The loops of drums <paramref name="number"/> (1 …; 10's bank is <c>PopDrum0</c>) by clip key; none when the copy lacks it.</summary>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">The bank is damaged.</exception>
        public static IReadOnlyDictionary<string, SoundData> Drums(IOriginalFiles files, int number)
        {
            var loops = new Dictionary<string, SoundData>(StringComparer.Ordinal);
            string file = AudioConverter.Folder + "/PopDrum" + (number % DrumBanks).ToString(CultureInfo.InvariantCulture) + "22.sdt";
            if (files.Exists(file))
            {
                SoundBank bank = SoundBankReader.Read(files.Read(file), file);
                for (int i = 0; i < bank.Count; i++)
                {
                    loops[DrumKey(bank[i], number)] = SoundOf(bank, i);
                }
            }

            return loops;
        }

        // By the letter each loop is named with, not by its place: banks 4 and 8 have theirs in another order.
        private static string DrumKey(SoundBankEntry entry, int number)
        {
            char letter = entry.Name.Length > 0 ? char.ToLowerInvariant(entry.Name[entry.Name.Length - 1]) : 'a';
            int place = entry.IsAlias ? 0 : letter - 'a' + 1;
            return AudioImport.MusicFolder + place.ToString(CultureInfo.InvariantCulture) + "_" + number.ToString(CultureInfo.InvariantCulture) + letter;
        }

        private static SoundData SoundOf(SoundBank bank, int index)
        {
            int data = index;
            while (data < bank.Count - 1 && bank[data].IsAlias)
            {
                data++;
            }

            SoundBankEntry entry = bank[data];
            ReadOnlySpan<byte> bytes = bank.Samples(data);
            if (entry.IsMpeg)
            {
                short[] decoded = MpegLayer2.Decode(bytes, bank.SourceName, out int channels, out int rate);
                return new SoundData(channels, rate, decoded);
            }

            var samples = new short[bytes.Length / (2 * entry.Channels) * entry.Channels];
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes.Slice(i * 2));
            }

            return new SoundData(entry.Channels, entry.Rate, samples);
        }
    }
}
