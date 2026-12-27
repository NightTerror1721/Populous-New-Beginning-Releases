using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Armageddon
{
    /// <summary>
    /// Armageddon's land (effect 44 at the muster): the site mounds, the trees set alight, the sites taken away, and the
    /// arena's morph toward its table with the apron levelled around it. Heights move through <see cref="HeightLayer.Set"/>;
    /// the changed cells go to the aftermath.
    /// </summary>
    internal static class ArenaTerrain
    {
        /// <summary>
        /// The 1.5's effect 44 <c>RAISE_LAND</c> at a site (owner 8, deleted at once): H = clamp(site height + lift, 0, 1,024);
        /// each of the 5 × 5 points around within <c>siteReach</c> rises to at least H · cos(d / 2) (only raises).
        /// </summary>
        internal static void Mound(World world, ArmageddonRules rules, WorldCoord site)
        {
            HeightLayer heights = world.Map.Heights;
            MapMetrics metrics = world.Map.Metrics;
            int top = new TerrainSampler(world.Map).HeightAt(site) + rules.SiteLift;
            top = top < 0 ? 0 : top > HeightLayer.MaxHeight ? HeightLayer.MaxHeight : top;
            CellCoord point = metrics.CellOf(site);
            for (int dz = -2; dz <= 2; dz++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int x = point.X + dx;
                    int z = point.Z + dz;
                    int d = metrics.DistanceUnits(site, metrics.Wrap(TerrainEditor.PointPosition(x, z)));
                    if (d > rules.SiteReach)
                    {
                        continue;
                    }

                    int h = (int)(((long)top * Angle.FromSteps((d / 2) & Angle.StepMask).Cos().Raw) >> 16);
                    if (h > heights[metrics.WrapCell(x, z).X, metrics.WrapCell(x, z).Z])
                    {
                        heights.Set(metrics.WrapCell(x, z).X, metrics.WrapCell(x, z).Z, h);
                    }
                }
            }

            world.TerrainAftermath.Mark(CellRegion.Around(point, 3, metrics));
        }

        /// <summary>
        /// The first turn: each tree within the arena's radius gets the burn effect on its cell (buildings there would
        /// collapse, none are left).
        /// </summary>
        internal static void BurnTrees(World world, ArmageddonState state, ArmageddonRules rules)
        {
            if (world.Definitions.Content == null || !world.Definitions.Content.TryFindEffect(rules.BurnEffect, out int burn))
            {
                return;
            }

            MapMetrics metrics = world.Map.Metrics;
            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (!scenery.IsAliveSlot(slot) || scenery.IsDestroyRequested(scenery.IdAt(slot)))
                {
                    continue;
                }

                ref SceneryData s = ref scenery.AtSlot(slot);
                if (world.Definitions.Scenery(s.Definition).Wood > 0 && metrics.IsWithinUnits(state.Centre, s.Transform.Position, rules.ArenaRadius)
                    && !world.Ignition.IsBurning(scenery.IdAt(slot)))
                {
                    world.EffectServices.Spawner.Spawn(burn, new EffectSpawn { Owner = TribeId.Neutral, Target = s.Transform.Position });
                }
            }
        }

        /// <summary>
        /// No reincarnation for the rest of the match.
        /// </summary>
        internal static void RemoveSites(World world, ArmageddonState state)
        {
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                if (state.OrderOf(tribe) < 0)
                {
                    continue;
                }

                world.Sites.SetEnabled(tribe, false);
                world.Sites.Pillars.SinkAll(tribe);
            }

            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (units.IsAliveSlot(slot) && state.OrderOf(units.AtSlot(slot).Owner) >= 0
                    && units.AtSlot(slot).Statuses.Has(StatusModifierKind.Ghost))
                {
                    world.Entities.RequestDestroy(units.IdAt(slot));
                }
            }
        }

        /// <summary>
        /// One morph turn with <paramref name="count"/> turns left (64 … 1): every height point within <c>arenaRadius</c> moves
        /// (target − h) / count toward the table (entry [r][c] = the point at dz = side / 2 − r, dx = side / 2 − c from the
        /// centre's cell), then the apron: <c>apronRays</c> rays every <c>apronAngleStep</c>, each point at the
        /// <c>apron</c> distances moves (<c>apronHeight</c> − h) / count (a point hit by several rays moves several times).
        /// </summary>
        internal static void Morph(World world, ArmageddonState state, ArmageddonRules rules, int count)
        {
            HeightLayer heights = world.Map.Heights;
            MapMetrics metrics = world.Map.Metrics;
            CellCoord centre = metrics.CellOf(state.Centre);
            int side = rules.ArenaSide;
            int half = side / 2;
            for (int r = 0; r < side; r++)
            {
                for (int c = 0; c < side; c++)
                {
                    CellCoord p = metrics.WrapCell(centre.X + half - c, centre.Z + half - r);
                    if (!metrics.IsWithinUnits(state.Centre, TerrainEditor.PointPosition(p.X, p.Z), rules.ArenaRadius))
                    {
                        continue;
                    }

                    int h = heights[p.X, p.Z];
                    int target = rules.Arena[(r * side) + c];
                    if (h != target)
                    {
                        heights.Set(p.X, p.Z, h + ((target - h) / count));
                    }
                }
            }

            for (int k = 0; k < rules.ApronRays; k++)
            {
                int heading = k * rules.ApronAngleStep;
                for (int i = 0; i < rules.Apron.Count; i++)
                {
                    CellCoord p = metrics.CellOf(ArenaLayout.Polar(metrics, state.Centre, heading, rules.Apron[i]));
                    int h = heights[p.X, p.Z];
                    if (h != rules.ApronHeight)
                    {
                        heights.Set(p.X, p.Z, h + ((rules.ApronHeight - h) / count));
                    }
                }
            }

            int reach = 2 + (MaxApron(rules) / MapMetrics.UnitsPerCell);
            world.TerrainAftermath.Mark(CellRegion.Around(centre, reach, metrics));
        }

        private static int MaxApron(ArmageddonRules rules)
        {
            int max = rules.ArenaRadius;
            for (int i = 0; i < rules.Apron.Count; i++)
            {
                max = System.Math.Max(max, rules.Apron[i]);
            }

            return max;
        }
    }
}
