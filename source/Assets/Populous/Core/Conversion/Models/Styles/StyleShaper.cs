using System;
using System.Collections.Generic;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>
    /// The deformations that turn an original building into a new style's. Each one is a function of a point's original
    /// position, so the seams between faces stay closed, and eases in from the ground, so the footprint stays.
    /// Points are x, y, z triples; none of them changes its input.
    /// </summary>
    internal static class StyleShaper
    {
        private const double UnitsPerCell = 409.6;
        private const double Ground = 8; // points up to here are the footprint
        private const double PeakSpacing = 140.0;
        private const int CapFaces = 8;

        /// <summary>Bends the roofs only: bulge, flare, lower eaves, twist and lean, each measured from the nearest peak.</summary>
        public static double[] Reshape(double[] at, StyleFace[] faces, in RoofShape shape, Func<int, bool> isProtected)
        {
            var groups = new PointGroups(at.Length / 3);
            var roof = new SortedSet<int>();
            var wall = new HashSet<int>();
            var keep = new HashSet<int>();
            foreach (StyleFace face in faces)
            {
                if (!face.Drawn)
                {
                    continue;
                }

                groups.Join(face);
                if (face.IsRoofOrCrown)
                {
                    roof.UnionWith(face.Points);
                }
                else
                {
                    wall.UnionWith(face.Points);
                }

                if (IsKept(face, isProtected))
                {
                    keep.UnionWith(face.Points);
                }
            }

            // Small separate pieces with roof tiles (chimney caps) stay where they are.
            var facesOf = new Dictionary<int, int>();
            foreach (StyleFace face in faces)
            {
                if (face.Drawn)
                {
                    int group = groups.Of(face.Points[0]);
                    facesOf[group] = facesOf.TryGetValue(group, out int n) ? n + 1 : 1;
                }
            }

            HashSet<int> caps = CapZone(at, faces);
            var moving = new List<int>();
            foreach (int i in roof)
            {
                if (facesOf[groups.Of(i)] > CapFaces && !caps.Contains(i))
                {
                    moving.Add(i);
                }
            }

            double[] bent = (double[])at.Clone();
            List<(double X, double Z)> peaks = Peaks(at, moving);
            var owner = new int[at.Length / 3];
            var low = new double[peaks.Count];
            var high = new double[peaks.Count];
            Array.Fill(low, double.MaxValue);
            Array.Fill(high, double.MinValue);
            foreach (int i in moving)
            {
                int nearest = Nearest(peaks, at[i * 3], at[(i * 3) + 2]);
                owner[i] = nearest;
                low[nearest] = Math.Min(low[nearest], at[(i * 3) + 1]);
                high[nearest] = Math.Max(high[nearest], at[(i * 3) + 1]);
            }

            foreach (int i in moving)
            {
                if (keep.Contains(i))
                {
                    continue;
                }

                int c = owner[i];
                double eave = low[c], span = Math.Max(1e-6, high[c] - eave);
                double t = (at[(i * 3) + 1] - eave) / span;
                if (wall.Contains(i) && t < 0.05)
                {
                    continue;
                }

                double y = eave + (span * shape.Height * Math.Pow(t, 1.0 - shape.Bell));
                double k = 1.0;
                if (t < 0.2)
                {
                    k += shape.Flare * (1 - (t / 0.2));
                    y -= shape.Drop * (1 - (t / 0.2));
                }

                (double cx, double cz) = peaks[c];
                double dx = at[i * 3] - cx, dz = at[(i * 3) + 2] - cz;
                double cos = Math.Cos(shape.Twist * t), sin = Math.Sin(shape.Twist * t);
                Put(bent, i, cx + (((dx * cos) - (dz * sin)) * k) + (shape.Sweep * span * t * t), y, cz + (((dx * sin) + (dz * cos)) * k));
            }

            return bent;
        }

        /// <summary>Moves, scales and turns whole sub-buildings, each with a weight that fades around it.</summary>
        public static double[] EditParts(double[] at, StyleFace[] faces, double[] bent, IReadOnlyList<RoofPart> parts, Func<RoofPart, RoofPart, BodyEdit> edit)
        {
            var fence = new HashSet<int>();
            foreach (StyleFace face in faces)
            {
                if (face.Drawn && StyleTiles.IsFence(face.Tile))
                {
                    fence.UnionWith(face.Points);
                }
            }

            var move = new double[bent.Length];
            RoofPart main = parts[0];
            double[][] weights = WeightsOf(at, parts, fence);
            for (int p = 0; p < parts.Count; p++)
            {
                RoofPart part = parts[p];
                if (weights[p] == null)
                {
                    continue;
                }

                BodyEdit op = edit(main, part);
                for (int i = 0; i < bent.Length / 3; i++)
                {
                    double weight = weights[p][i];
                    if (weight <= 0)
                    {
                        continue;
                    }

                    double x = bent[i * 3], y = bent[(i * 3) + 1], z = bent[(i * 3) + 2];
                    double g = Math.Min(1.0, Math.Max(0.0, at[(i * 3) + 1]) / 150.0);
                    double turnX = 0, turnZ = 0;
                    if (op.Orbit != 0)
                    {
                        double rx = x - main.X, rz = z - main.Z;
                        turnX = (rx * Math.Cos(op.Orbit)) - (rz * Math.Sin(op.Orbit)) - rx;
                        turnZ = (rx * Math.Sin(op.Orbit)) + (rz * Math.Cos(op.Orbit)) - rz;
                    }

                    move[i * 3] += weight * (((x - part.X) * (op.Width - 1) * g) + (op.MoveX * UnitsPerCell) + turnX);
                    move[(i * 3) + 1] += weight * ((y * (op.Height - 1)) + (op.MoveY * UnitsPerCell * g));
                    move[(i * 3) + 2] += weight * (((z - part.Z) * (op.Width - 1) * g) + (op.MoveZ * UnitsPerCell) + turnZ);
                }
            }

            for (int i = 0; i < move.Length; i++)
            {
                move[i] += bent[i];
            }

            return move;
        }

        /// <summary>Scales the walls and moves each roof's eaves, top ring and apex; caps and protected tiles keep their shape.</summary>
        public static double[] Rings(double[] at, StyleFace[] faces, double[] bent, IReadOnlyList<RoofPart> parts, RingShape shape, Func<int, bool> isProtected)
        {
            HashSet<int> keep = CapZone(at, faces);
            foreach (StyleFace face in faces)
            {
                if (face.Drawn && IsKept(face, isProtected))
                {
                    keep.UnionWith(face.Points);
                }
            }

            double mainX = parts.Count > 0 ? parts[0].X : 0, mainZ = parts.Count > 0 ? parts[0].Z : 0;
            double[] moved = (double[])bent.Clone();
            for (int i = 0; i < moved.Length / 3; i++)
            {
                if (at[(i * 3) + 1] > Ground)
                {
                    double k = 1 + ((shape.BodyRadius - 1) * Math.Min(1.0, at[(i * 3) + 1] / 700.0));
                    Put(moved, i, mainX + ((moved[i * 3] - mainX) * k), moved[(i * 3) + 1] * shape.BodyHeight, mainZ + ((moved[(i * 3) + 2] - mainZ) * k));
                }
            }

            foreach (RoofPart part in parts)
            {
                if (part.Radius < RoofPart.MinRadius)
                {
                    continue;
                }

                double span = Math.Max(1.0, part.High - part.Low);
                double damp = Math.Min(1.0, 320.0 / part.Radius); // long ridges and ring roofs change less
                (double cx, double cz) = CentreOf(moved, part); // where it is now: about its old centre it would lean
                foreach (int i in part.Points)
                {
                    if (keep.Contains(i))
                    {
                        continue;
                    }

                    double t = (at[(i * 3) + 1] - part.Low) / span;
                    double eave = Clamp01(1 - (t / 0.3)), top = Clamp01((t - 0.6) / 0.3);
                    double k = 1 + ((shape.EaveRadius - 1) * eave) + ((shape.TopRadius - 1) * top * damp);
                    double apex = t > 0.97 ? shape.ApexRise : 0.0;
                    double rise = ((shape.EaveRise * eave) + (((shape.TopRise * top) + apex) * damp)) * span;
                    Put(moved, i, cx + ((moved[i * 3] - cx) * k), moved[(i * 3) + 1] + rise, cz + ((moved[(i * 3) + 2] - cz) * k));
                }
            }

            return moved;
        }

        /// <summary>The temple's own rings: eaves at 770, crown at 1,200, apex at 1,305, around x 0, z 98.</summary>
        public static double[] Temple(double[] at, StyleFace[] faces, RingShape shape)
        {
            const double CentreZ = 98.0;
            const double Eaves = 770;
            var roof = new HashSet<int>();
            var poles = new HashSet<int>();
            foreach (StyleFace face in faces)
            {
                if (face.IsRoofOrCrown)
                {
                    roof.UnionWith(face.Points);
                }

                if (face.Drawn && face.Tile == StyleTiles.TemplePole)
                {
                    poles.UnionWith(face.Points);
                }
            }

            double[] moved = (double[])at.Clone();
            for (int i = 0; i < at.Length / 3; i++)
            {
                double x = at[i * 3], y = at[(i * 3) + 1], z = at[(i * 3) + 2] - CentreZ;
                if (y > Ground)
                {
                    double r = Math.Sqrt((x * x) + (z * z));
                    double k = 1.0, newY = y * shape.BodyHeight;
                    if (y < 760 && r < 1150 && !(roof.Contains(i) && y > 560 && r > 790))
                    {
                        k = 1 + ((shape.BodyRadius - 1) * Math.Min(1, y / 700)); // drum and walls below the eaves
                    }
                    else if (roof.Contains(i) && y >= 740 && y < 800)
                    {
                        k = shape.EaveRadius;
                        newY += shape.EaveRise;
                    }
                    else if (y >= 1150 && y < 1260)
                    {
                        k = shape.TopRadius;
                        newY = y + ((shape.BodyHeight - 1) * Eaves) + shape.TopRise;
                    }
                    else if (y >= 1260)
                    {
                        newY = y + ((shape.BodyHeight - 1) * Eaves) + shape.ApexRise;
                    }

                    Put(moved, i, x * k, newY, CentreZ + (z * k));
                }

                if (poles.Contains(i))
                {
                    moved[i * 3] *= shape.PoleRadius;
                    moved[(i * 3) + 2] = CentreZ + ((moved[(i * 3) + 2] - CentreZ) * shape.PoleRadius);
                }
            }

            return moved;
        }

        // Points under and around the small separate roof caps (chimney and turret tops): they keep their shape.
        private static HashSet<int> CapZone(double[] at, StyleFace[] faces)
        {
            var groups = new PointGroups(at.Length / 3);
            foreach (StyleFace face in faces)
            {
                if (face.Drawn)
                {
                    groups.Join(face);
                }
            }

            var pieces = new Dictionary<int, List<StyleFace>>();
            foreach (StyleFace face in faces)
            {
                if (!face.Drawn)
                {
                    continue;
                }

                int group = groups.Of(face.Points[0]);
                if (!pieces.TryGetValue(group, out List<StyleFace> piece))
                {
                    pieces[group] = piece = new List<StyleFace>();
                }

                piece.Add(face);
            }

            var zone = new HashSet<int>();
            foreach (List<StyleFace> piece in pieces.Values)
            {
                if (piece.Count > CapFaces || !piece.Exists(face => face.IsRoof))
                {
                    continue;
                }

                var points = new SortedSet<int>();
                piece.ForEach(face => points.UnionWith(face.Points));
                double cx = 0, cz = 0, low = double.MaxValue, far = 0;
                foreach (int i in points)
                {
                    cx += at[i * 3];
                    cz += at[(i * 3) + 2];
                    low = Math.Min(low, at[(i * 3) + 1]);
                }

                cx /= points.Count;
                cz /= points.Count;
                foreach (int i in points)
                {
                    far = Math.Max(far, SquareDistance(at, i, cx, cz));
                }

                double r = Math.Max(60.0, Math.Sqrt(far)) * 1.4;
                for (int i = 0; i < at.Length / 3; i++)
                {
                    if (at[(i * 3) + 1] >= low - 220 && SquareDistance(at, i, cx, cz) <= r * r)
                    {
                        zone.Add(i);
                    }
                }
            }

            return zone;
        }

        // The roof points with no higher one near them.
        private static List<(double X, double Z)> Peaks(double[] at, List<int> roof)
        {
            var peaks = new List<(double X, double Z)>();
            foreach (int i in roof)
            {
                double x = at[i * 3], z = at[(i * 3) + 2];
                if (!roof.Exists(j => at[(j * 3) + 1] > at[(i * 3) + 1] && SquareDistance(at, j, x, z) < PeakSpacing * PeakSpacing))
                {
                    peaks.Add((x, z));
                }
            }

            return peaks;
        }

        private static int Nearest(List<(double X, double Z)> peaks, double x, double z)
        {
            int nearest = 0;
            double best = double.MaxValue;
            for (int i = 0; i < peaks.Count; i++)
            {
                double dx = peaks[i].X - x, dz = peaks[i].Z - z;
                double d = (dx * dx) + (dz * dz);
                if (d < best)
                {
                    best = d;
                    nearest = i;
                }
            }

            return nearest;
        }

        // 1 over the part, fading to 0 around it; the main building does not drag the points under the smaller ones.
        private static double WeightOf(double[] at, int i, RoofPart part, IReadOnlyList<RoofPart> parts)
        {
            double d = Math.Sqrt(SquareDistance(at, i, part.X, part.Z)) / part.Radius;
            for (int q = 1; part == parts[0] && q < parts.Count; q++)
            {
                RoofPart other = parts[q];
                if (other.Radius >= RoofPart.MinRadius && Math.Sqrt(SquareDistance(at, i, other.X, other.Z)) / other.Radius < 0.9
                    && at[(i * 3) + 1] > other.Low - 40)
                {
                    return 0;
                }
            }

            return d <= 1.05 ? 1.0 : Math.Max(0.0, 1 - ((d - 1.05) / 0.45));
        }

        // How much of each part's edit a point takes (null: a cap, left alone). A roof moves with its own part only, whole, so
        // it never leans or tears; the walls between parts share the edits, never more than one in all.
        private static double[][] WeightsOf(double[] at, IReadOnlyList<RoofPart> parts, HashSet<int> fence)
        {
            int count = at.Length / 3;
            var weights = new double[parts.Count][];
            var roofOf = new int[count];
            Array.Fill(roofOf, -1);
            for (int p = 0; p < parts.Count; p++)
            {
                if (p > 0 && parts[p].Radius < RoofPart.MinRadius)
                {
                    continue;
                }

                weights[p] = new double[count];
                foreach (int i in parts[p].Points)
                {
                    roofOf[i] = p;
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (fence.Contains(i))
                {
                    continue;
                }

                if (roofOf[i] >= 0)
                {
                    weights[roofOf[i]][i] = 1.0;
                    continue;
                }

                double sum = 0;
                for (int p = 0; p < parts.Count; p++)
                {
                    if (weights[p] != null)
                    {
                        weights[p][i] = WeightOf(at, i, parts[p], parts);
                        sum += weights[p][i];
                    }
                }

                for (int p = 0; p < parts.Count && sum > 1.0; p++)
                {
                    if (weights[p] != null)
                    {
                        weights[p][i] /= sum;
                    }
                }
            }

            return weights;
        }

        private static (double X, double Z) CentreOf(double[] at, RoofPart part)
        {
            double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
            foreach (int i in part.Points)
            {
                minX = Math.Min(minX, at[i * 3]);
                maxX = Math.Max(maxX, at[i * 3]);
                minZ = Math.Min(minZ, at[(i * 3) + 2]);
                maxZ = Math.Max(maxZ, at[(i * 3) + 2]);
            }

            return ((minX + maxX) / 2, (minZ + maxZ) / 2);
        }

        private static bool IsKept(StyleFace face, Func<int, bool> isProtected) =>
            face.Tile == StyleTiles.Chimney || (isProtected != null && isProtected(face.Tile));

        private static double SquareDistance(double[] at, int i, double x, double z)
        {
            double dx = at[i * 3] - x, dz = at[(i * 3) + 2] - z;
            return (dx * dx) + (dz * dz);
        }

        private static double Clamp01(double value) => Math.Max(0.0, Math.Min(1.0, value));

        private static void Put(double[] at, int i, double x, double y, double z)
        {
            at[i * 3] = x;
            at[(i * 3) + 1] = y;
            at[(i * 3) + 2] = z;
        }
    }
}
