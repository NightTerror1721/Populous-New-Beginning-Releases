using System;
using System.Globalization;
using System.Text;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The faces of one building model (one look choice, one owner layer) as the flying debris needs them: per face, in the
    /// model's order, its construction stage bits (0 … 255: bit s shows it at stage s, bit s + 4 as its wooden frame), whether
    /// it is drawn, whether it is a quad, and its centre (the mean of its corners) in render units at heading 0 from the
    /// model's origin (x and z: 256 a cell; y: height units); plus where the model's origin stands from the anchor cell's
    /// centre per heading quarter, world units. Immutable. Written as one line of integers: the 8 offsets (x, z per quarter),
    /// then flags x y z per face.
    /// </summary>
    public sealed class BuildingFaceSet : IEquatable<BuildingFaceSet>
    {
        /// <summary>Flag: the face is never drawn (picking only), so it flies unseen.</summary>
        public const int Hidden = 0x100;

        /// <summary>Flag: the face has four corners (two triangles), else three.</summary>
        public const int Quad = 0x200;

        /// <summary>Faces a model may have at most (a flying face keeps its index in 16 bits).</summary>
        public const int MaxFaces = short.MaxValue;

        private const int OffsetCount = 8;
        private const int Stride = 4;

        private readonly int[] _offsets;
        private readonly int[] _faces;

        /// <summary>A face set from its offsets (x, z per quarter) and its faces (flags, x, y, z each).</summary>
        /// <exception cref="ArgumentException">Not 8 offsets, faces not a whole number of 4 values, or more than <see cref="MaxFaces"/> faces.</exception>
        public BuildingFaceSet(int[] offsets, int[] faces)
        {
            if (offsets == null || offsets.Length != OffsetCount)
            {
                throw new ArgumentException("a face set needs 8 offsets", nameof(offsets));
            }

            if (faces == null || faces.Length % Stride != 0)
            {
                throw new ArgumentException("a face set needs flags, x, y, z per face", nameof(faces));
            }

            if (faces.Length / Stride > MaxFaces)
            {
                throw new ArgumentException("a face set has at most " + MaxFaces + " faces", nameof(faces));
            }

            _offsets = (int[])offsets.Clone();
            _faces = (int[])faces.Clone();
        }

        /// <summary>Faces of the model.</summary>
        public int Count => _faces.Length / Stride;

        /// <summary>The construction stage bits of face <paramref name="face"/>.</summary>
        public int StageMask(int face) => _faces[face * Stride] & 0xff;

        /// <summary>True when face <paramref name="face"/> is drawn.</summary>
        public bool IsDrawn(int face) => (_faces[face * Stride] & Hidden) == 0;

        /// <summary>Corners of face <paramref name="face"/> (3 or 4).</summary>
        public int Corners(int face) => (_faces[face * Stride] & Quad) != 0 ? 4 : 3;

        /// <summary>The centre of face <paramref name="face"/> along x, render units (256 a cell), heading 0.</summary>
        public int X(int face) => _faces[(face * Stride) + 1];

        /// <summary>The centre's height above the model's origin, height units.</summary>
        public int Y(int face) => _faces[(face * Stride) + 2];

        /// <summary>The centre along z, render units, heading 0.</summary>
        public int Z(int face) => _faces[(face * Stride) + 3];

        /// <summary>The model origin's x from the anchor cell's centre at heading quarter <paramref name="quarter"/>, world units.</summary>
        public int OffsetX(int quarter) => _offsets[(quarter & 3) * 2];

        /// <summary>The model origin's z from the anchor cell's centre at heading quarter <paramref name="quarter"/>, world units.</summary>
        public int OffsetZ(int quarter) => _offsets[((quarter & 3) * 2) + 1];

        /// <summary>Reads the line <see cref="ToString"/> writes.</summary>
        /// <exception cref="FormatException">Not 32-bit integers, not 8 offsets and 4 values a face, or more than <see cref="MaxFaces"/> faces.</exception>
        public static BuildingFaceSet Parse(string text)
        {
            string[] parts = (text ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < OffsetCount || (parts.Length - OffsetCount) % Stride != 0)
            {
                throw new FormatException("a face set is 8 offsets and 4 values a face, not " + parts.Length + " values");
            }

            if ((parts.Length - OffsetCount) / Stride > MaxFaces)
            {
                throw new FormatException("a face set has at most " + MaxFaces + " faces, not " + ((parts.Length - OffsetCount) / Stride));
            }

            var offsets = new int[OffsetCount];
            var faces = new int[parts.Length - OffsetCount];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value))
                {
                    throw new FormatException("a face set value is not a 32-bit integer: \"" + parts[i] + "\"");
                }

                if (i < OffsetCount)
                {
                    offsets[i] = value;
                }
                else
                {
                    faces[i - OffsetCount] = value;
                }
            }

            return new BuildingFaceSet(offsets, faces);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            var text = new StringBuilder((_faces.Length + OffsetCount) * 5);
            for (int i = 0; i < _offsets.Length; i++)
            {
                text.Append(i == 0 ? string.Empty : " ").Append(_offsets[i].ToString(CultureInfo.InvariantCulture));
            }

            for (int i = 0; i < _faces.Length; i++)
            {
                text.Append(' ').Append(_faces[i].ToString(CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }

        /// <inheritdoc />
        public bool Equals(BuildingFaceSet other) =>
            other != null && _offsets.AsSpan().SequenceEqual(other._offsets) && _faces.AsSpan().SequenceEqual(other._faces);

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as BuildingFaceSet);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            int second = _faces.Length > 1 ? _faces[1] : 0;
            return unchecked((_faces.Length * 397) ^ second);
        }
    }
}
