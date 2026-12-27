using System;
using System.Text;

namespace Populous.Core.Serialization
{
    /// <summary>
    /// Reads what <see cref="StateWriter"/> wrote (plan F17.3 S.1). Saves are player files, so every read checks its
    /// bounds and every count is checked against a maximum: a broken file throws <see cref="StateFormatException"/>
    /// and never reads past its end.
    /// </summary>
    public sealed class StateReader
    {
        private const int MaxDepth = 32;
        private readonly byte[] _data;
        private readonly int[] _ends = new int[MaxDepth];
        private readonly string[] _names = new string[MaxDepth];
        private readonly ushort[] _layouts = new ushort[MaxDepth];
        private int _position;
        private int _depth;

        /// <summary>Reads <paramref name="data"/> from its start (the array is not copied: do not change it while reading).</summary>
        public StateReader(byte[] data)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
        }

        /// <summary>Bytes read so far.</summary>
        public int Position => _position;

        /// <summary>True when every byte has been read.</summary>
        public bool AtEnd => _position == _data.Length;

        /// <summary>Reads a byte.</summary>
        public byte ReadByte()
        {
            Need(1);
            return _data[_position++];
        }

        /// <summary>Reads a boolean (only 0 or 1 are valid).</summary>
        public bool ReadBool()
        {
            byte b = ReadByte();
            if (b > 1)
            {
                throw new StateFormatException("a boolean is 0 or 1, not " + b);
            }

            return b == 1;
        }

        /// <summary>Reads 2 bytes.</summary>
        public ushort ReadUShort()
        {
            Need(2);
            ushort v = (ushort)(_data[_position] | (_data[_position + 1] << 8));
            _position += 2;
            return v;
        }

        /// <summary>Reads 4 bytes.</summary>
        public uint ReadUInt()
        {
            Need(4);
            uint v = (uint)(_data[_position] | (_data[_position + 1] << 8) | (_data[_position + 2] << 16) | (_data[_position + 3] << 24));
            _position += 4;
            return v;
        }

        /// <summary>Reads 4 bytes.</summary>
        public int ReadInt() => unchecked((int)ReadUInt());

        /// <summary>Reads 8 bytes.</summary>
        public ulong ReadULong()
        {
            ulong low = ReadUInt();
            return low | ((ulong)ReadUInt() << 32);
        }

        /// <summary>Reads 8 bytes.</summary>
        public long ReadLong() => unchecked((long)ReadULong());

        /// <summary>Reads a count written as an int, checking 0 ≤ count ≤ <paramref name="max"/>.</summary>
        public int ReadCount(int max)
        {
            int count = ReadInt();
            if (count < 0 || count > max)
            {
                throw new StateFormatException("count " + count + " is outside 0…" + max);
            }

            return count;
        }

        /// <summary>Reads a string (null when written as null).</summary>
        public string ReadString(int maxBytes = 1 << 20)
        {
            int count = ReadInt();
            if (count == -1)
            {
                return null;
            }

            if (count < 0 || count > maxBytes)
            {
                throw new StateFormatException("string of " + count + " bytes");
            }

            Need(count);
            string s = Encoding.UTF8.GetString(_data, _position, count);
            _position += count;
            return s;
        }

        /// <summary>Reads bytes written by <see cref="StateWriter.AddBytes"/>.</summary>
        public ReadOnlySpan<byte> ReadBytes(int maxBytes)
        {
            int count = ReadCount(maxBytes);
            Need(count);
            var bytes = new ReadOnlySpan<byte>(_data, _position, count);
            _position += count;
            return bytes;
        }

        /// <summary>Enters the block <paramref name="name"/> and returns its version.</summary>
        public ushort EnterBlock(string name)
        {
            string found = ReadString(256);
            if (found != name)
            {
                throw new StateFormatException("expected block '" + name + "', found '" + found + "'");
            }

            ushort version = ReadUShort();
            int limit = _depth > 0 ? _ends[_depth - 1] : _data.Length;
            int length = ReadCount(limit - _position - 4);
            if (_depth == MaxDepth)
            {
                throw new StateFormatException("blocks nested too deep");
            }

            _names[_depth] = name;
            _layouts[_depth] = version;
            if (SeenBlocks != null && (!SeenBlocks.TryGetValue(name, out ushort seen) || seen < version))
            {
                SeenBlocks[name] = version;
            }

            _ends[_depth++] = _position + length;
            return version;
        }

        /// <summary>
        /// Enters the block <paramref name="name"/> and returns its layout version, which must be one this build converts
        /// (<paramref name="oldest"/> … <paramref name="current"/>): code inside reads the fields of that layout and gives the
        /// newer ones their defaults (an older save loads unless converting it is impossible).
        /// </summary>
        public ushort EnterBlock(string name, ushort oldest, ushort current)
        {
            ushort found = EnterBlock(name);
            if (found > current)
            {
                throw new StateFormatException("block '" + name + "' has layout version " + found + " of a newer build (this build reads up to " + current + ")");
            }

            if (found < oldest)
            {
                throw new StateFormatException("block '" + name + "' has layout version " + found + ", too old to convert (this build reads " + oldest + "-" + current + ")");
            }

            return found;
        }

        /// <summary>
        /// The layout being read for the innermost open block <paramref name="name"/> (its version, or what
        /// <see cref="SetLayout"/> made it), or <paramref name="current"/> when no such block is open (a struct read on its own).
        /// Code nested deep inside a block asks this to know which fields the save has.
        /// </summary>
        public ushort LayoutOf(string name, ushort current)
        {
            for (int i = _depth - 1; i >= 0; i--)
            {
                if (string.Equals(_names[i], name, StringComparison.Ordinal))
                {
                    return _layouts[i];
                }
            }

            return current;
        }

        /// <summary>
        /// Reads the innermost open block as layout <paramref name="layout"/>, for a version number that stood for more
        /// than one layout (fields added without a new version: the reader tries each, see <see cref="Mark"/>).
        /// </summary>
        public void SetLayout(ushort layout)
        {
            if (_depth == 0)
            {
                throw new InvalidOperationException("no block is open");
            }

            _layouts[_depth - 1] = layout;
        }

        /// <summary>Where reading is (position and open blocks), to read the same bytes again with <see cref="Reset"/>.</summary>
        public StateReaderMark Mark() => new StateReaderMark(_position, _depth);

        /// <summary>Goes back to <paramref name="mark"/>: the blocks entered since are closed and their bytes read again next.</summary>
        public void Reset(StateReaderMark mark)
        {
            if (mark.Depth > _depth || mark.Position > _data.Length)
            {
                throw new InvalidOperationException("the mark is not of this reading");
            }

            _position = mark.Position;
            _depth = mark.Depth;
        }

        /// <summary>
        /// Whether the hashes a save recorded are checked after reading it (default true). A save of another build or
        /// other content is read with false: its state converts, but it no longer hashes as when it was written.
        /// </summary>
        public bool VerifyHashes { get; set; } = true;

        /// <summary>When set, every block entered is noted here with the highest version seen (tests: which layouts a save has).</summary>
        public System.Collections.Generic.IDictionary<string, ushort> SeenBlocks { get; set; }

        /// <summary>
        /// Enters the block <paramref name="name"/>, which must have the layout <paramref name="version"/> this build
        /// reads; another version throws (a version converter goes here when a layout changes).
        /// </summary>
        public void EnterBlock(string name, ushort version)
        {
            ushort found = EnterBlock(name);
            if (found != version)
            {
                throw new StateFormatException("block '" + name + "' has layout version " + found + ", this build reads " + version);
            }
        }

        /// <summary>Enters the block <paramref name="name"/> and leaves it unread (state of something this build no longer has).</summary>
        public void SkipBlock(string name)
        {
            EnterBlock(name);
            _position = _ends[--_depth];
        }

        /// <summary>Leaves the innermost block, checking it was read to its end.</summary>
        public void LeaveBlock()
        {
            if (_depth == 0)
            {
                throw new InvalidOperationException("no block is open");
            }

            int end = _ends[--_depth];
            if (_position != end)
            {
                throw new StateFormatException("a block was read to " + _position + ", its end is " + end);
            }
        }

        private void Need(int count)
        {
            int limit = _depth > 0 ? _ends[_depth - 1] : _data.Length;
            if (count < 0 || _position + count > limit)
            {
                throw new StateFormatException("the saved state ends too early (need " + count + " bytes at " + _position + ")");
            }
        }
    }
}
