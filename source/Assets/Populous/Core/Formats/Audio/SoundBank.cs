using System;
using System.Collections.Generic;

namespace Populous.Formats.Audio
{
    /// <summary>An original sample bank read by <see cref="SoundBankReader"/>: its entries and the file they point into.</summary>
    public sealed class SoundBank
    {
        private readonly byte[] _file;
        private readonly SoundBankEntry[] _entries;

        internal SoundBank(string sourceName, byte[] file, SoundBankEntry[] entries)
        {
            SourceName = sourceName;
            _file = file;
            _entries = entries;
        }

        /// <summary>Name of the file read.</summary>
        public string SourceName { get; }

        /// <summary>Entries in file order.</summary>
        public IReadOnlyList<SoundBankEntry> Entries => _entries;

        /// <summary>Entries.</summary>
        public int Count => _entries.Length;

        /// <summary>Entry <paramref name="index"/> (0-based).</summary>
        public SoundBankEntry this[int index] => _entries[index];

        /// <summary>
        /// The 16-bit mono PCM of entry <paramref name="index"/>; an alias plays the next entry's data, as the original's
        /// stream does.
        /// </summary>
        public ReadOnlySpan<byte> Samples(int index)
        {
            int i = index;
            while (i < _entries.Length && _entries[i].IsAlias)
            {
                i++;
            }

            if (i >= _entries.Length)
            {
                return ReadOnlySpan<byte>.Empty;
            }

            SoundBankEntry e = _entries[i];
            return _file.AsSpan(e.DataOffset, e.Length);
        }
    }
}
