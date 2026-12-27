using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Stage 9 (plan F19.6 §3.3): 2.2 trees per 100 land cells × Trees % × the type's tree factor. First a wood ring of
    /// 4 clumps of 3·w² trees at 2-6 cells past each plateau (retried when a spot is taken) (the same angles for every seat, rotated with the map), then
    /// clumps on fertile land (fBm), repeated on every symmetric copy. Never on a plateau or a cliff; dunes grow trees
    /// only round oases. tree-1 half the time, tree-2…6 the rest. Stream "forests".
    /// </summary>
    public static class ForestStage
    {
        /// <summary>The spec's default start radius (plan F19.6 §3.10).</summary>
        public const int DefaultStartRadius = 7;

        private static readonly int K22 = Fx.Thousandths(22);
        private static readonly int Fertile = -Fx.Hundredths(5);

        /// <summary>Places the trees.</summary>
        public static void Run(MapGenContext context)
        {
            int side = context.Side;
            int k = context.Starts.Count;
            StageRandom random = context.StageRng("forests");
            NoiseField fertility = context.Noise.Fbm(random, 80, 3);
            int landCells = CountLand(context);
            long target = (((long)landCells * K22 * context.Spec.TreesPercent / 100 * context.Type.TreeFactor / 1000) + Fx.Half) >> 16;
            byte[] nearOasis = context.Type.OasisForest ? NearOases(context) : null;
            int clump = Fx.One + (context.Spec.Clumping * 9 * Fx.One / 100); // 1 … 10, Q16

            // The wood ring: 4 clumps at the same angles (rotated with the map) round every start.
            var ringAngle = new int[4];
            var ringDistance = new int[4];
            for (int r = 0; r < 4; r++)
            {
                ringAngle[r] = random.NextInt(Angle.StepsPerTurn);
                ringDistance[r] = (2 << 16) + (random.NextFraction() * 3); // 2-5 cells past the plateau: inside the 14 cells a tribe counts
            }

            // Each try and each scattered clump draws from its own candidate stream (index only): a tree refused on a steeper
            // slope or a higher trees % shifts no other tree.
            StageRandom ringTries = context.StageRng("forests/ring");
            StageRandom clumps = context.StageRng("forests/scatter");
            for (int s = 0; s < k; s++)
            {
                GenPoint start = context.Starts[s];
                int w = Weight(context, s);
                int count = (int)(((3L * Fx.Mul(w, w)) + Fx.Half) >> 16);
                for (int r = 0; r < 4; r++)
                {
                    // Measured from the plateau of the default start radius (§9.1 K6): a larger plateau pushes only the clumps
                    // it would cover, just past its edge; the others stay where they were.
                    long d = Math.Max(((long)DefaultPlateau(context, s) << 16) + ringDistance[r], (long)(context.PlateauRadius[s] + 2) << 16);
                    for (int t = 0, tries = 0; t < count && tries < count * 24; tries++)
                    {
                        // A clump that keeps failing (cliff, water) slides a sixteenth of a turn further aside each time, one side then the other.
                        int slide = tries / (count * 3);
                        int side16 = slide % 2 == 1 ? 1 : -1;
                        int turn = ((slide + 1) / 2) * side16 * (Angle.StepsPerTurn / 16);
                        var angle = Angle.FromSteps(ringAngle[r] + turn + context.RotationOf(s));
                        long cx = start.X + ((d * angle.Cos().Raw) >> 16);
                        long cz = start.Z + ((d * angle.Sin().Raw) >> 16);
                        CandidateRandom c = ringTries.Candidate(((long)r * 4096) + tries); // the same offsets for every seat
                        long x = cx + (((long)(c.NextFraction() - Fx.Half)) * 3);
                        long z = cz + (((long)(c.NextFraction() - Fx.Half)) * 3);
                        if (TryTree(context, x, z, c.NextInt(100), c.NextInt(Angle.StepsPerTurn)))
                        {
                            t++;
                        }
                    }
                }
            }

            // The scattered forests count from the ring an even seat would get (3 trees × 4 clumps), not the ring placed: a seat's
            // advantage or a blocked clump then moves no forest elsewhere (plan F19.6 §9.1 K4).
            int placed = 3 * 4 * k;
            int copies = context.Symmetry.Copies;
            for (long guard = 0; placed < target && guard < target * 30; guard++)
            {
                CandidateRandom c = clumps.Candidate(guard);
                int x = c.NextCoordinate(side);
                int z = c.NextCoordinate(side);
                int roll = c.NextInt(100);
                if (!CanGrow(context, x, z))
                {
                    continue;
                }

                if (nearOasis != null)
                {
                    if (nearOasis[context.Index(new GenPoint(x, z))] == 0 && roll < 90)
                    {
                        continue;
                    }
                }
                else if (fertility.At((x + Fx.Half) >> 16, (z + Fx.Half) >> 16) < Fertile && roll < 80)
                {
                    continue;
                }

                int members = Math.Max(1, (Fx.Mul(clump, Fx.Half + c.NextFraction()) + Fx.Half) >> 16);
                int spread = (3 * Fx.Half) + Fx.Mul(clump, Fx.Hundredths(40));
                for (int t = 0; t < members; t++)
                {
                    int ox = Fx.Mul(c.NextFraction() - Fx.Half, spread);
                    int oz = Fx.Mul(c.NextFraction() - Fx.Half, spread);
                    int variant = c.NextInt(100);
                    int turn = c.NextInt(Angle.StepsPerTurn);
                    for (int copy = 0; copy < copies; copy++)
                    {
                        GenPoint p = context.Copy(x, z, copy);
                        if (TryTree(context, (long)p.X + ox, (long)p.Z + oz, variant, turn))
                        {
                            placed++;
                        }
                    }
                }
            }
        }

        // The plateau radius seat s would have with the default start radius (TerrainGenerator stage 7).
        private static int DefaultPlateau(MapGenContext context, int s)
        {
            int w = s < context.SeatWeight.Length ? context.SeatWeight[s] : Fx.One;
            return Fx.Clamp(((DefaultStartRadius * Fx.Sqrt(w)) + Fx.Half) >> 16, 3, 14);
        }

        internal static int Weight(MapGenContext context, int seat) =>
            seat < context.SeatWeight.Length ? context.SeatWeight[seat] : Fx.One;

        internal static int CountLand(MapGenContext context)
        {
            int count = 0;
            for (int i = 0; i < context.Cells; i++)
            {
                count += context.Land[i];
            }

            return count;
        }

        /// <summary>True when a tree may stand at the Q16 point: land, not a cliff, free, off every plateau.</summary>
        internal static bool CanGrow(MapGenContext context, long x, long z)
        {
            var p = new GenPoint(TorusMath.WrapQ(x, context.Side), TorusMath.WrapQ(z, context.Side));
            int i = context.Index(p);
            if (context.Land[i] == 0 || context.Steep[i] >= 2 || context.Occupied[i] != 0)
            {
                return false;
            }

            for (int s = 0; s < context.Starts.Count; s++)
            {
                if (TorusMath.Distance(p, context.Starts[s], context.Side) <= (context.PlateauRadius[s] + 1) << 16)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryTree(MapGenContext context, long x, long z, int roll, int turn)
        {
            if (!CanGrow(context, x, z))
            {
                return false;
            }

            var p = new GenPoint(TorusMath.WrapQ(x, context.Side), TorusMath.WrapQ(z, context.Side));
            context.Occupied[context.Index(p)] = 1;
            int variant = roll < 50 ? 1 : 2 + ((roll - 50) / 10);
            context.Objects.Add(new MapObject(EntityKind.Scenery, "tree-" + variant, TribeId.Neutral, p, turn));
            return true;
        }

        private static byte[] NearOases(MapGenContext context)
        {
            int side = context.Side;
            var near = new byte[context.Cells];
            for (int i = 0; i < context.Cells; i++)
            {
                if (context.Oasis[i] == 0)
                {
                    continue;
                }

                int x = i % side;
                int z = i / side;
                for (int dz = -5; dz <= 5; dz++)
                {
                    for (int dx = -5; dx <= 5; dx++)
                    {
                        if ((dx * dx) + (dz * dz) <= 25)
                        {
                            near[context.Index(x + dx, z + dz)] = 1;
                        }
                    }
                }
            }

            return near;
        }
    }
}
