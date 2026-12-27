using System;
using System.Collections.Generic;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>A sub-building: a connected piece of roof (a cone or a ridge) with its circle on the ground.</summary>
    internal sealed class RoofPart
    {
        /// <summary>Parts with a smaller radius (chimney and turret caps) are left alone.</summary>
        public const double MinRadius = 150.0;

        private const int MinPoints = 5;

        private RoofPart(SortedSet<int> points, double[] at)
        {
            Points = points;
            double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
            Low = double.MaxValue;
            High = double.MinValue;
            foreach (int i in points)
            {
                minX = Math.Min(minX, at[i * 3]);
                maxX = Math.Max(maxX, at[i * 3]);
                Low = Math.Min(Low, at[(i * 3) + 1]);
                High = Math.Max(High, at[(i * 3) + 1]);
                minZ = Math.Min(minZ, at[(i * 3) + 2]);
                maxZ = Math.Max(maxZ, at[(i * 3) + 2]);
            }

            X = (minX + maxX) / 2;
            Z = (minZ + maxZ) / 2;
            double far = 0;
            foreach (int i in points)
            {
                double dx = at[i * 3] - X, dz = at[(i * 3) + 2] - Z;
                far = Math.Max(far, (dx * dx) + (dz * dz));
            }

            Radius = Math.Max(60.0, Math.Sqrt(far));
        }

        /// <summary>Centre.</summary>
        public double X { get; }

        /// <summary>Centre.</summary>
        public double Z { get; }

        /// <summary>Height of the eaves.</summary>
        public double Low { get; }

        /// <summary>Height of the peak.</summary>
        public double High { get; }

        /// <summary>Radius around the centre.</summary>
        public double Radius { get; }

        /// <summary>Its points.</summary>
        public SortedSet<int> Points { get; }

        /// <summary>The parts of a building, the main one first.</summary>
        public static List<RoofPart> Find(double[] at, StyleFace[] faces)
        {
            var groups = new PointGroups(at.Length / 3);
            foreach (StyleFace face in faces)
            {
                if (face.IsRoofOrCrown)
                {
                    groups.Join(face);
                }
            }

            var order = new List<SortedSet<int>>();
            var byGroup = new Dictionary<int, SortedSet<int>>();
            foreach (StyleFace face in faces)
            {
                if (!face.IsRoofOrCrown)
                {
                    continue;
                }

                int group = groups.Of(face.Points[0]);
                if (!byGroup.TryGetValue(group, out SortedSet<int> points))
                {
                    byGroup[group] = points = new SortedSet<int>();
                    order.Add(points);
                }

                points.UnionWith(face.Points);
            }

            var parts = new List<RoofPart>();
            foreach (SortedSet<int> points in order)
            {
                if (points.Count < MinPoints)
                {
                    continue;
                }

                var part = new RoofPart(points, at);
                int before = parts.Count; // after the parts of the same bulk, so the order never depends on the sort
                while (before > 0 && parts[before - 1].Bulk < part.Bulk)
                {
                    before--;
                }

                parts.Insert(before, part);
            }

            return parts;
        }

        private double Bulk => Radius * (High - Low + 1);
    }
}
