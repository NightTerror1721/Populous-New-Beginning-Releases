using System;
using System.Collections.Generic;

namespace Populous.Formats.Models
{
    /// <summary>
    /// One record of an <c>OBJS0-k</c> file (54 bytes): a 3D object made of a run of faces of <c>FACS0-k</c> and a run of
    /// points of <c>PNTS0-k</c>.
    /// </summary>
    public readonly struct OriginalModel
    {
        /// <summary>Flag: faces whose tile is a tribe tile take the owner's tile (tile + tribe) when drawn.</summary>
        public const int TribeTileFlag = 0x0001;

        public OriginalModel(int flags, int firstFace, int faceCount, int firstPoint, int pointCount, int scale)
            : this(flags, firstFace, faceCount, firstPoint, pointCount, scale, 0, 0, 0, 0, 0)
        {
        }

        /// <summary>A record with its placement fields (bounding box minimum, offset, shapes per heading).</summary>
        public OriginalModel(int flags, int firstFace, int faceCount, int firstPoint, int pointCount, int scale, int minX, int minZ, int offsetX,
            int offsetZ, uint shapes)
        {
            Flags = flags;
            FirstFace = firstFace;
            FaceCount = faceCount;
            FirstPoint = firstPoint;
            PointCount = pointCount;
            Scale = scale;
            MinX = minX;
            MinZ = minZ;
            OffsetX = offsetX;
            OffsetZ = offsetZ;
            Shapes = shapes;
        }

        public int MinX { get; }

        public int MinZ { get; }

        public int OffsetX { get; }

        public int OffsetZ { get; }

        /// <summary>0 = none.</summary>
        public uint Shapes { get; }

        /// <summary>The shape of heading quarter <paramref name="quarter"/> (0 = none).</summary>
        public int ShapeOf(int quarter) => (int)((Shapes >> ((quarter & 3) * 8)) & 0xFF);

        public int Flags { get; }

        /// <summary>Index of the first face in the bank's face list (0-based; the file stores it 1-based).</summary>
        public int FirstFace { get; }

        public int FaceCount { get; }

        /// <summary>Index of the first point in the bank's point list (0-based).</summary>
        public int FirstPoint { get; }

        public int PointCount { get; }

        public int Scale { get; }

        /// <summary>True when the record holds no face (an unused slot of the bank).</summary>
        public bool IsEmpty => FaceCount <= 0 || PointCount <= 0;

        /// <summary>True when tribe tiles of its faces follow the owner.</summary>
        public bool HasTribeTiles => (Flags & TribeTileFlag) != 0;
    }
}
