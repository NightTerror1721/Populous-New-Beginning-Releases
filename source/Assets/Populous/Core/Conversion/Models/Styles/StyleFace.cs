using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>A FACS record of the source bank: its raw bytes and the fields the styles look at.</summary>
    internal sealed class StyleFace
    {
        /// <summary>Bytes of a record.</summary>
        public const int Size = 60;

        /// <summary>Offset of the tile number.</summary>
        public const int TileOffset = 2;

        /// <summary>Offset of the texture coordinates: 4 × (u, v) in 16.16 texels.</summary>
        public const int UvOffset = 8;

        /// <summary>Offset of the 4 point numbers.</summary>
        public const int PointsOffset = 40;

        /// <summary>The record at <paramref name="index"/> of a FACS file.</summary>
        public StyleFace(byte[] facs, int index)
        {
            Raw = facs.AsSpan(index * Size, Size).ToArray();
            Tile = BinaryPrimitives.ReadInt16LittleEndian(Raw.AsSpan(TileOffset));
            Mode = Raw[7];
            Points = new int[Math.Min(4, (int)Raw[6])];
            for (int c = 0; c < Points.Length; c++)
            {
                Points[c] = BinaryPrimitives.ReadInt16LittleEndian(Raw.AsSpan(PointsOffset + (c * 2)));
            }

            bool drawnMode = Mode == 1 || (Mode >= 3 && Mode <= 7) || (Mode >= 0x13 && Mode <= 0x16) || Mode == 0x20;
            Drawn = Raw[6] >= 3 && drawnMode && (IsColour || Tile >= 0);
        }

        /// <summary>The record.</summary>
        public byte[] Raw { get; }

        /// <summary>Texture tile, or a palette colour (<see cref="IsColour"/>).</summary>
        public int Tile { get; }

        /// <summary>Render mode.</summary>
        public int Mode { get; }

        /// <summary>Point numbers inside the object.</summary>
        public int[] Points { get; }

        /// <summary>True when the renderer shows it.</summary>
        public bool Drawn { get; }

        /// <summary>True for the modes that fill with a colour.</summary>
        public bool IsColour => Mode == 1 || Mode == 5;

        /// <summary>True for a drawn face with thatch.</summary>
        public bool IsRoof => Drawn && StyleTiles.IsRoof(Tile);

        /// <summary>True for a drawn face of thatch or of a roof's crown.</summary>
        public bool IsRoofOrCrown => Drawn && (StyleTiles.IsRoof(Tile) || StyleTiles.IsCrown(Tile));

        /// <summary>True when both lists have the same faces over the same points.</summary>
        public static bool SamePoints(IReadOnlyList<StyleFace> a, IReadOnlyList<StyleFace> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Count; i++)
            {
                if (!a[i].Points.AsSpan().SequenceEqual(b[i].Points))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
