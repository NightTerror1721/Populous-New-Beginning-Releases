using System;
using System.Collections.Generic;
using Populous.Core.Spatial;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A footprint at one heading (plan F9, D1): a grid of <see cref="Width"/> × <see cref="Depth"/> cells, x east and z
    /// north from its first cell; the building stands on <see cref="Anchor"/>. Its points are world units from the
    /// centre of the anchor cell.
    /// </summary>
    public sealed class FootprintShape : IEquatable<FootprintShape>
    {
        /// <summary>Largest side of a footprint, in cells.</summary>
        public const int MaxSide = 32;

        /// <summary>Most smoke points of a footprint.</summary>
        public const int MaxSmokePoints = 16;

        private readonly FootprintCellFlags[] _cells;
        private readonly FootprintPoint[] _smoke;
        private readonly FootprintPoint[] _attach;
        private readonly int[] _attachHeights;

        /// <summary>A shape; <paramref name="cells"/> holds <paramref name="width"/> × <paramref name="depth"/> flags, row by row (z-major).</summary>
        /// <exception cref="ArgumentException">A side out of 1 … <see cref="MaxSide"/>, the anchor outside the grid, a wrong cell count, too many smoke points or no body cell.</exception>
        public FootprintShape(int width, int depth, CellCoord anchor, FootprintPoint spawn, FootprintPoint entrance, FootprintPoint chimney,
            IReadOnlyList<FootprintPoint> smokePoints, IReadOnlyList<FootprintCellFlags> cells, IReadOnlyList<FootprintPoint> attachPoints = null,
            IReadOnlyList<int> attachHeights = null)
        {
            int attachCount = attachPoints?.Count ?? 0;
            _attach = new FootprintPoint[attachCount];
            _attachHeights = new int[attachCount];
            for (int i = 0; i < attachCount; i++)
            {
                _attach[i] = attachPoints[i];
                _attachHeights[i] = attachHeights != null && i < attachHeights.Count ? attachHeights[i] : 0;
            }

            if (width < 1 || width > MaxSide || depth < 1 || depth > MaxSide)
            {
                throw new ArgumentException("a footprint is 1 … " + MaxSide + " cells a side, got " + width + " × " + depth);
            }

            if (anchor.X < 0 || anchor.X >= width || anchor.Z < 0 || anchor.Z >= depth)
            {
                throw new ArgumentException("the anchor " + anchor + " is outside the " + width + " × " + depth + " grid");
            }

            if (cells == null || cells.Count != width * depth)
            {
                throw new ArgumentException("a " + width + " × " + depth + " footprint needs " + (width * depth) + " cells");
            }

            int smokeCount = smokePoints?.Count ?? 0;
            if (smokeCount > MaxSmokePoints)
            {
                throw new ArgumentException("a footprint has at most " + MaxSmokePoints + " smoke points");
            }

            _cells = new FootprintCellFlags[cells.Count];
            bool body = false;
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i] = cells[i];
                body |= (cells[i] & FootprintCellFlags.Body) != 0;
            }

            if (!body)
            {
                throw new ArgumentException("a footprint needs at least one body cell");
            }

            _smoke = new FootprintPoint[smokeCount];
            for (int i = 0; i < smokeCount; i++)
            {
                _smoke[i] = smokePoints[i];
            }

            Width = width;
            Depth = depth;
            Anchor = anchor;
            Spawn = spawn;
            Entrance = entrance;
            Chimney = chimney;
        }

        /// <summary>Cells along x.</summary>
        public int Width { get; }

        /// <summary>Cells along z.</summary>
        public int Depth { get; }

        /// <summary>The cell the building stands on (its position's cell), in grid coordinates.</summary>
        public CellCoord Anchor { get; }

        /// <summary>Where a new brave appears (the original's shape point +4).</summary>
        public FootprintPoint Spawn { get; }

        /// <summary>The door point (the original's shape point +6).</summary>
        public FootprintPoint Entrance { get; }

        /// <summary>Where chimney smoke rises (the original uses its spawn point).</summary>
        public FootprintPoint Chimney { get; }

        /// <summary>Points for damage and scorch smoke (up to six in the original).</summary>
        public IReadOnlyList<FootprintPoint> SmokePoints => _smoke;

        /// <summary>
        /// Attach points (the original's shape +8: effects, chimney, the drum tower's guard on point 1, plan F9.18), from the
        /// anchor cell's centre like the other points.
        /// </summary>
        public IReadOnlyList<FootprintPoint> AttachPoints => _attach;

        /// <summary>Height above the ground of each attach point, world units.</summary>
        public IReadOnlyList<int> AttachHeights => _attachHeights;

        /// <summary>Flags of the cell at grid column <paramref name="x"/>, row <paramref name="z"/> (None outside the grid).</summary>
        public FootprintCellFlags this[int x, int z] =>
            x < 0 || x >= Width || z < 0 || z >= Depth ? FootprintCellFlags.None : _cells[x + (z * Width)];

        /// <inheritdoc />
        public bool Equals(FootprintShape other)
        {
            if (other == null || Width != other.Width || Depth != other.Depth || Anchor != other.Anchor || !Spawn.Equals(other.Spawn)
                || !Entrance.Equals(other.Entrance) || !Chimney.Equals(other.Chimney) || _smoke.Length != other._smoke.Length
                || _attach.Length != other._attach.Length)
            {
                return false;
            }

            for (int i = 0; i < _attach.Length; i++)
            {
                if (!_attach[i].Equals(other._attach[i]) || _attachHeights[i] != other._attachHeights[i])
                {
                    return false;
                }
            }

            for (int i = 0; i < _smoke.Length; i++)
            {
                if (!_smoke[i].Equals(other._smoke[i]))
                {
                    return false;
                }
            }

            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i] != other._cells[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as FootprintShape);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((Width * 397) ^ (Depth * 31) ^ Anchor.GetHashCode());
    }
}
