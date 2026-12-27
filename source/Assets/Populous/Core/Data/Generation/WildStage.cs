using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Stage 10 (plan F19.6 §3.3): 2.3 wild people per 100 land cells × Wild %, in groups of 2-6. About half come as
    /// groups 12-28 cells from each start (the same angles and distances for every seat, w² groups for a weighted seat),
    /// the rest anywhere ≥ 12 cells from every start, repeated on every symmetric copy. Stream "wild".
    /// </summary>
    public static class WildStage
    {
        /// <summary>The definition of a wild person.</summary>
        public const string WildId = "wild";

        private static readonly int K23 = Fx.Thousandths(23);

        /// <summary>Groups placed near each start, per start (for tests and the report).</summary>
        public static int[] NearGroups(MapGenContext context) => context.WildNearGroups;

        /// <summary>Places the wild people.</summary>
        public static void Run(MapGenContext context)
        {
            int side = context.Side;
            int k = context.Starts.Count;
            StageRandom random = context.StageRng("wild");
            int landCells = ForestStage.CountLand(context);
            int target = (int)((((long)landCells * K23 * context.Spec.WildPercent / 100) + Fx.Half) >> 16);
            if (target == 0)
            {
                return; // wild people 0 %: none
            }

            int groups = Math.Max(1, ((2 * target) + (8 * k)) / (16 * k)); // round(target / 2 / k / 4)
            var angle = new int[groups];
            var distance = new int[groups];
            for (int g = 0; g < groups; g++)
            {
                angle[g] = random.NextInt(Angle.StepsPerTurn);
                distance[g] = (12 << 16) + (random.NextFraction() * 16);
            }

            // Each group draws from its own candidate stream (index only): a seat's count or a refused spot shifts no other group.
            StageRandom groupsNear = context.StageRng("wild/near");
            StageRandom scattered = context.StageRng("wild/scatter");
            int placed = 0;
            var near = new int[k];
            for (int s = 0; s < k; s++)
            {
                GenPoint start = context.Starts[s];
                int w = ForestStage.Weight(context, s);
                int count = (int)(((long)groups * Fx.Mul(w, w) + Fx.Half) >> 16);
                near[s] = count;
                for (int g = 0; g < count; g++)
                {
                    // Past the shared set, further groups turn by ~52° a round.
                    var a = Angle.FromSteps(angle[g % groups] + context.RotationOf(s) + ((g / groups) * 293));
                    long x = start.X + (((long)distance[g % groups] * a.Cos().Raw) >> 16);
                    long z = start.Z + (((long)distance[g % groups] * a.Sin().Raw) >> 16);
                    placed += Group(context, x, z, groupsNear.Candidate(((long)s * 4096) + g).NextUInt());
                }
            }

            context.WildNearGroups = near;
            int copies = context.Symmetry.Copies;
            for (int guard = 0; placed < target && guard < 4000; guard++)
            {
                CandidateRandom pick = scattered.Candidate(guard);
                int x = pick.NextCoordinate(side);
                int z = pick.NextCoordinate(side);
                uint seed = pick.NextUInt();
                if (NearAnyStart(context, x, z, 12))
                {
                    continue;
                }

                for (int c = 0; c < copies; c++)
                {
                    GenPoint copy = context.Copy(x, z, c);
                    placed += Group(context, copy.X, copy.Z, seed);
                }
            }
        }

        internal static bool NearAnyStart(MapGenContext context, int x, int z, int cells)
        {
            var p = new GenPoint(x, z);
            for (int s = 0; s < context.Starts.Count; s++)
            {
                if (TorusMath.Distance(p, context.Starts[s], context.Side) < cells << 16)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool OnHead(MapGenContext context, int cell)
        {
            for (int h = 0; h < context.Heads.Count; h++)
            {
                if (context.Index(context.Objects[context.Heads[h].ObjectIndex].Position) == cell)
                {
                    return true;
                }
            }

            return false;
        }

        // A group of 2-6 within a cell of (x, z), drawn from its own seed so every symmetric copy is the same group.
        private static int Group(MapGenContext context, long x, long z, uint seed)
        {
            var random = new StageRandom(seed, "wild-group");
            int members = 2 + random.NextInt(5);
            int put = 0;
            for (int m = 0; m < members; m++)
            {
                long ax = x + ((long)(random.NextFraction() - Fx.Half) * 2);
                long az = z + ((long)(random.NextFraction() - Fx.Half) * 2);
                var p = new GenPoint(TorusMath.WrapQ(ax, context.Side), TorusMath.WrapQ(az, context.Side));
                int i = context.Index(p);
                if (context.Land[i] != 0 && context.Steep[i] < 2 && !OnHead(context, i) && !context.IsVictoryReserved(i))
                {
                    context.Objects.Add(new MapObject(EntityKind.Unit, WildId, TribeId.Neutral, p, random.NextInt(Angle.StepsPerTurn)));
                    put++;
                }
            }

            return put;
        }
    }
}
