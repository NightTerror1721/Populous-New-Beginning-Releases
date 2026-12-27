using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Populous.Core.Spatial;
using Populous.Data.Levels;

namespace Populous.Data.Generation
{
    /// <summary>
    /// The procedural map generator (plan F19.6): terrain (stages 1-7), territory, stone heads, forests, wild people,
    /// decoration, world and validation, then an ordinary <see cref="LevelDefinition"/>. The attempt (seed, seed + 1 …) and
    /// the free starts are chosen on the spec's <see cref="ProceduralMapSpec.BaseShape"/> (plan F19.6 §9.1): terrain-first
    /// types one attempt for every tribe count, their sites derived from one tribe more or fewer; free torus rows the fairest valid of
    /// <see cref="Attempts"/>; symmetric maps the first valid one. Land %, coast, relief, trees, heads … then reshape that
    /// map, never pick another one (unless land % or coast leave it unplayable: <see cref="MapGenReport.ShapeChanged"/>).
    /// Same spec + catalog + pool = same map on any machine.
    /// </summary>
    public static class ProceduralMapGenerator
    {
        /// <summary>Attempts tried at most.</summary>
        public const int Attempts = 8;

        private const int Remembered = 64;

        // Terrain-first types: the sites every other tribe count derives from (plan F19.6 §9.1 K5).
        private const int ReferenceTribes = 4;

        // Terrain-first types: the tribe counts whose fairness picks the attempt shared by every count.
        private static readonly int[] SampledTribes = { 2, 4, 8 };

        // Fresh site searches (stream variants) tried per tribe count on the shared terrain.
        private const int SiteVariants = 6;

        // Fairness points a fresh site search must win by to replace the sites derived from one tribe more or fewer.
        private const int FreshMargin = 12;

        // Shape key → chosen attempt and free starts (the slider of a parameter that is not the shape regenerates one attempt).
        private static readonly Dictionary<(MapTypeCatalog, string), (int Attempt, GenPoint[] Starts)> Chosen =
            new Dictionary<(MapTypeCatalog, string), (int, GenPoint[])>();

        private static readonly Queue<(MapTypeCatalog, string)> ChosenOrder = new Queue<(MapTypeCatalog, string)>();

        /// <summary>Generates the map of <paramref name="spec"/>.</summary>
        /// <param name="spec">The parameters.</param>
        /// <param name="types">The map types and world groups.</param>
        /// <param name="headSpells">The spells heads may give (by tier); null or empty = only the spec's specials.</param>
        public static GeneratedMap Generate(ProceduralMapSpec spec, MapTypeCatalog types, IReadOnlyList<HeadSpell> headSpells = null)
        {
            if (spec == null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            if (types == null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            (int attempt, GenPoint[] starts) = Choose(spec, types);
            MapGenContext best = Run(spec, types, headSpells, attempt, starts);
            TribeMapMetrics[] metrics = MapValidator.Measure(best);
            MapGenRejection rejection = MapValidator.Check(best, metrics);
            bool shapeChanged = false;
            if (rejection != MapGenRejection.None && !spec.HasBaseLand)
            {
                // Land % or coast left the base map unplayable: the attempt and starts of the spec's own shape (§9.1 K2).
                (int a, GenPoint[] s) = ChooseAmong(spec.Shape(), spec.ShapeKey, types);
                MapGenContext other = Run(spec, types, headSpells, a, s);
                TribeMapMetrics[] m = MapValidator.Measure(other);
                MapGenRejection r = MapValidator.Check(other, m);
                if (r == MapGenRejection.None)
                {
                    (attempt, best, metrics, rejection, shapeChanged) = (a, other, m, r, true);
                }
            }

            int fairness = MapValidator.Fairness(metrics);
            MapTypeDefinition type = best.Type;
            string world = WorldPicker.Resolve(spec.World, type.WorldGroup, types, best.StageRng("world"));
            LevelDefinition level = LevelAssembler.Build(best, world, out CellCoord origin);
            bool uneven = false;
            for (int s = 0; s < best.SeatWeight.Length; s++)
            {
                uneven |= best.SeatWeight[s] != Fx.One;
            }

            var report = new MapGenReport(metrics, fairness, attempt, uneven, world, best.Symmetry.Mode, rejection, best.Objects.Count, shapeChanged);
            var heads = new HeadReward[best.Heads.Count];
            for (int h = 0; h < heads.Length; h++)
            {
                heads[h] = best.Heads[h].Auto;
            }

            return new GeneratedMap(level, report, origin, heads);
        }

        /// <summary>
        /// What the controls of <paramref name="type"/> do, for the setup screen: land % (false = fixed by the shape) and
        /// own mountains (false = the mountain control only adds crests above its default, <see cref="SharedLayers"/>).
        /// </summary>
        public static void Controls(MapTypeDefinition type, out bool landPercent, out bool ownMountains)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            IMapTypeAlgorithm algorithm = MapTypeAlgorithms.Create(type.Algorithm);
            landPercent = algorithm.UsesLandPercent;
            ownMountains = algorithm.HasMountains;
        }

        /// <summary>
        /// The attempt of <paramref name="spec"/>'s base shape (§9.1 K1: land % and coast at the type's defaults) and, for a
        /// terrain-first type, its starts (null otherwise); remembered per base shape. Terrain-first types take the first valid
        /// attempt, its sites grown from those of one tribe fewer (K5); other types the fairest valid of the attempts.
        /// </summary>
        public static (int Attempt, GenPoint[] Starts) Choose(ProceduralMapSpec spec, MapTypeCatalog types)
        {
            if (spec == null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            if (types == null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            MapTypeDefinition type = types.Get(spec.TypeId);
            bool rows = TerrainGenerator.LayoutOf(type, spec) == StartLayout.Rows;
            ProceduralMapSpec shape = spec.BaseShape(rows);
            string key = spec.BaseShapeKey(rows);
            bool terrainFirst = TerrainGenerator.IsTerrainFirst(type, spec);
            return terrainFirst ? ChooseTerrainFirst(shape, key, types) : ChooseAmong(shape, key, types);
        }

        // Terrain-first (§9.1 K5): one attempt for every tribe count (ReferenceAttempt), so the terrain stays when tribes are
        // added or removed. The sites of k tribes come from those of k ∓ 1 (one site added or the most crowded one dropped),
        // unless a fresh search on the same terrain is fairer by FreshMargin points.
        private static (int Attempt, GenPoint[] Starts) ChooseTerrainFirst(ProceduralMapSpec shape, string key, MapTypeCatalog types)
        {
            if (TryRemembered(types, "t|" + key, out var known))
            {
                return known;
            }

            int k = shape.Tribes;
            (int attempt, GenPoint[] referenceStarts) = ReferenceAttempt(shape, types);
            (int, GenPoint[]) pick;
            if (k == ReferenceTribes)
            {
                pick = (attempt, referenceStarts);
            }
            else
            {
                GenPoint[] derived = Derived(shape, types, attempt);
                (int freshScore, GenPoint[] fresh) = FreshSites(shape, types, attempt);
                int derivedScore = derived != null ? Score(Run(shape, types, null, attempt, derived)) : -1;
                if (derivedScore >= 0 && derivedScore + FreshMargin >= freshScore)
                {
                    pick = (attempt, derived);
                }
                else if (freshScore >= 0)
                {
                    pick = (attempt, fresh);
                }
                else
                {
                    pick = ChooseAmong(shape, key, types); // this terrain cannot host k tribes: another attempt
                }
            }

            Remember(types, "t|" + key, pick);
            return (pick.Item1, (GenPoint[])pick.Item2?.Clone());
        }

        // The terrain-first attempt of every tribe count of this shape: the one with the best summed fairness over
        // SampledTribes (sites searched afresh, a rejected count scores 0), and its sites for ReferenceTribes.
        private static (int Attempt, GenPoint[] Starts) ReferenceAttempt(ProceduralMapSpec shape, MapTypeCatalog types)
        {
            ProceduralMapSpec reference = WithTribes(shape, ReferenceTribes);
            string key = "r|" + reference.BaseShapeKey(false);
            if (TryRemembered(types, key, out var known))
            {
                return known;
            }

            var scores = new int[Attempts];
            var starts = new GenPoint[Attempts][];
            Parallel.For(0, Attempts * SampledTribes.Length, job =>
            {
                int a = job / SampledTribes.Length;
                int k = SampledTribes[job % SampledTribes.Length];
                MapGenContext context = Run(WithTribes(shape, k), types, null, a);
                int score = Math.Max(0, Score(context));
                Interlocked.Add(ref scores[a], score);
                if (k == ReferenceTribes)
                {
                    starts[a] = Copy(context.Starts);
                }
            });
            int best = 0;
            for (int a = 1; a < Attempts; a++)
            {
                best = scores[a] > scores[best] ? a : best;
            }

            (int score, GenPoint[] fairest) = FreshSites(reference, types, best);
            (int, GenPoint[]) pick = (best, score >= 0 ? fairest : starts[best]);
            Remember(types, key, pick);
            return (pick.Item1, (GenPoint[])pick.Item2.Clone());
        }

        // The fairest of SiteVariants fresh site searches on attempt a's terrain (its score, −1 when every one is rejected).
        private static (int Score, GenPoint[] Starts) FreshSites(ProceduralMapSpec shape, MapTypeCatalog types, int attempt)
        {
            var scores = new int[SiteVariants];
            var sites = new GenPoint[SiteVariants][];
            Parallel.For(0, SiteVariants, v =>
            {
                MapGenContext terrain = TerrainGenerator.Build(shape, types, attempt, null, v);
                sites[v] = Copy(terrain.Starts);
                scores[v] = Score(Run(shape, types, null, attempt, sites[v]));
            });
            int best = 0;
            for (int v = 1; v < SiteVariants; v++)
            {
                best = scores[v] > scores[best] ? v : best;
            }

            return (scores[best], sites[best]);
        }

        // Fairness of a valid attempt, −1 when it is rejected.
        private static int Score(MapGenContext context)
        {
            TribeMapMetrics[] metrics = MapValidator.Measure(context);
            return MapValidator.Check(context, metrics) == MapGenRejection.None ? MapValidator.Fairness(metrics) : -1;
        }

        // The sites of k − 1 tribes plus the best new one (k above the reference), or those of k + 1 without the most crowded
        // one (k below); null when that neighbour took another attempt.
        private static GenPoint[] Derived(ProceduralMapSpec shape, MapTypeCatalog types, int attempt)
        {
            int k = shape.Tribes;
            ProceduralMapSpec next = WithTribes(shape, k > ReferenceTribes ? k - 1 : k + 1);
            (int a, GenPoint[] kept) = ChooseTerrainFirst(next, next.BaseShapeKey(false), types);
            if (a != attempt || kept == null)
            {
                return null;
            }

            if (k > ReferenceTribes)
            {
                MapGenContext terrain = TerrainGenerator.Build(next, types, attempt, kept);
                return StartSiteSearch.Extend(terrain, kept);
            }

            return WithoutMostCrowded(kept, (int)shape.Size);
        }

        // The sites without the one nearest to another (ties: the later one), the others in their order.
        private static GenPoint[] WithoutMostCrowded(GenPoint[] sites, int side)
        {
            int drop = 0;
            int nearest = int.MaxValue;
            for (int a = 0; a < sites.Length; a++)
            {
                for (int b = 0; b < sites.Length; b++)
                {
                    int d = a == b ? int.MaxValue : TorusMath.Distance(sites[a], sites[b], side);
                    if (d <= nearest)
                    {
                        nearest = d;
                        drop = Math.Max(a, b);
                    }
                }
            }

            var result = new GenPoint[sites.Length - 1];
            for (int s = 0, r = 0; s < sites.Length; s++)
            {
                if (s != drop)
                {
                    result[r++] = sites[s];
                }
            }

            return result;
        }

        private static ProceduralMapSpec WithTribes(ProceduralMapSpec shape, int tribes) => new ProceduralMapSpec.Builder
        {
            Size = shape.Size, TypeId = shape.TypeId, Tribes = tribes, Seed = shape.Seed, Symmetry = shape.Symmetry,
            VictoryCentre = shape.VictoryCentre,
        }.Build();

        private static GenPoint[] Copy(IReadOnlyList<GenPoint> starts)
        {
            var copy = new GenPoint[starts.Count];
            for (int s = 0; s < copy.Length; s++)
            {
                copy[s] = starts[s];
            }

            return copy;
        }

        private static bool TryRemembered(MapTypeCatalog types, string key, out (int, GenPoint[]) pick)
        {
            lock (Chosen)
            {
                if (Chosen.TryGetValue((types, key), out var known))
                {
                    pick = (known.Attempt, (GenPoint[])known.Starts?.Clone()); // the remembered starts stay as they were
                    return true;
                }
            }

            pick = default;
            return false;
        }

        private static void Remember(MapTypeCatalog types, string key, (int, GenPoint[]) pick)
        {
            lock (Chosen)
            {
                if (!Chosen.ContainsKey((types, key)))
                {
                    Chosen[(types, key)] = pick;
                    ChosenOrder.Enqueue((types, key));
                    while (ChosenOrder.Count > Remembered)
                    {
                        Chosen.Remove(ChosenOrder.Dequeue());
                    }
                }
            }
        }

        // Every attempt of the shape generated (in parallel) and validated: free symmetry keeps the fairest valid one,
        // symmetric maps the first valid one.
        private static (int Attempt, GenPoint[] Starts) ChooseAmong(ProceduralMapSpec shape, string shapeKey, MapTypeCatalog types)
        {
            string key = "a|" + shapeKey;
            if (TryRemembered(types, key, out var known))
            {
                return known;
            }

            var contexts = new MapGenContext[Attempts];
            Parallel.For(0, Attempts, a => contexts[a] = Run(shape, types, null, a));
            int bestAttempt = 0;
            MapGenRejection bestRejection = MapGenRejection.None;
            int bestFairness = -1;
            for (int a = 0; a < Attempts; a++)
            {
                MapGenContext context = contexts[a];
                TribeMapMetrics[] metrics = MapValidator.Measure(context);
                MapGenRejection rejection = MapValidator.Check(context, metrics);
                int fairness = MapValidator.Fairness(metrics);
                bool better = bestFairness < 0
                    || (rejection == MapGenRejection.None && bestRejection != MapGenRejection.None)
                    || ((rejection == MapGenRejection.None) == (bestRejection == MapGenRejection.None) && fairness > bestFairness);
                if (better)
                {
                    bestAttempt = a;
                    bestRejection = rejection;
                    bestFairness = fairness;
                }

                if (rejection == MapGenRejection.None && context.Symmetry.Mode != MapSymmetry.Free)
                {
                    break;
                }
            }

            MapGenContext chosen = contexts[bestAttempt];
            GenPoint[] starts = null;
            if (chosen.TerrainFirst)
            {
                starts = new GenPoint[chosen.Starts.Count];
                for (int s = 0; s < starts.Length; s++)
                {
                    starts[s] = chosen.Starts[s];
                }
            }

            (int, GenPoint[]) pick = (bestAttempt, starts);
            Remember(types, key, pick);
            return (bestAttempt, (GenPoint[])starts?.Clone());
        }

        /// <summary>One attempt: every stage on seed + <paramref name="attempt"/>, before validation.</summary>
        public static MapGenContext Run(ProceduralMapSpec spec, MapTypeCatalog types, IReadOnlyList<HeadSpell> headSpells, int attempt) =>
            Run(spec, types, headSpells, attempt, null);

        /// <summary>
        /// One attempt with the given free <paramref name="starts"/> (terrain-first types; null = searched on this terrain).
        /// Heads go before trees and wild people, so neither moves a head.
        /// </summary>
        public static MapGenContext Run(ProceduralMapSpec spec, MapTypeCatalog types, IReadOnlyList<HeadSpell> headSpells, int attempt,
            IReadOnlyList<GenPoint> starts)
        {
            MapGenContext context = TerrainGenerator.Build(spec, types, attempt, starts);
            for (int i = 0; spec.VictoryCentre && i < context.Cells; i++)
            {
                context.Occupied[i] |= context.IsVictoryReserved(i) ? (byte)1 : (byte)0; // no head, tree or plant on the gargoyle's site
            }

            TerritoryStage.Run(context);
            StoneHeadStage.Run(context, headSpells, types.HeadAuto);
            ForestStage.Run(context);
            WildStage.Run(context);
            DecorationStage.Run(context);
            return context;
        }
    }
}
