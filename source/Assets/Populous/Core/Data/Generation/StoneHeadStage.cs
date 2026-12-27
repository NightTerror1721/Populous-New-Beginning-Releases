using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Stage 11 (plan F19.6.4): <see cref="StoneHeadSpec.Count"/> heads on walkable land ≥ 10 cells from every start.
    /// Contested = equidistant between the two nearest starts (distances divided by the seat weight, so heads drift to
    /// the weaker seat); Heights = highest ground; OnePerTribe = one at 17 % of the side from each start, same angle for
    /// all; Centre = round the map centre (caldera, peninsulas). Each head gives a spell drawn from the pool's allowed
    /// tiers or the allowed specials, with its Auto reward (<see cref="HeadAuto"/>) unless the spec sets a Custom one for
    /// that head index; the draw happens in both modes, so a custom edit moves nothing. Stream "heads".
    /// </summary>
    public static class StoneHeadStage
    {
        /// <summary>The definition of a stone head.</summary>
        public const string HeadId = "stone-head";

        private const int Candidates = 800;
        private static readonly int K17 = Fx.Hundredths(17);
        private static readonly int K10 = Fx.Hundredths(10);

        /// <summary>The placement a type and spec give.</summary>
        public static HeadPlacement PlacementOf(MapGenContext context) =>
            context.Type.Heads == HeadPlacement.Centre ? HeadPlacement.Centre : context.Spec.Heads.Placement;

        /// <summary>Places the heads; none when the spec asks none or no spell can be given.</summary>
        public static void Run(MapGenContext context, IReadOnlyList<HeadSpell> pool, HeadAutoRules rules = null)
        {
            StoneHeadSpec spec = context.Spec.Heads;
            rules = rules ?? HeadAutoRules.Default;
            List<HeadSpell> spells = Allowed(spec, pool);
            if (spec.Count == 0 || spells.Count == 0)
            {
                return;
            }

            int side = context.Side;
            int k = context.Starts.Count;
            StageRandom random = context.StageRng("heads");
            HeadPlacement mode = PlacementOf(context);
            var places = new List<GenPoint>(spec.Count);
            if (mode == HeadPlacement.OnePerTribe)
            {
                int rounds = Math.Max(1, spec.Count / k);
                var peopled = new bool[context.Cells];
                for (int o = 0; o < context.Objects.Count; o++)
                {
                    peopled[context.Index(context.Objects[o].Position)] = true; // wild people do not mark Occupied
                }

                long d = Fx.Mul(K17, side << 16);
                for (int r = 0; r < rounds; r++)
                {
                    // A round counts only when every tribe gets its head: one tribe short would make the map unfair. The
                    // round tries 8 directions (an eighth of a turn apart) before it gives up.
                    int a0 = random.NextInt(Angle.StepsPerTurn);
                    int before = places.Count;
                    int wanted = Math.Min(k, spec.Count - before);
                    for (int turn = 0; turn < 8; turn++)
                    {
                        int steps = a0 + (turn * Angle.StepsPerTurn / 8);
                        for (int s = 0; s < wanted; s++)
                        {
                            var a = Angle.FromSteps(steps + context.RotationOf(s));
                            GenPoint start = context.Starts[s];
                            var aim = new GenPoint(TorusMath.WrapQ(start.X + ((d * a.Cos().Raw) >> 16), side),
                                TorusMath.WrapQ(start.Z + ((d * a.Sin().Raw) >> 16), side));
                            if (!NearestFree(context, aim, places, peopled, out GenPoint free))
                            {
                                break;
                            }

                            places.Add(free);
                        }

                        if (places.Count - before == wanted)
                        {
                            break;
                        }

                        places.RemoveRange(before, places.Count - before);
                    }
                }
            }
            else
            {
                var scored = new List<(long Score, int Order, GenPoint Point)>(Candidates);
                for (int c = 0; c < Candidates; c++)
                {
                    var p = new GenPoint(random.NextCoordinate(side), random.NextCoordinate(side));
                    int i = context.Index(p);
                    if (context.Land[i] == 0 || context.Steep[i] > 1 || context.Occupied[i] != 0)
                    {
                        continue;
                    }

                    if (!Nearest(context, p, out long d0, out long d1))
                    {
                        continue;
                    }

                    long score = mode == HeadPlacement.Centre ? -TorusMath.Distance(p, new GenPoint(context.Centre, context.Centre), side)
                        : mode == HeadPlacement.Heights ? context.Height[i]
                        : -(d1 - d0) - Fx.Mul((int)Math.Min(int.MaxValue, d0), K10);
                    scored.Add((score, c, p));
                }

                scored.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Order.CompareTo(b.Order));
                int spacing = (mode == HeadPlacement.Centre ? 3 : 6) << 16;
                for (int c = 0; c < scored.Count && places.Count < spec.Count; c++)
                {
                    bool apart = true;
                    for (int h = 0; h < places.Count && apart; h++)
                    {
                        apart = TorusMath.Distance(places[h], scored[c].Point, side) > spacing;
                    }

                    if (apart)
                    {
                        places.Add(scored[c].Point);
                    }
                }
            }

            for (int h = 0; h < places.Count; h++)
            {
                GenPoint p = GenPoint.OfCell(places[h].CellX, places[h].CellZ).Wrapped(side);
                int i = context.Index(p);
                context.Land[i] = 1;
                context.Water[i] = 0;
                if (context.Height[i] < 32)
                {
                    context.Height[i] = 64;
                }

                context.Occupied[i] = 1;
                HeadReward reward = HeadAuto.For(spells[random.NextInt(spells.Count)], rules, spec.Uses);
                HeadReward custom = spec.CustomOf(h);
                context.Heads.Add(new StoneHead(context.Objects.Count, custom.IsSet ? custom : reward, reward));

                // One of the four quarters, as in every original level: people pray in front of its face.
                int heading = random.NextInt(Angle.StepsPerTurn) / Angle.QuarterTurn * Angle.QuarterTurn;
                context.Objects.Add(new MapObject(EntityKind.Scenery, HeadId, TribeId.Neutral, p, heading));
            }
        }

        /// <summary>The spells a head may give: pool spells (not specials) of the allowed tiers, then the allowed specials.</summary>
        public static List<HeadSpell> Allowed(StoneHeadSpec spec, IReadOnlyList<HeadSpell> pool)
        {
            var spells = new List<HeadSpell>();
            for (int i = 0; pool != null && i < pool.Count; i++)
            {
                if (pool[i].IsSpecial)
                {
                    continue;
                }

                for (int t = 0; t < spec.Tiers.Count; t++)
                {
                    if (spec.Tiers[t] == pool[i].Tier && !Has(spells, pool[i].Id))
                    {
                        spells.Add(pool[i]);
                    }
                }
            }

            for (int i = 0; i < spec.Specials.Count; i++)
            {
                if (!Has(spells, spec.Specials[i]))
                {
                    HeadSpell.TryFind(pool, spec.Specials[i], out HeadSpell special);
                    spells.Add(special);
                }
            }

            return spells;
        }

        private static bool Has(List<HeadSpell> spells, string id)
        {
            for (int i = 0; i < spells.Count; i++)
            {
                if (spells[i].Id == id)
                {
                    return true;
                }
            }

            return false;
        }

        // The two nearest starts by distance / seat weight; false when nearer than 10 cells to any.
        // The free walkable land cell nearest the aim, ring by ring up to 4 cells (none on water, a steep cell, a tree, a
        // wild person or another head); false when there is none.
        private static bool NearestFree(MapGenContext context, GenPoint aim, List<GenPoint> taken, bool[] peopled, out GenPoint found)
        {
            int side = context.Side;
            int cx = aim.CellX, cz = aim.CellZ;
            for (int r = 0; r <= 8; r++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r)
                        {
                            continue;
                        }

                        GenPoint p = GenPoint.OfCell(TorusMath.Wrap(cx + dx, side), TorusMath.Wrap(cz + dz, side));
                        int i = context.Index(p);
                        if (context.Land[i] == 0 || context.Water[i] != 0 || context.Steep[i] > 1 || context.Occupied[i] != 0 || peopled[i] || Taken(taken, p))
                        {
                            continue;
                        }

                        found = p;
                        return true;
                    }
                }
            }

            found = default;
            return false;
        }

        private static bool Taken(List<GenPoint> taken, GenPoint p)
        {
            for (int i = 0; i < taken.Count; i++)
            {
                if (taken[i].CellX == p.CellX && taken[i].CellZ == p.CellZ)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Nearest(MapGenContext context, GenPoint p, out long first, out long second)
        {
            first = long.MaxValue;
            second = long.MaxValue;
            for (int s = 0; s < context.Starts.Count; s++)
            {
                int d = TorusMath.Distance(p, context.Starts[s], context.Side);
                if (d < 10 << 16)
                {
                    return false;
                }

                long weighted = ((long)d << 16) / ForestStage.Weight(context, s);
                if (weighted < first)
                {
                    second = first;
                    first = weighted;
                }
                else if (weighted < second)
                {
                    second = weighted;
                }
            }

            if (second == long.MaxValue)
            {
                second = first;
            }

            return true;
        }
    }
}
