using System;
using System.Buffers.Binary;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>An object of the source bank: its raw header, its faces and its points (x, y, z triples in the object's units).</summary>
    internal sealed class StyleRecord
    {
        /// <summary>Bytes of an OBJS record.</summary>
        public const int HeaderSize = 54;

        /// <summary>Bytes of a PNTS record.</summary>
        public const int PointSize = 6;

        /// <summary>Offset of the flags (bit 0: a layer per tribe).</summary>
        public const int FlagsOffset = 0;

        /// <summary>Offset of the number of faces.</summary>
        public const int FaceCountOffset = 2;

        /// <summary>Offset of the number of points.</summary>
        public const int PointCountOffset = 4;

        /// <summary>Offset of the first face, from 1.</summary>
        public const int FirstFaceOffset = 0x10;

        /// <summary>Offset of the first point, from 1.</summary>
        public const int FirstPointOffset = 0x18;

        private const int ScaleOffset = 0x0C;

        /// <summary>Object <paramref name="number"/> of a bank's three files.</summary>
        public StyleRecord(byte[] objs, byte[] facs, byte[] pnts, int number)
        {
            Header = objs.AsSpan(number * HeaderSize, HeaderSize).ToArray();
            Scale = BinaryPrimitives.ReadInt32LittleEndian(Header.AsSpan(ScaleOffset));
            int firstFace = BinaryPrimitives.ReadInt32LittleEndian(Header.AsSpan(FirstFaceOffset)) - 1;
            Faces = new StyleFace[BinaryPrimitives.ReadInt16LittleEndian(Header.AsSpan(FaceCountOffset))];
            for (int i = 0; i < Faces.Length; i++)
            {
                Faces[i] = new StyleFace(facs, firstFace + i);
            }

            int firstPoint = BinaryPrimitives.ReadInt32LittleEndian(Header.AsSpan(FirstPointOffset)) - 1;
            Points = new double[BinaryPrimitives.ReadInt16LittleEndian(Header.AsSpan(PointCountOffset)) * 3];
            for (int i = 0; i < Points.Length; i++)
            {
                Points[i] = BinaryPrimitives.ReadInt16LittleEndian(pnts.AsSpan((firstPoint * PointSize) + (i * 2)));
            }

            foreach (StyleFace face in Faces)
            {
                foreach (int point in face.Points)
                {
                    if (point < 0 || point >= Points.Length / 3)
                    {
                        throw new ArgumentOutOfRangeException(nameof(facs));
                    }
                }
            }
        }

        /// <summary>The OBJS record.</summary>
        public byte[] Header { get; }

        /// <summary>Cells per unit, 16.16.</summary>
        public int Scale { get; }

        /// <summary>Its faces.</summary>
        public StyleFace[] Faces { get; }

        /// <summary>Its points.</summary>
        public double[] Points { get; }
    }
}
