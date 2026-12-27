using System;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Formats.Models;

namespace Populous.Formats.Import
{
    /// <summary>
    /// <c>shapes.dat</c> records → <see cref="FootprintDefinition"/> (plan F9, D1). A building's four shapes are consecutive
    /// records from its heading-0 shape. Mask bits 0x01 / 0x02 / 0x04 / 0x20 / 0x08 / 0x80 become body / level / clear /
    /// rear / coast / sea-level; the entrance is the cell of the entrance point (0x10, the centre mark, is not needed). Points become world units from the centre of the
    /// anchor cell. When the next three records are the first one turned (<see cref="FootprintRotation"/>; points within
    /// one 1/8 cell; smoke points are not compared) only the first is kept, otherwise all four.
    /// </summary>
    public static class FootprintImporter
    {
        /// <summary>Largest gap between a turned point and the original's, world units (one 1/8 cell).</summary>
        public const int PointTolerance = 64;

        /// <summary>The footprint <paramref name="id"/> from the four shapes starting at <paramref name="firstShape"/>.</summary>
        /// <exception cref="ArgumentException">A shape index outside the list or an odd anchor.</exception>
        public static FootprintDefinition Import(string id, OriginalShape[] shapes, int firstShape, ImportReport report)
        {
            if (shapes == null)
            {
                throw new ArgumentNullException(nameof(shapes));
            }

            if (firstShape < 0 || firstShape + 3 >= shapes.Length)
            {
                throw new ArgumentException("footprint \"" + id + "\": shapes " + firstShape + " … " + (firstShape + 3) + " are not in the file");
            }

            var own = new FootprintShape[4];
            for (int h = 0; h < 4; h++)
            {
                own[h] = Convert(shapes[firstShape + h], id);
            }

            FootprintShape turned = own[0];
            for (int h = 1; h < 4; h++)
            {
                turned = FootprintRotation.Turn(turned);
                if (!SameCells(turned, own[h]) || !Near(turned, own[h]))
                {
                    report?.Warn("footprint " + id + ": heading " + h + " is not the first shape turned; the four shapes are kept");
                    return new FootprintDefinition(id, own);
                }
            }

            return new FootprintDefinition(id, new[] { own[0] });
        }

        /// <summary>One record as a footprint shape.</summary>
        public static FootprintShape Convert(OriginalShape shape, string id)
        {
            if ((shape.AnchorX & 1) != 0 || (shape.AnchorZ & 1) != 0)
            {
                throw new ArgumentException("footprint \"" + id + "\": the anchor is not on a cell");
            }

            var cells = new FootprintCellFlags[shape.Width * shape.Depth];
            for (int z = 0; z < shape.Depth; z++)
            {
                for (int x = 0; x < shape.Width; x++)
                {
                    cells[x + (z * shape.Width)] = Flags(shape.MaskAt(x, z));
                }
            }

            // The original's offsets are from the anchor cell's corner (the original keeps buildings at x = cell × 512): ours
            // are from its centre.
            int originX = (shape.AnchorX * 256) + (FootprintRotation.CellUnits / 2);
            int originZ = (shape.AnchorZ * 256) + (FootprintRotation.CellUnits / 2);
            var spawn = new FootprintPoint((shape.SpawnX * 64) - originX, (shape.SpawnZ * 64) - originZ);
            var entrance = new FootprintPoint((shape.EntranceX * 64) - originX, (shape.EntranceZ * 64) - originZ);
            var attach = new FootprintPoint[shape.AttachCount];
            var attachHeights = new int[shape.AttachCount];
            for (int i = 0; i < attach.Length; i++)
            {
                attach[i] = new FootprintPoint((shape.AttachX(i) * 32) - originX, (shape.AttachZ(i) * 32) - originZ);
                attachHeights[i] = shape.AttachHeight(i) * 16;
            }

            var smoke = new FootprintPoint[shape.SmokeCount];
            for (int i = 0; i < smoke.Length; i++)
            {
                smoke[i] = new FootprintPoint((shape.SmokeX(i) * 32) - originX, (shape.SmokeZ(i) * 32) - originZ, shape.SmokeSize(i) + 1);
            }

            // The door cell is the cell of the entrance point (Krampus, 1.5 capture 2026-11-25: the door faces the default
            // camera, −z at heading 0, where the entrance point is; mask bit 0x20 is on the opposite side and becomes Rear).
            int doorX = shape.AnchorX / 2 + FloorDiv(entrance.X + (FootprintRotation.CellUnits / 2), FootprintRotation.CellUnits);
            int doorZ = shape.AnchorZ / 2 + FloorDiv(entrance.Z + (FootprintRotation.CellUnits / 2), FootprintRotation.CellUnits);
            if (doorX >= 0 && doorX < shape.Width && doorZ >= 0 && doorZ < shape.Depth)
            {
                cells[doorX + (doorZ * shape.Width)] |= FootprintCellFlags.Entrance;
            }

            // The original's chimney smoke rises from the spawn point.
            return new FootprintShape(shape.Width, shape.Depth, new CellCoord(shape.AnchorX / 2, shape.AnchorZ / 2), spawn, entrance, spawn,
                smoke, cells, attach, attachHeights);
        }

        private static int FloorDiv(int value, int divisor) => value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);

        /// <summary>Our flags of a mask byte (the door comes from the entrance point, not the mask).</summary>
        public static FootprintCellFlags Flags(byte mask)
        {
            FootprintCellFlags flags = FootprintCellFlags.None;
            if ((mask & 0x01) != 0)
            {
                flags |= FootprintCellFlags.Body;
            }

            if ((mask & 0x02) != 0)
            {
                flags |= FootprintCellFlags.Level;
            }

            if ((mask & 0x04) != 0)
            {
                flags |= FootprintCellFlags.Clear;
            }

            if ((mask & 0x08) != 0)
            {
                flags |= FootprintCellFlags.Coast;
            }

            if ((mask & 0x10) != 0)
            {
                flags |= FootprintCellFlags.Launch;
            }

            if ((mask & 0x20) != 0)
            {
                flags |= FootprintCellFlags.Rear;
            }

            if ((mask & 0x80) != 0)
            {
                flags |= FootprintCellFlags.SeaLevel;
            }

            return flags;
        }

        /// <summary>Same size, anchor and cells.</summary>
        public static bool SameCells(FootprintShape a, FootprintShape b)
        {
            if (a.Width != b.Width || a.Depth != b.Depth || a.Anchor != b.Anchor)
            {
                return false;
            }

            for (int z = 0; z < a.Depth; z++)
            {
                for (int x = 0; x < a.Width; x++)
                {
                    if (a[x, z] != b[x, z])
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Spawn and entrance points within <see cref="PointTolerance"/>. Smoke points are not compared: the original lists
        /// them in another order (and count) per heading; turned ones are as good for a puff of smoke.
        /// </summary>
        public static bool Near(FootprintShape a, FootprintShape b) => Near(a.Spawn, b.Spawn) && Near(a.Entrance, b.Entrance);

        private static bool Near(FootprintPoint a, FootprintPoint b) =>
            Math.Abs(a.X - b.X) <= PointTolerance && Math.Abs(a.Z - b.Z) <= PointTolerance;
    }
}
