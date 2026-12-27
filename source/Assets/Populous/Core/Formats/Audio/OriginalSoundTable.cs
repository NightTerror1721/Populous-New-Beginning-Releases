using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Audio
{
    /// <summary>
    /// Reads the original's sound table from the original. Used by the audio importer only: the game reads
    /// <c>Content/Audio/sounds.json</c>.
    /// </summary>
    public static class OriginalSoundTable
    {
        /// <summary>Virtual address of the table in the original.</summary>
        public const ulong Address = 0x5a5c70;

        /// <summary>Records (ids 0 … 0xe4).</summary>
        public const int Count = 229;

        /// <summary>Size of a record.</summary>
        public const int RecordSize = 12;

        /// <summary>Reads the table of <paramref name="exe"/>.</summary>
        /// <exception cref="OriginalFormatException">Not the original, or the table is not where expected.</exception>
        public static OriginalSoundRecord[] Read(byte[] exe, string sourceName = "popTB.exe")
        {
            PortableExecutableImage image = PortableExecutableImage.Read(exe, sourceName);
            var reader = new LittleEndianReader(image.BytesAt(Address, Count * RecordSize), sourceName);
            var records = new OriginalSoundRecord[Count];
            for (int id = 0; id < Count; id++)
            {
                int first = reader.ReadInt16();
                int alternate = reader.ReadInt16();
                int owner = reader.ReadSByte();
                int count = reader.ReadByte();
                int alternateCount = reader.ReadByte();
                int priority = reader.ReadByte();
                int jitter = reader.ReadByte();
                reader.Skip(1); // +9: voices of this id playing (runtime)
                int volume = reader.ReadByte();
                int bank = reader.ReadByte();
                records[id] = new OriginalSoundRecord(id, first, alternate, owner, count, alternateCount, priority, jitter, volume, bank);
            }

            // Sanity: chop (0x01) starts at sample 16 with 5 variants; a different exe fails here, not later.
            if (records[1].FirstSample != 16 || records[1].Count != 5)
            {
                throw new OriginalFormatException(sourceName, 0, "the sound table at 0x" + Address.ToString("x")
                    + " does not look like popTB's (record 1 = " + records[1].FirstSample + "/" + records[1].Count + ")");
            }

            return records;
        }
    }
}
