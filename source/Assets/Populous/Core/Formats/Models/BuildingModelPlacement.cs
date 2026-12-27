using System;

namespace Populous.Formats.Models
{
    /// <summary>
    /// Where the original draws a building's model relative to its anchor cell: the building's position starts at its anchor
    /// cell's corner and is moved to the corner of the shape's inner rectangle (the footprint less its one-cell ring) plus the
    /// model's offset less its bounding box minimum, turned with the heading. The shape points stay measured from the anchor
    /// cell, so a model whose box is not centred on that cell (even-sized shapes, the balloon hut, the boathouse) stands off
    /// it. Pure.
    /// </summary>
    public static class BuildingModelPlacement
    {
        private const int HalfCell = 256;

        /// <summary>
        /// Writes, for each heading quarter, the model origin relative to the anchor cell's centre in world units (x at
        /// 2q, z at 2q + 1 of <paramref name="offsets"/>); false when the record has no shape for every quarter.
        /// </summary>
        public static bool TryOffsets(OriginalModel model, OriginalShape[] shapes, Span<int> offsets)
        {
            if (shapes == null || offsets.Length < 8)
            {
                return false;
            }

            for (int quarter = 0; quarter < 4; quarter++)
            {
                int index = model.ShapeOf(quarter);
                if (index <= 0 || index >= shapes.Length || shapes[index] == null)
                {
                    return false;
                }

                OriginalShape shape = shapes[index];
                // Inner corner and size, from the anchor cell's corner (C = 0), world units.
                int ix = -(shape.AnchorX - 2) * HalfCell;
                int iz = -(shape.AnchorZ - 2) * HalfCell;
                int wi = ((2 * shape.Width) - 4) * HalfCell;
                int di = ((2 * shape.Depth) - 4) * HalfCell;
                int ox = model.OffsetX - model.MinX;
                int oz = model.OffsetZ - model.MinZ;
                int mx;
                int mz;
                switch (quarter)
                {
                    case 0:
                        mx = ix + ox;
                        mz = iz + oz;
                        break;
                    case 1:
                        mx = ix + oz;
                        mz = iz + di - ox;
                        break;
                    case 2:
                        mx = ix + wi - ox;
                        mz = iz + di - oz;
                        break;
                    default:
                        mx = ix + wi - oz;
                        mz = iz + ox;
                        break;
                }

                offsets[2 * quarter] = mx - HalfCell;
                offsets[(2 * quarter) + 1] = mz - HalfCell;
            }

            return true;
        }
    }
}
