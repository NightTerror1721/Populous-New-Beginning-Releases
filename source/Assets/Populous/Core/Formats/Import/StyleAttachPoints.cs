using System;
using Populous.Data.Definitions;
using Populous.Formats.Models;

namespace Populous.Formats.Import
{
    /// <summary>
    /// Where the attach points of building styles 5-8 go. A style's model is an original one with its points moved
    /// (<see cref="OriginalBuildingModels.StyleSourceLayer"/>, or the mean of the four), so its chimney and its guard's seat
    /// move as the model does around them: the mean move of the nearest points, the nearer the more. Integers only: every
    /// player's import gives the same numbers. Pure.
    /// </summary>
    internal static class StyleAttachPoints
    {
        // Model points in 1/128 of a world unit (point · scale; 65,536 is one cell); a height unit is two along the ground.
        private const int PerUnit = 128;
        private const int PerHeightUnit = 256;

        // Points up to this many times as far as the nearest one count (in tenths), and never closer than Near.
        private const int Reach = 17;
        private const int Near = 48;

        /// <summary>
        /// The offsets of each of the moved attach points (<see cref="BuildingDefinition.MovedAttachPoints"/> sets in one) of
        /// owner layer <paramref name="layer"/>'s record, from its source's <paramref name="offsets"/>; those as they are
        /// without the styles' models or the shapes.
        /// </summary>
        public static int[] Move(int[] offsets, int record, OriginalBuildingModels.Rule rule, int look, int layer, OriginalModelBank bank, OriginalShape[] shapes)
        {
            int first = OriginalBuildingModels.RecordOf(record, rule, look, 0);
            int style = OriginalBuildingModels.RecordOf(record, rule, look, layer);
            if (bank == null || shapes == null || style >= bank.Count || bank[style].IsEmpty)
            {
                return offsets;
            }

            OriginalModel moved = bank[style];
            long[] from = SourceOf(bank, record, rule, look, layer, moved.PointCount);
            int shapeIndex = bank[first].ShapeOf(0);
            if (from == null || shapeIndex >= shapes.Length)
            {
                return offsets;
            }

            OriginalShape shape = shapes[shapeIndex];
            var all = new int[offsets.Length * BuildingDefinition.MovedAttachPoints];
            FootprintShape footprint = FootprintImporter.Convert(shape, "style");
            for (int point = 0; point < BuildingDefinition.MovedAttachPoints; point++)
            {
                Array.Copy(offsets, 0, all, point * offsets.Length, offsets.Length);
                if (point >= footprint.AttachPoints.Count)
                {
                    continue;
                }

                FootprintPoint at = footprint.AttachPoints[point];
                (int x, int height, int z) = MoveAt(bank, in moved, from, (at.X + offsets[0]) * PerUnit, (footprint.AttachHeights[point] + offsets[1]) * PerHeightUnit,
                    (at.Z + offsets[2]) * PerUnit);
                var turned = new FootprintPoint(x, z);
                for (int quarter = 0; quarter < 4; quarter++)
                {
                    int i = (point * offsets.Length) + (quarter * 3);
                    all[i] += turned.X;
                    all[i + 1] += height;
                    all[i + 2] += turned.Z;
                    turned = FootprintRotation.TurnPoint(turned);
                }
            }

            return all;
        }

        // The points the style's were moved from; null when they are not the same mesh.
        private static long[] SourceOf(OriginalModelBank bank, int record, OriginalBuildingModels.Rule rule, int look, int layer, int points)
        {
            int source = OriginalBuildingModels.StyleSourceLayer(OriginalBuildingModels.RecordOf(record, rule, look, 0), layer);
            var sum = new long[points * 3];
            int count = 0;
            for (int l = 0; l < OriginalBuildingModels.OriginalLayers; l++)
            {
                int number = OriginalBuildingModels.RecordOf(record, rule, look, l);
                if (source >= 0 && l != source)
                {
                    continue;
                }

                if (number >= bank.Count || bank[number].PointCount != points)
                {
                    return null;
                }

                OriginalModel item = bank[number];
                for (int i = 0; i < points; i++)
                {
                    OriginalModelPoint p = bank.PointOf(in item, i);
                    sum[i * 3] += (long)p.X * item.Scale;
                    sum[(i * 3) + 1] += (long)p.Y * item.Scale;
                    sum[(i * 3) + 2] += (long)p.Z * item.Scale;
                }

                count++;
            }

            for (int i = 0; i < sum.Length; i++)
            {
                sum[i] /= count;
            }

            return sum;
        }

        // The move, in world units, of the model around a place given in 1/128 units.
        private static (int X, int Height, int Z) MoveAt(OriginalModelBank bank, in OriginalModel moved, long[] from, long x, long y, long z)
        {
            int count = from.Length / 3;
            var far = new long[count];
            long nearest = long.MaxValue;
            for (int i = 0; i < count; i++)
            {
                long dx = (from[i * 3] - x) / PerUnit;
                long dy = (from[(i * 3) + 1] - y) / PerUnit;
                long dz = (from[(i * 3) + 2] - z) / PerUnit;
                far[i] = Math.Max((long)Near * Near, (dx * dx) + (dy * dy) + (dz * dz));
                nearest = Math.Min(nearest, far[i]);
            }

            long weights = 0, sumX = 0, sumY = 0, sumZ = 0;
            for (int i = 0; i < count; i++)
            {
                if (far[i] * 100 > nearest * Reach * Reach)
                {
                    continue;
                }

                long weight = nearest * 1000 / far[i];
                OriginalModelPoint p = bank.PointOf(in moved, i);
                sumX += weight * (((long)p.X * moved.Scale) - from[i * 3]);
                sumY += weight * (((long)p.Y * moved.Scale) - from[(i * 3) + 1]);
                sumZ += weight * (((long)p.Z * moved.Scale) - from[(i * 3) + 2]);
                weights += weight;
            }

            return ((int)(sumX / weights / PerUnit), (int)(sumY / weights / PerHeightUnit), (int)(sumZ / weights / PerUnit));
        }
    }
}
