using System;
using System.Buffers.Binary;

namespace Populous.Formats.Binary
{
    /// <summary>
    /// The section map of a 32- or 64-bit Windows executable (PE), enough to turn a virtual address of the original's program
    /// into a file offset and read a data table the importer needs (plan F14.1).
    /// </summary>
    public sealed class PortableExecutableImage
    {
        private readonly byte[] _file;
        private readonly Section[] _sections;

        private PortableExecutableImage(byte[] file, ulong imageBase, Section[] sections, string sourceName)
        {
            _file = file;
            ImageBase = imageBase;
            _sections = sections;
            SourceName = sourceName;
        }

        /// <summary>The preferred load address of the image.</summary>
        public ulong ImageBase { get; }

        /// <summary>Name of the file, used in error messages.</summary>
        public string SourceName { get; }

        /// <summary>Reads the headers of <paramref name="file"/>.</summary>
        /// <exception cref="OriginalFormatException">Not a PE image.</exception>
        public static PortableExecutableImage Read(byte[] file, string sourceName)
        {
            if (file == null)
            {
                throw new ArgumentNullException(nameof(file));
            }

            if (file.Length < 0x40 || file[0] != (byte)'M' || file[1] != (byte)'Z')
            {
                throw new OriginalFormatException(sourceName, 0, "not an executable (no MZ header)");
            }

            int pe = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(0x3c));
            if (pe < 0 || pe > file.Length - 24 || BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(pe)) != 0x4550)
            {
                throw new OriginalFormatException(sourceName, pe, "no PE signature");
            }

            int count = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(pe + 6));
            int optionalSize = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(pe + 20));
            int optional = pe + 24;
            if (optional + 32 > file.Length)
            {
                throw new OriginalFormatException(sourceName, optional, "optional header past the end");
            }

            ushort magic = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(optional));
            ulong imageBase = magic == 0x20b
                ? BinaryPrimitives.ReadUInt64LittleEndian(file.AsSpan(optional + 24))
                : BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(optional + 28));
            int table = optional + optionalSize;
            if (table + count * 40 > file.Length)
            {
                throw new OriginalFormatException(sourceName, table, "section table past the end");
            }

            var sections = new Section[count];
            for (int i = 0; i < count; i++)
            {
                ReadOnlySpan<byte> s = file.AsSpan(table + i * 40, 40);
                sections[i] = new Section(
                    BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(12)),
                    Math.Max(BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(8)), BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(16))),
                    BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(16)),
                    BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(20)));
            }

            return new PortableExecutableImage(file, imageBase, sections, sourceName);
        }

        /// <summary>The file offset of virtual address <paramref name="address"/>, or −1 when no section holds it in the file.</summary>
        public long FileOffsetOf(ulong address)
        {
            if (address < ImageBase)
            {
                return -1;
            }

            ulong rva = address - ImageBase;
            for (int i = 0; i < _sections.Length; i++)
            {
                Section s = _sections[i];
                if (rva >= s.VirtualAddress && rva < s.VirtualAddress + s.Span)
                {
                    ulong inSection = rva - s.VirtualAddress;
                    return inSection < s.RawSize ? (long)(s.RawOffset + inSection) : -1;
                }
            }

            return -1;
        }

        /// <summary><paramref name="length"/> bytes of the file at virtual address <paramref name="address"/>.</summary>
        /// <exception cref="OriginalFormatException">The range is not stored in the file.</exception>
        public ReadOnlySpan<byte> BytesAt(ulong address, int length)
        {
            long offset = FileOffsetOf(address);
            if (offset < 0 || offset + length > _file.Length || FileOffsetOf(address + (ulong)Math.Max(0, length - 1)) != offset + Math.Max(0, length - 1))
            {
                throw new OriginalFormatException(SourceName, (int)Math.Max(0, offset), "0x" + address.ToString("x") + " + " + length + " is not in the file");
            }

            return _file.AsSpan((int)offset, length);
        }

        private readonly struct Section
        {
            public Section(uint virtualAddress, uint span, uint rawSize, uint rawOffset)
            {
                VirtualAddress = virtualAddress;
                Span = span;
                RawSize = rawSize;
                RawOffset = rawOffset;
            }

            public uint VirtualAddress { get; }

            public uint Span { get; }

            public uint RawSize { get; }

            public uint RawOffset { get; }
        }
    }
}
