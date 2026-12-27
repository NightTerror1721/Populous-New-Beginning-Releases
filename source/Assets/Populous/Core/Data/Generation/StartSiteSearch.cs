using System;
using System.Collections.Generic;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Start-site search of the terrain family (plan F19.6 §3.4): ~500 land candidates at ≥ 3 cells from the coast, each
    /// scored by land within radius 10 and flatness; the weakest (below 60 % of the best) are dropped; 30 farthest-point
    /// trials; the set with the best min rival distance / side × √(min quality / max quality) wins. Stream "sites".
    /// </summary>
    public static class StartSiteSearch
    {
        private const int Tries = 3000;
        private const int MaxCandidates = 500;
        private const int Trials = 30;
        private static readonly int K60 = Fx.Hundredths(60);
        private static readonly int K70 = Fx.Hundredths(70);
        private static readonly int K40 = Fx.Hundredths(40);

        /// <summary>Picks <see cref="MapGenContext.Tribes"/> starts on the land of <paramref name="context"/> (Q16, wrapped).</summary>
        public static GenPoint[] Pick(MapGenContext context) => Pick(context, 0);

        /// <summary>As <see cref="Pick(MapGenContext)"/> with another draw (<paramref name="variant"/> &gt; 0: stream "sites/&lt;variant&gt;").</summary>
        public static GenPoint[] Pick(MapGenContext context, int variant)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            int n = context.Side;
            int k = context.Tribes;
            StageRandom random = context.StageRng(variant == 0 ? "sites" : "sites/" + variant);
            List<Candidate> candidates = Candidates(context, random);
            var result = new GenPoint[k];
            if (candidates.Count < k)
            {
                // Not enough room: fall back to the torus lattice.
                int x0 = random.NextCoordinate(n);
                int z0 = random.NextCoordinate(n);
                long side = (long)n << 16;
                int b = TorusMath.LatticeB(k);
                for (int s = 0; s < k; s++)
                {
                    result[s] = new GenPoint(TorusMath.WrapQ(x0 + (side * s / k), n), TorusMath.WrapQ(z0 + (side * s * b / k), n));
                }

                return result;
            }

            var chosen = new List<Candidate>(k);
            List<Candidate> best = null;
            long bestScore = -1;
            for (int trial = 0; trial < Trials; trial++)
            {
                chosen.Clear();
                chosen.Add(candidates[random.NextInt(candidates.Count)]);
                while (chosen.Count < k)
                {
                    Candidate pick = candidates[0];
                    long pickScore = -1;
                    for (int c = 0; c < candidates.Count; c++)
                    {
                        Candidate cd = candidates[c];
                        int nearest = int.MaxValue;
                        for (int o = 0; o < chosen.Count; o++)
                        {
                            nearest = Math.Min(nearest, TorusMath.Distance(chosen[o].X << 16, chosen[o].Z << 16, cd.X << 16, cd.Z << 16, n));
                        }

                        long score = (long)nearest * (K60 + Fx.Mul(K40, cd.Quality));
                        if (score > pickScore)
                        {
                            pickScore = score;
                            pick = cd;
                        }
                    }

                    chosen.Add(pick);
                }

                long setScore = SetScore(chosen, n);
                if (setScore > bestScore)
                {
                    bestScore = setScore;
                    best = new List<Candidate>(chosen);
                }
            }

            for (int s = 0; s < k; s++)
            {
                result[s] = GenPoint.OfCell(best[s].X, best[s].Z);
            }

            return result;
        }

        /// <summary>Land fraction within radius 10 (every 2nd cell) × (1 − clamp(mean |Δh| / 300, 0, 0.7)), Q16.</summary>
        /// <summary>
        /// <paramref name="kept"/> plus one more site (plan F19.6 §9.1 K5: one tribe more keeps the others where they are):
        /// the candidate of <paramref name="context"/>'s terrain farthest from the kept sites, weighted by its quality as in
        /// <see cref="Pick"/>. Null when the terrain has no candidate.
        /// </summary>
        public static GenPoint[] Extend(MapGenContext context, IReadOnlyList<GenPoint> kept)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (kept == null)
            {
                throw new ArgumentNullException(nameof(kept));
            }

            int n = context.Side;
            List<Candidate> candidates = Candidates(context, context.StageRng("sites"));
            Candidate pick = default;
            long pickScore = -1;
            for (int c = 0; c < candidates.Count; c++)
            {
                Candidate cd = candidates[c];
                int nearest = int.MaxValue;
                for (int o = 0; o < kept.Count; o++)
                {
                    nearest = Math.Min(nearest, TorusMath.Distance(kept[o].X, kept[o].Z, cd.X << 16, cd.Z << 16, n));
                }

                long score = (long)nearest * (K60 + Fx.Mul(K40, cd.Quality));
                if (score > pickScore)
                {
                    pickScore = score;
                    pick = cd;
                }
            }

            if (pickScore < 0)
            {
                return null;
            }

            var result = new GenPoint[kept.Count + 1];
            for (int s = 0; s < kept.Count; s++)
            {
                result[s] = kept[s];
            }

            result[kept.Count] = GenPoint.OfCell(pick.X, pick.Z);
            return result;
        }

        // Up to 500 land cells at least 3 from the coast, those below 60 % of the best quality dropped.
        private static List<Candidate> Candidates(MapGenContext context, StageRandom random)
        {
            int n = context.Side;
            long scale = RoughScale(context);
            var candidates = new List<Candidate>(MaxCandidates);
            int bestQuality = 0;
            for (int t = 0; t < Tries && candidates.Count < MaxCandidates; t++)
            {
                int x = random.NextInt(n);
                int z = random.NextInt(n);
                int i = (z * n) + x;
                if (context.Land[i] == 0 || context.CoastDistance[i] < 3)
                {
                    continue;
                }

                int quality = Quality(context, x, z, scale);
                candidates.Add(new Candidate(x, z, quality));
                bestQuality = Math.Max(bestQuality, quality);
            }

            int floor = Fx.Mul(bestQuality, K60);
            candidates.RemoveAll(c => c.Quality < floor);
            return candidates;
        }

        internal static int Quality(MapGenContext context, int x, int z, long scale)
        {
            int n = context.Side;
            int i = (z * n) + x;
            int samples = 0;
            int land = 0;
            long delta = 0;
            for (int dz = -10; dz <= 10; dz += 2)
            {
                for (int dx = -10; dx <= 10; dx += 2)
                {
                    if ((dx * dx) + (dz * dz) > 100)
                    {
                        continue;
                    }

                    samples++;
                    int j = context.Index(x + dx, z + dz);
                    if (context.Land[j] != 0)
                    {
                        land++;
                        delta += Math.Abs((long)context.Potential[j] - context.Potential[i]);
                    }
                }
            }

            int rough = Fx.Clamp((int)(Math.Min(delta, long.MaxValue >> 17) * Fx.One / (Math.Max(1, land) * scale)), 0, K70);
            return Fx.Mul((land << 16) / samples, Fx.One - rough);
        }

        // Flatness is read on the land shape (the type's potential), not on the heights: relief, roughness and mountains
        // then leave the sites where they are (the plateaus flatten each start). Scale = 12 × the mean potential step
        // over 2 cells on land.
        private static long RoughScale(MapGenContext context)
        {
            int n = context.Side;
            long sum = 0;
            long count = 0;
            for (int z = 0; z < n; z += 2)
            {
                for (int x = 0; x < n; x += 2)
                {
                    int i = (z * n) + x;
                    int j = context.Index(x + 2, z);
                    if (context.Land[i] != 0 && context.Land[j] != 0)
                    {
                        sum += Math.Abs((long)context.Potential[i] - context.Potential[j]);
                        count++;
                    }
                }
            }

            return Math.Max(1, count == 0 ? 1 : 12 * sum / count);
        }

        private static long SetScore(List<Candidate> set, int n)
        {
            int nearest = int.MaxValue;
            int minQ = int.MaxValue;
            int maxQ = 0;
            for (int a = 0; a < set.Count; a++)
            {
                minQ = Math.Min(minQ, set[a].Quality);
                maxQ = Math.Max(maxQ, set[a].Quality);
                for (int b = a + 1; b < set.Count; b++)
                {
                    nearest = Math.Min(nearest, TorusMath.Distance(set[a].X << 16, set[a].Z << 16, set[b].X << 16, set[b].Z << 16, n));
                }
            }

            int balance = Fx.Sqrt(Fx.Div(minQ, Math.Max(1, maxQ)));
            return (long)nearest * balance;
        }

        private readonly struct Candidate
        {
            public readonly int X;
            public readonly int Z;
            public readonly int Quality;

            public Candidate(int x, int z, int quality)
            {
                X = x;
                Z = z;
                Quality = quality;
            }
        }
    }
}
