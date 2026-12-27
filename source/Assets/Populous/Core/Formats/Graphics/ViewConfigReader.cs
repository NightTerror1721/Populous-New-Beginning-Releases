using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Graphics
{
    /// <summary>Reads <c>VCONFIG0.DAT</c> (10 modes) and <c>VCONFIG1.DAT</c> (15 modes, the 1.5 patch).</summary>
    public static class ViewConfigReader
    {
        /// <summary>Bytes per mode.</summary>
        public const int ModeBytes = OriginalViewPreset.Size * OriginalViewMode.PresetCount;

        /// <summary>The modes of a preset file.</summary>
        /// <exception cref="OriginalFormatException">The size is not a whole number of modes.</exception>
        public static OriginalViewMode[] Read(ReadOnlySpan<byte> file, string sourceName)
        {
            if (file.Length == 0 || file.Length % ModeBytes != 0)
            {
                throw new OriginalFormatException(sourceName, 0, "expected a multiple of " + ModeBytes + " bytes, got " + file.Length);
            }

            var modes = new OriginalViewMode[file.Length / ModeBytes];
            var reader = new LittleEndianReader(file, sourceName);
            for (int m = 0; m < modes.Length; m++)
            {
                var presets = new OriginalViewPreset[OriginalViewMode.PresetCount];
                for (int p = 0; p < presets.Length; p++)
                {
                    presets[p] = ReadPreset(ref reader, ((m * OriginalViewMode.PresetCount) + p) * OriginalViewPreset.Size);
                }

                modes[m] = new OriginalViewMode(presets);
            }

            return modes;
        }

        private static OriginalViewPreset ReadPreset(ref LittleEndianReader reader, int start)
        {
            reader.Seek(start);
            int k = reader.ReadInt32();
            int cells = reader.ReadInt32();
            int scaleX = reader.ReadInt32();
            int scaleY = reader.ReadInt32();
            int eye = reader.ReadInt32();
            reader.Seek(start + 32);
            int tilt = reader.ReadInt32();
            reader.Seek(start + 0x2C);
            short pivot = reader.ReadInt16();
            short sky = reader.ReadInt16();
            short width = reader.ReadInt16();
            short height = reader.ReadInt16();
            reader.Seek(start + 0x44);
            var gamut = new short[OriginalViewPreset.GamutPointCount * 2];
            for (int i = 0; i < gamut.Length; i++)
            {
                gamut[i] = reader.ReadInt16();
            }

            return new OriginalViewPreset(k, cells, scaleX, scaleY, eye, tilt, pivot, sky, width, height, gamut);
        }
    }
}
