using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Height operations of the terrain spells and the original's landscape tools (plan F10.16–F10.17, D21). Each works on the
    /// grid points (point x z stands at the corner of cell x z) through <see cref="HeightLayer.Set"/>, so heights stay in
    /// 0 … 1,024 and the changed region is refreshed once at the end of the tick (terrain data, navigation, buildings, the
    /// aftermath). Random draws come from the caller's stream (an effect's), so a match replays the same terrain.
    /// </summary>
    public static class TerrainEditor
    {
        /// <summary>Where grid point x z stands.</summary>
        public static WorldCoord PointPosition(int x, int z) => WorldCoord.FromUnits(x * MapMetrics.UnitsPerCell, z * MapMetrics.UnitsPerCell);

        /// <summary>The grid point of the cell holding <paramref name="at"/> (its corner; the original rounds down the same way).</summary>
        public static CellCoord NearestPoint(MapMetrics metrics, WorldCoord at) => metrics.CellOf(at);

        /// <summary>
        /// One ring of the ground shockwave: every point of the square of <paramref name="ring"/> + 2 points around the
        /// centre's point that lies within <paramref name="ring"/> · 512 of that point (in the original: Euclidean, floor
        /// square root, wrapped) and within 512 of the ring's middle (<paramref name="ring"/> · 256) moves by
        /// <paramref name="amount"/>; with <paramref name="skipSea"/> the points at height 0 stay (the raise does, the putting
        /// back does not).
        /// </summary>
        public static void RippleRing(HeightLayer heights, WorldCoord centre, int ring, int amount, bool skipSea)
        {
            if (amount == 0 || ring <= 0)
            {
                return;
            }

            MapMetrics metrics = heights.Metrics;
            CellCoord c = NearestPoint(metrics, centre);
            WorldCoord origin = PointPosition(c.X, c.Z);
            int reach = ring + 2;
            int outer = ring * MapMetrics.UnitsPerCell;
            int middle = ring * (MapMetrics.UnitsPerCell / 2);
            for (int dz = -reach; dz < reach; dz++)
            {
                for (int dx = -reach; dx < reach; dx++)
                {
                    int x = c.X + dx;
                    int z = c.Z + dz;
                    int d = metrics.DistanceUnits(origin, PointPosition(x, z));
                    if (d >= outer || Math.Abs(d - middle) >= MapMetrics.UnitsPerCell)
                    {
                        continue;
                    }

                    int h = heights[x, z];
                    if (skipSea && h == 0)
                    {
                        continue;
                    }

                    heights.Set(x, z, h + amount);
                }
            }
        }

        /// <summary>
        /// One turn of the Flatten spell: every point of the round rings 0 … <paramref name="rings"/> around the centre's point
        /// (MWSEARCH) within <paramref name="radius"/> of the centre moves 1/<paramref name="turnsLeft"/> of the way to
        /// <paramref name="target"/> (C truncation).
        /// </summary>
        public static void FlattenStep(HeightLayer heights, WorldCoord centre, int radius, int target, int turnsLeft, int rings)
        {
            MapMetrics metrics = heights.Metrics;
            CellCoord c = NearestPoint(metrics, centre);
            long r = Math.Max(0, radius);
            int reach = (rings + 1) * (rings + 1);
            for (int dz = -rings; dz <= rings; dz++)
            {
                for (int dx = -rings; dx <= rings; dx++)
                {
                    if ((dx * dx) + (dz * dz) >= reach)
                    {
                        continue; // the round rings leave the square's corners out
                    }

                    int x = c.X + dx;
                    int z = c.Z + dz;
                    if (!metrics.IsWithinUnits(centre, PointPosition(x, z), (int)Math.Min(r, int.MaxValue)))
                    {
                        continue;
                    }

                    int h = heights[x, z];
                    if (h != target)
                    {
                        heights.Set(x, z, h + ((target - h) / Math.Max(1, turnsLeft)));
                    }
                }
            }
        }

        /// <summary>
        /// One point of the Land bridge: the line height <paramref name="line"/> raised to at least
        /// <paramref name="minHeight"/> (90) and held within <paramref name="maxChange"/> (LAND_BRIDGE_MAX_CHANGE 256) of the
        /// point's height; when it differs the point moves (wanted − now) / <paramref name="divisor"/> (C truncation; the
        /// original's 64 − counter), clamped to 0 … 1,024. Points above the line come down (never below
        /// <paramref name="minHeight"/>). True when the wanted height differed (even when the step truncated to 0).
        /// </summary>
        public static bool RaiseLinePoint(HeightLayer heights, int x, int z, int line, int divisor, int maxChange, int minHeight)
        {
            int h = heights[x, z];
            int want = Math.Max(minHeight, line);
            if (Math.Abs(want - h) > maxChange)
            {
                want = want > h ? h + maxChange : h - maxChange;
            }

            if (want == h)
            {
                return false;
            }

            heights.Set(x, z, h + ((want - h) / Math.Max(1, divisor)));
            return true; // the original rebuilds and notifies even when the step truncates to 0
        }

        /// <summary>
        /// Hydraulic erosion of a patch: the (2·<paramref name="radius"/>)² points around <paramref name="cell"/>; each inner
        /// point finds its steepest lower neighbour of 8 (diagonals × 1/√2), the flow runs from the highest points down, and
        /// each point loses (normalised flow + ½) × slope × 0.76 and slope × 0.06 (each × 0.75 … 1.25 at random), three
        /// quarters of the second part landing on its lower neighbour. Sea points sink to −50 while it runs, so they stay sea
        /// (all but the first, corner point when it is the running maximum: the original's quirk). The neighbours are tried in
        /// the original's order (0, −1), (−1, 0), (+1, 0), (0, +1), (−1, −1), (+1, −1), (−1, +1), (+1, +1), the first strict
        /// maximum winning. Rows (z) outer, points (x) inner; no allocation (the patch is on the stack, at most 32 × 32
        /// points).
        /// </summary>
        public static void ErodePatch(HeightLayer heights, CellCoord cell, int radius, ref uint rng)
        {
            int n = Math.Max(3, Math.Min(MaxErodeSide, radius * 2));
            int x0 = cell.X - radius;
            int z0 = cell.Z - radius;
            int size = n * n;
            Span<int> buffer = stackalloc int[MaxErodeSide * MaxErodeSide * 4];
            Span<int> h = buffer.Slice(0, size);
            Span<int> slope = buffer.Slice(size, size);
            Span<int> down = buffer.Slice(size * 2, size);
            Span<int> flow = buffer.Slice(size * 3, size);
            flow.Clear();
            int top = -99999; // the running maximum starts at −99,999 (16.16)
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    int v = heights[x0 + i, z0 + j] << 16;
                    if (v > top)
                    {
                        top = v;
                    }
                    else if (v < 1)
                    {
                        v = -50 << 16; // the sea sinks (not the first point when it is the maximum so far)
                    }

                    h[(j * n) + i] = v;
                    slope[(j * n) + i] = -1;
                    down[(j * n) + i] = -1;
                }
            }

            if (top <= 0)
            {
                return;
            }

            for (int j = 1; j < n - 1; j++)
            {
                for (int i = 1; i < n - 1; i++)
                {
                    int self = (j * n) + i;
                    int best = -100000;
                    int bestIndex = -1;
                    for (int k = 0; k < 8; k++)
                    {
                        int ni = i + NeighbourX[k];
                        int nj = j + NeighbourZ[k];
                        int s = h[self] - h[(nj * n) + ni];
                        if (k >= 4)
                        {
                            s = (int)(((long)s * 0xb505) >> 16);
                        }

                        if (s > best)
                        {
                            best = s;
                            bestIndex = (nj * n) + ni;
                        }
                    }

                    slope[self] = best;
                    down[self] = bestIndex;
                }
            }

            int maxFlow = 0;
            for (int band = top; band >= 0; band -= 2 << 16)
            {
                int low = band - (2 << 16);
                for (int j = 1; j < n - 1; j++)
                {
                    for (int i = 1; i < n - 1; i++)
                    {
                        int self = (j * n) + i;
                        if (h[self] <= band && h[self] > low && slope[self] >= 0 && down[self] >= 0)
                        {
                            flow[down[self]] += flow[self] + 1;
                            maxFlow = Math.Max(maxFlow, flow[down[self]]);
                        }

                        maxFlow = Math.Max(maxFlow, flow[self]);
                    }
                }
            }

            long norm = maxFlow > 0 ? (1L << 32) / ((long)maxFlow << 16) : 0;
            for (int j = 1; j < n - 1; j++)
            {
                for (int i = 1; i < n - 1; i++)
                {
                    int self = (j * n) + i;
                    if (h[self] <= 0 || slope[self] < 0 || down[self] < 0)
                    {
                        continue;
                    }

                    long carved = 0;
                    if (flow[self] > 1)
                    {
                        long f = (((long)flow[self] << 16) * norm) >> 16;
                        long v = ((f + 0x8000) * slope[self]) >> 16;
                        v = (v * 50000) >> 16;
                        carved = (v * Jitter(ref rng)) >> 16;
                    }

                    long worn = (((long)slope[self] * 4000) >> 16) * Jitter(ref rng) >> 16;
                    h[self] -= (int)(carved + worn);
                    h[down[self]] += (int)((worn * 0xc000) >> 16);
                }
            }

            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    int before = heights[x0 + i, z0 + j];
                    int after = Math.Max(0, h[(j * n) + i]) >> 16;
                    if (after != before)
                    {
                        heights.Set(x0 + i, z0 + j, after);
                    }
                }
            }
        }

        /// <summary>
        /// One point of the Earthquake's fault (turn 60): point (<paramref name="x"/>, <paramref name="z"/>) within
        /// <paramref name="radius"/> of <paramref name="centre"/> (the target's grid point; in the original: Euclidean, floor
        /// square root, wrapped) sinks by (radius − d) · <paramref name="depth"/> / radius, rounded towards 0 (sea points too,
        /// never below 0). False, and nothing changes, beyond the radius.
        /// </summary>
        public static bool FaultPoint(HeightLayer heights, WorldCoord centre, int x, int z, int radius, int depth)
        {
            int d = heights.Metrics.DistanceUnits(centre, PointPosition(x, z));
            if (d >= radius)
            {
                return false;
            }

            heights.Set(x, z, heights[x, z] - (int)((long)(radius - d) * depth / radius));
            return true;
        }

        /// <summary>
        /// One turn of the Volcano's cone (turns 81–139): over the (2·<paramref name="half"/>)² points cx − half … cx + half −
        /// 1 round the centre's grid point, by their distance from that point (in the original: point to point, wrapped, floor
        /// square root), the slope rises linearly from 0 at <paramref name="outer"/> to 1,024 at <paramref name="rim"/> (never
        /// lowering), and inside the rim the crater falls along a cosine to 0 at <paramref name="rim"/> −
        /// <paramref name="lip"/>, flat (1) beyond; each point moves 1/<paramref name="turnsLeft"/> of the way.
        /// </summary>
        public static void ConeStep(HeightLayer heights, WorldCoord centre, int half, int outer, int rim, int lip, int turnsLeft)
        {
            MapMetrics metrics = heights.Metrics;
            CellCoord c = NearestPoint(metrics, centre);
            WorldCoord origin = PointPosition(c.X, c.Z);
            for (int dz = -half; dz < half; dz++)
            {
                for (int dx = -half; dx < half; dx++)
                {
                    int x = c.X + dx;
                    int z = c.Z + dz;
                    int d = metrics.DistanceUnits(origin, PointPosition(x, z));
                    if (d >= outer)
                    {
                        continue;
                    }

                    int h = heights[x, z];
                    int e = d - rim;
                    int want;
                    if (e < 0)
                    {
                        want = -e <= lip ? (Angle.FromSteps((-e * Angle.HalfTurn) / rim).Cos().Raw * HeightLayer.MaxHeight) >> 16 : 1;
                        if (h == want)
                        {
                            continue;
                        }
                    }
                    else
                    {
                        want = (int)((long)(outer - d) * HeightLayer.MaxHeight / Math.Max(1, outer - rim));
                        if (h >= want)
                        {
                            continue;
                        }
                    }

                    heights.Set(x, z, h + ((want - h) / Math.Max(1, turnsLeft)));
                }
            }
        }

        /// <summary>
        /// A landscape tool (the original's effects 44–50): adds <paramref name="amount"/> × the shape's profile at each point
        /// within <paramref name="radius"/>, spread over <paramref name="turns"/> (this call adds one turn's share). Profiles:
        /// cone (linear), dome (cosine) and plateau (flat top, linear edge over the outer quarter).
        /// </summary>
        public static void ShapeStep(HeightLayer heights, WorldCoord centre, int radius, int amount, TerrainProfile profile, int turns)
        {
            MapMetrics metrics = heights.Metrics;
            CellCoord c = NearestPoint(metrics, centre);
            int rings = (radius / MapMetrics.UnitsPerCell) + 1;
            int share = Math.Max(1, turns);
            for (int dz = -rings; dz <= rings; dz++)
            {
                for (int dx = -rings; dx <= rings; dx++)
                {
                    int x = c.X + dx;
                    int z = c.Z + dz;
                    int d = metrics.DistanceUnits(centre, PointPosition(x, z));
                    if (d >= radius)
                    {
                        continue;
                    }

                    int weight = Profile(profile, d, radius); // 0 … 65536
                    int delta = (int)((long)amount * weight / 65536 / share);
                    if (delta != 0)
                    {
                        heights.Set(x, z, heights[x, z] + delta);
                    }
                }
            }
        }

        /// <summary>Shape weight at distance <paramref name="d"/> of <paramref name="radius"/>, in 1/65,536.</summary>
        public static int Profile(TerrainProfile profile, int d, int radius)
        {
            if (radius <= 0 || d >= radius)
            {
                return 0;
            }

            switch (profile)
            {
                case TerrainProfile.Dome:
                    return (Angle.FromSteps((int)((long)d * Angle.QuarterTurn / radius)).Cos().Raw);
                case TerrainProfile.Plateau:
                    int edge = radius - (radius / 4);
                    return d <= edge ? 65536 : (int)((long)(radius - d) * 65536 / Math.Max(1, radius - edge));
                default:
                    return (int)((long)(radius - d) * 65536 / radius);
            }
        }

        /// <summary>A number in 0.75 … 1.25 (16.16) from <paramref name="rng"/> (the original's rand &amp; 0x7fff + 0xc000).</summary>
        private static int Jitter(ref uint rng)
        {
            rng = EffectRandom.Next(rng);
            return (int)(rng >> 17) + 0xc000;
        }

        /// <summary>A cell delta on a torus of <paramref name="side"/> cells, in −side/2 … side/2 (the original's ±0x80 half cells).</summary>
        internal static int Wrapped(int delta, int side)
        {
            int half = side / 2;
            delta %= side;
            return delta > half ? delta - side : delta < -half ? delta + side : delta;
        }

        /// <summary>Most points a side of an eroded patch (radius 16).</summary>
        public const int MaxErodeSide = 32;

        private static readonly int[] NeighbourX = { 0, -1, 1, 0, -1, 1, -1, 1 };
        private static readonly int[] NeighbourZ = { -1, 0, 0, 1, -1, -1, 1, 1 };
    }
}
