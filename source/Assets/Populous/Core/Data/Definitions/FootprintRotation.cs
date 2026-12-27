using System;
using Populous.Core.Spatial;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Turns a footprint shape a quarter turn, the way the original's four shapes of a building relate: a cell at (x, z) goes
    /// to (z, width − 1 − x); a corner-point flag (level, sea level) at (x, z) goes to (z, width − x); the anchor turns like a
    /// cell; points (world units from the anchor cell's centre) go from (x, z) to (z, −x), within one 1/8 cell of the
    /// original's rounded values.
    /// </summary>
    public static class FootprintRotation
    {
        /// <summary>World units of one cell.</summary>
        public const int CellUnits = 512;

        private const FootprintCellFlags PointFlags = FootprintCellFlags.Level | FootprintCellFlags.SeaLevel;

        /// <summary>The shape of <paramref name="definition"/> at <paramref name="quarter"/> quarter turns (0 … 3).</summary>
        public static FootprintShape ShapeAt(FootprintDefinition definition, int quarter)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            quarter &= 3;
            if (definition.HasShapePerHeading)
            {
                return definition.Shapes[quarter];
            }

            FootprintShape shape = definition.Shapes[0];
            for (int i = 0; i < quarter; i++)
            {
                shape = Turn(shape);
            }

            return shape;
        }

        /// <summary><paramref name="shape"/> turned one quarter.</summary>
        /// <exception cref="ArgumentException">A level point on the grid's first column, which would turn outside the grid.</exception>
        public static FootprintShape Turn(FootprintShape shape)
        {
            if (shape == null)
            {
                throw new ArgumentNullException(nameof(shape));
            }

            int width = shape.Depth;
            int depth = shape.Width;
            var cells = new FootprintCellFlags[width * depth];
            for (int z = 0; z < shape.Depth; z++)
            {
                for (int x = 0; x < shape.Width; x++)
                {
                    FootprintCellFlags flags = shape[x, z];
                    FootprintCellFlags cellFlags = flags & ~PointFlags;
                    FootprintCellFlags pointFlags = flags & PointFlags;
                    if (cellFlags != FootprintCellFlags.None)
                    {
                        cells[z + ((shape.Width - 1 - x) * width)] |= cellFlags;
                    }

                    if (pointFlags != FootprintCellFlags.None)
                    {
                        int pz = shape.Width - x;
                        if (pz >= depth)
                        {
                            throw new ArgumentException("a level point on the first column of a footprint cannot turn inside its grid");
                        }

                        cells[z + (pz * width)] |= pointFlags;
                    }
                }
            }

            var smoke = new FootprintPoint[shape.SmokePoints.Count];
            for (int i = 0; i < smoke.Length; i++)
            {
                smoke[i] = TurnPoint(shape.SmokePoints[i]);
            }

            var attach = new FootprintPoint[shape.AttachPoints.Count];
            for (int i = 0; i < attach.Length; i++)
            {
                attach[i] = TurnPoint(shape.AttachPoints[i]);
            }

            var anchor = new CellCoord(shape.Anchor.Z, shape.Width - 1 - shape.Anchor.X);
            return new FootprintShape(width, depth, anchor, TurnPoint(shape.Spawn), TurnPoint(shape.Entrance), TurnPoint(shape.Chimney), smoke, cells, attach,
                shape.AttachHeights);
        }

        /// <summary>A point turned one quarter about the anchor cell's centre.</summary>
        public static FootprintPoint TurnPoint(FootprintPoint point) => new FootprintPoint(point.Z, -point.X, point.Size);
    }
}
