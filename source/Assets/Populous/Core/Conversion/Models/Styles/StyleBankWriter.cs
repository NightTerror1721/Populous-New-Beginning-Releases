using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>Collects object records and lays them out as the original's OBJS, FACS and PNTS files.</summary>
    internal sealed class StyleBankWriter
    {
        private readonly SortedDictionary<int, byte[]> _objects = new SortedDictionary<int, byte[]>();
        private readonly MemoryStream _faces = new MemoryStream();
        private readonly MemoryStream _points = new MemoryStream();

        /// <summary>Adds object <paramref name="index"/>: a source record's header with other faces and points.</summary>
        public void Add(int index, byte[] sourceHeader, double[] points, IReadOnlyList<byte[]> faces)
        {
            var header = (byte[])sourceHeader.Clone();
            int flags = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(StyleRecord.FlagsOffset)) & ~1; // one layer: the shade masks recolour it
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(StyleRecord.FlagsOffset), (ushort)flags);
            BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(StyleRecord.FaceCountOffset), (short)faces.Count);
            BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(StyleRecord.PointCountOffset), (short)(points.Length / 3));
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(StyleRecord.FirstFaceOffset), (int)(_faces.Length / StyleFace.Size) + 1);
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(StyleRecord.FirstPointOffset), (int)(_points.Length / StyleRecord.PointSize) + 1);
            _objects.Add(index, header);
            foreach (byte[] face in faces)
            {
                _faces.Write(face, 0, face.Length);
            }

            Span<byte> two = stackalloc byte[2];
            foreach (double coordinate in points)
            {
                BinaryPrimitives.WriteInt16LittleEndian(two, (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(coordinate))));
                _points.Write(two);
            }
        }

        /// <summary>The three files; objects never added are empty records.</summary>
        public StyleBankFiles ToFiles()
        {
            int count = 0;
            foreach (int index in _objects.Keys)
            {
                count = index + 1;
            }

            var objects = new byte[count * StyleRecord.HeaderSize];
            foreach (KeyValuePair<int, byte[]> entry in _objects)
            {
                entry.Value.CopyTo(objects, entry.Key * StyleRecord.HeaderSize);
            }

            return new StyleBankFiles(objects, _faces.ToArray(), _points.ToArray());
        }
    }
}
