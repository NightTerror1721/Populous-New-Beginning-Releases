using System;
using System.Collections.Generic;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Levels;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Where the victory gargoyle goes (plan F19.6 §9.4; own rule): the cell whose distances from the open starts differ the
    /// least (spread = max − min), ties to the largest smallest distance, then the lowest cell index. Distance = walking cost
    /// over land (4-neighbour 5, diagonal 7, steps ≤ <see cref="WalkStep"/>) when every start reaches the cell, else (water
    /// between the starts) the wrapped straight distance (×5). The cell and its 8 neighbours are dry buildable land (per cell
    /// step ≤ <see cref="StartBase.MaxStep"/>), nothing placed within <see cref="ClearCells"/> cells, at least
    /// <see cref="MinStartCells"/> cells from every start. Pure and deterministic.
    /// </summary>
    public static class GargoyleSite
    {
        /// <summary>Fewest cells from every start.</summary>
        public const int MinStartCells = 16;

        /// <summary>Cells round the gargoyle that hold no placement (trees, buildings, people).</summary>
        public const int ClearCells = 2;

        /// <summary>Largest height step a walker crosses between neighbouring cells (walkableHeightStep).</summary>
        public const int WalkStep = 384;

        private const int Straight = 5;
        private const int Diagonal = 7;

        /// <summary>A found site.</summary>
        public readonly struct Site
        {
            /// <summary>A site.</summary>
            public Site(CellCoord cell, int spreadPercent, bool walking)
            {
                Cell = cell;
                SpreadPercent = spreadPercent;
                Walking = walking;
            }

            /// <summary>The gargoyle's cell (the middle of its 3 × 3).</summary>
            public CellCoord Cell { get; }

            /// <summary>(max − min) × 100 / max of the start distances: 0 = exactly equidistant.</summary>
            public int SpreadPercent { get; }

            /// <summary>True when every start reaches it on foot.</summary>
            public bool Walking { get; }
        }

        /// <summary>The best site, or false when no cell qualifies.</summary>
        /// <param name="heights">Terrain.</param>
        /// <param name="starts">Start cells of the open tribes (at least 1).</param>
        /// <param name="taken">side² marks, 0 = free (<see cref="StartBase.Taken"/>).</param>
        /// <param name="site">The site found.</param>
        /// <param name="straight">Measure the straight distance only (a procedural map with ring starts round a dry centre:
        /// exact there, <see cref="ProceduralMapSpec.VictoryCentre"/>).</param>
        public static bool TryFind(TerrainHeights heights, IReadOnlyList<CellCoord> starts, byte[] taken, out Site site, bool straight = false)
        {
            if (heights == null)
            {
                throw new ArgumentNullException(nameof(heights));
            }

            site = default;
            if (starts == null || starts.Count == 0)
            {
                return false;
            }

            int side = heights.Side;
            var walk = new int[starts.Count][];
            for (int s = 0; s < starts.Count; s++)
            {
                walk[s] = WalkCosts(heights, starts[s]);
            }

            bool[] usable = Usable(heights, starts, taken);
            int cell = -1, spread = 0;
            bool walking = !straight && Best(usable, walk, starts, side, true, out cell, out spread);
            if (walking || Best(usable, walk, starts, side, false, out cell, out spread))
            {
                site = new Site(new CellCoord(cell % side, cell / side), spread, AllReach(walk, cell));
                return true;
            }

            return false;
        }

        private static bool Best(bool[] usable, int[][] walk, IReadOnlyList<CellCoord> starts, int side, bool walking, out int best,
            out int bestSpread)
        {
            best = -1;
            bestSpread = 0;
            long bestKey = long.MaxValue;
            for (int i = 0; i < usable.Length; i++)
            {
                if (!usable[i] || (walking && !AllReach(walk, i)))
                {
                    continue;
                }

                int min = int.MaxValue, max = 0;
                for (int s = 0; s < starts.Count; s++)
                {
                    int d = walking ? walk[s][i] : StraightCost(starts[s], i % side, i / side, side);
                    min = Math.Min(min, d);
                    max = Math.Max(max, d);
                }

                // Smallest spread first, then the largest smallest distance (fewer than 2^20 per term on a 256 side).
                long key = ((long)(max - min) << 24) - min;
                if (key < bestKey)
                {
                    bestKey = key;
                    best = i;
                    bestSpread = max == 0 ? 0 : (int)((long)(max - min) * 100 / max);
                }
            }

            return best >= 0;
        }

        private static bool AllReach(int[][] walk, int cell)
        {
            for (int s = 0; s < walk.Length; s++)
            {
                if (walk[s][cell] < 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static int StraightCost(CellCoord start, int x, int z, int side)
        {
            long dx = TorusMath.WrapDelta(start.X, x, side), dz = TorusMath.WrapDelta(start.Z, z, side);
            return (int)IntMath.Sqrt((ulong)(((dx * dx) + (dz * dz)) * Straight * Straight));
        }

        private static bool[] Usable(TerrainHeights heights, IReadOnlyList<CellCoord> starts, byte[] taken)
        {
            int side = heights.Side;
            var usable = new bool[side * side];
            int minSq = MinStartCells * MinStartCells;
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    bool ok = true;
                    for (int s = 0; ok && s < starts.Count; s++)
                    {
                        int dx = TorusMath.WrapDelta(starts[s].X, x, side), dz = TorusMath.WrapDelta(starts[s].Z, z, side);
                        ok = (dx * dx) + (dz * dz) >= minSq;
                    }

                    for (int dz = -ClearCells; ok && dz <= ClearCells; dz++)
                    {
                        for (int dx = -ClearCells; ok && dx <= ClearCells; dx++)
                        {
                            var c = new CellCoord(TorusMath.Wrap(x + dx, side), TorusMath.Wrap(z + dz, side));
                            ok = taken == null || taken[(c.Z * side) + c.X] == 0;
                            if (ok && Math.Abs(dx) <= 1 && Math.Abs(dz) <= 1)
                            {
                                ok = StartBase.IsLand(heights, c) && Step(heights, c) <= StartBase.MaxStep;
                            }
                        }
                    }

                    usable[(z * side) + x] = ok;
                }
            }

            return usable;
        }

        // Walking cost from start to every cell (−1 = not reached): Dial's buckets, edge costs 5 / 7.
        private static int[] WalkCosts(TerrainHeights heights, CellCoord start)
        {
            int side = heights.Side;
            var cost = new int[side * side];
            for (int i = 0; i < cost.Length; i++)
            {
                cost[i] = -1;
            }

            var mean = new int[side * side];
            var land = new bool[side * side];
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    var c = new CellCoord(x, z);
                    land[(z * side) + x] = StartBase.IsLand(heights, c);
                    mean[(z * side) + x] = Mean(heights, c);
                }
            }

            int first = (start.Z * side) + start.X;
            if (!land[first])
            {
                return cost;
            }

            var buckets = new List<int>[Diagonal + 1];
            for (int b = 0; b < buckets.Length; b++)
            {
                buckets[b] = new List<int>();
            }

            var best = new int[side * side];
            for (int i = 0; i < best.Length; i++)
            {
                best[i] = int.MaxValue;
            }

            best[first] = 0;
            buckets[0].Add(first);
            int pending = 1;
            for (int d = 0; pending > 0; d++)
            {
                List<int> bucket = buckets[d % buckets.Length];
                for (int k = 0; k < bucket.Count; k++)
                {
                    int i = bucket[k];
                    pending--;
                    if (cost[i] >= 0 || best[i] != d)
                    {
                        continue;
                    }

                    cost[i] = d;
                    int x = i % side, z = i / side;
                    for (int nz = -1; nz <= 1; nz++)
                    {
                        for (int nx = -1; nx <= 1; nx++)
                        {
                            if (nx == 0 && nz == 0)
                            {
                                continue;
                            }

                            int j = (TorusMath.Wrap(z + nz, side) * side) + TorusMath.Wrap(x + nx, side);
                            int nd = d + (nx != 0 && nz != 0 ? Diagonal : Straight);
                            if (!land[j] || cost[j] >= 0 || nd >= best[j] || Math.Abs(mean[j] - mean[i]) > WalkStep)
                            {
                                continue;
                            }

                            best[j] = nd;
                            buckets[nd % buckets.Length].Add(j);
                            pending++;
                        }
                    }
                }

                bucket.Clear();
            }

            return cost;
        }

        private static int Mean(TerrainHeights h, CellCoord c)
        {
            int side = h.Side;
            int x1 = TorusMath.Wrap(c.X + 1, side), z1 = TorusMath.Wrap(c.Z + 1, side);
            return (h[c.X, c.Z] + h[x1, c.Z] + h[c.X, z1] + h[x1, z1]) / 4;
        }

        private static int Step(TerrainHeights h, CellCoord c)
        {
            int side = h.Side;
            int x1 = TorusMath.Wrap(c.X + 1, side), z1 = TorusMath.Wrap(c.Z + 1, side);
            int a = h[c.X, c.Z], b = h[x1, c.Z], d = h[c.X, z1], e = h[x1, z1];
            return Math.Max(Math.Max(a, b), Math.Max(d, e)) - Math.Min(Math.Min(a, b), Math.Min(d, e));
        }
    }
}
