using System;
using System.Collections.Generic;
using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Inland water of a map type (plan F19.6 §3.3 stage 5, §3.6): marks land cells as water (lakes, ponds, oases,
    /// canals, crater lakes) and draws rivers. The generator turns marked cells into water after the type is done.
    /// </summary>
    public sealed class WaterCarver
    {
        private static readonly int[] Dx = { 1, -1, 0, 0 };
        private static readonly int[] Dz = { 0, 0, 1, -1 };

        private readonly MapGenContext _context;
        private int[] _shape = System.Array.Empty<int>();

        internal WaterCarver(MapGenContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        /// <summary>Marks every land cell where <paramref name="test"/>(x, z) holds.</summary>
        public void Each(Func<int, int, bool> test, bool oasis = false)
        {
            if (test == null)
            {
                throw new ArgumentNullException(nameof(test));
            }

            int side = _context.Side;
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    int i = (z * side) + x;
                    if (_context.Land[i] != 0 && test(x, z))
                    {
                        _context.Water[i] = 1;
                        if (oasis)
                        {
                            _context.Oasis[i] = 1;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Up to <paramref name="count"/> rivers (§3.6): sources on high land (≥ 45 % of the highest, ≥ 8 cells from the
        /// coast, ≥ side/5 apart); each step goes to a neighbour nearer the coast, the lowest plus noise, so a river
        /// always reaches the sea and meanders. Width 2 after 15 % of the side, a 2-cell ford every 16 cells, banks
        /// lowered into a valley. A drifting, oscillating heading bends the course (an improvement on the prototype, whose rivers ran straight
        /// down the coast-distance gradient).
        /// </summary>
        public void Rivers(int count, StageRandom random)
        {
            int side = _context.Side;
            int cells = _context.Cells;
            byte[] land = _context.Land;
            byte[] water = _context.Water;
            // The course follows the land shape, not the heights (plan F19.6 §9.1 K7): relief and mountains then deepen the
            // valley without moving the river.
            int[] shape = ShapeHeights();
            _shape = shape;
            int[] h = _context.Height;
            int[] dc = _context.CoastDistance;
            int highest = 0;
            for (int i = 0; i < cells; i++)
            {
                if (land[i] != 0 && shape[i] > highest)
                {
                    highest = shape[i];
                }
            }

            var sources = new List<int>();
            for (int t = 0; t < 6000 && sources.Count < count; t++)
            {
                int i = random.NextInt(cells);
                if (land[i] == 0 || shape[i] * 100 < highest * 45 || dc[i] < 8)
                {
                    continue;
                }

                bool apart = true;
                for (int s = 0; s < sources.Count && apart; s++)
                {
                    int dx = TorusMath.WrapDelta(sources[s] % side, i % side, side);
                    int dz = TorusMath.WrapDelta(sources[s] / side, i / side, side);
                    apart = ((dx * dx) + (dz * dz)) * 25 > side * side; // farther than side/5
                }

                if (apart)
                {
                    sources.Add(i);
                }
            }

            var path = new List<int>();
            var owner = new byte[cells];
            for (int s = 0; s < sources.Count; s++)
            {
                int i = sources[s];
                int prev = -1;
                int level = 0;
                int heading = random.NextInt(Angle.StepsPerTurn);
                int phase = random.NextInt(Angle.StepsPerTurn);
                int period = 96 + random.NextInt(96); // a bend every ~11-21 cells
                byte mark = (byte)(s + 1);
                for (int step = 0; step < side * 2 && land[i] != 0; step++)
                {
                    if (water[i] != 0 && owner[i] != mark)
                    {
                        break; // joined another river or a lake
                    }

                    int x = i % side;
                    int z = i / side;
                    bool ford = step % 16 >= 14;
                    int wobble = (int)((Angle.FromSteps(phase + (step * period)).Sin().Raw * 320L) >> 16); // ±56°
                    int next = Next(i, prev, heading + wobble, level, random);
                    if (!ford)
                    {
                        water[i] = 1;
                        owner[i] = mark;
                        path.Add(i);
                        if (step * 100 > side * 15)
                        {
                            // Width 2: the neighbour across the flow.
                            bool alongX = next >= 0 && next / side == z;
                            int across = alongX ? (TorusMath.Wrap(z + 1, side) * side) + x : (z * side) + TorusMath.Wrap(x + 1, side);
                            if (land[across] != 0 && water[across] == 0)
                            {
                                water[across] = 1;
                                owner[across] = mark;
                                path.Add(across);
                            }
                        }
                    }

                    if (next < 0)
                    {
                        break;
                    }

                    // The base heading drifts and slowly follows the course; the wobble on top makes the bends.
                    int nx = next % side;
                    int nz = next / side;
                    int moved = Angle.FromSteps(StepAngle(TorusMath.Wrap(nx - x + 1, side) - 1, TorusMath.Wrap(nz - z + 1, side) - 1)).Steps;
                    int turn = ((moved - heading + (Angle.StepsPerTurn * 3 / 2)) % Angle.StepsPerTurn) - (Angle.StepsPerTurn / 2);
                    heading = (heading + (turn / 32) + random.NextInt(193) - 96 + Angle.StepsPerTurn) % Angle.StepsPerTurn;
                    level = dc[next] == dc[i] ? level + 1 : 0;
                    h[next] = Math.Min(h[next], h[i]);
                    prev = i;
                    i = next;
                }
            }

            // Valleys: the banks slope down to the river, 30 per cell of distance.
            for (int p = 0; p < path.Count; p++)
            {
                int i = path[p];
                int x = i % side;
                int z = i / side;
                for (int dz = -4; dz <= 4; dz++)
                {
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int j = (TorusMath.Wrap(z + dz, side) * side) + TorusMath.Wrap(x + dx, side);
                        if (land[j] != 0 && water[j] == 0)
                        {
                            int bank = h[i] + Units(30L * Fx.Hypot((long)dx << 16, (long)dz << 16));
                            h[j] = Math.Min(h[j], bank);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// The next cell of a river at <paramref name="i"/>: a neighbour nearer the coast, or at the same distance (at most
        /// 4 in a row); scored ×10 by level 250, misalignment with the heading up to 400, 0.3·height and up to 15 of noise.
        /// −1 when only uphill is left.
        /// </summary>
        private int Next(int i, int prev, int heading, int level, StageRandom random)
        {
            int side = _context.Side;
            int[] dc = _context.CoastDistance;
            int[] h = _shape;
            int x = i % side;
            int z = i / side;
            int best = -1;
            long bestScore = long.MaxValue;
            for (int d = 0; d < 4; d++)
            {
                int j = (TorusMath.Wrap(z + Dz[d], side) * side) + TorusMath.Wrap(x + Dx[d], side);
                if (j == prev || dc[j] > dc[i] || (dc[j] == dc[i] && level >= 4))
                {
                    continue;
                }

                long cos = Angle.FromSteps(StepAngle(Dx[d], Dz[d]) - heading).Cos().Raw; // −1 … 1, Q16
                long score = (dc[j] == dc[i] ? 40 : 0) + ((400L * (Fx.One - cos)) >> 16) + h[j] + random.NextInt(100);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = j;
                }
            }

            return best;
        }

        // The potential above the sea level, 0-600 on land (the scale of the heights the course used to read).
        private int[] ShapeHeights()
        {
            int cells = _context.Cells;
            int[] potential = _context.Potential;
            byte[] land = _context.Land;
            long threshold = _context.PotentialThreshold;
            long top = threshold + 1;
            for (int i = 0; i < cells; i++)
            {
                if (land[i] != 0 && potential[i] > top)
                {
                    top = potential[i];
                }
            }

            var shape = new int[cells];
            for (int i = 0; i < cells; i++)
            {
                shape[i] = land[i] == 0 ? 0 : (int)Math.Max(0, Math.Min(600, (potential[i] - threshold) * 600 / (top - threshold)));
            }

            return shape;
        }

        /// <summary>The heading of a 4-neighbour step (+x = 0, +z = a quarter turn).</summary>
        private static int StepAngle(int dx, int dz) =>
            dx > 0 ? 0 : dz > 0 ? Angle.QuarterTurn : dx < 0 ? Angle.HalfTurn : 3 * Angle.QuarterTurn;

        private static int Units(long q16) => (int)(q16 >> 16);
    }
}
