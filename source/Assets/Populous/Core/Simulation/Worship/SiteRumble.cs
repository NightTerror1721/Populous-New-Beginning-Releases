using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Worship
{
    /// <summary>
    /// The rumble of a worship site that goes down or comes up: on each cell of the square <c>cells</c> around the centre cell
    /// (1: 3 × 3), a standing or rising building takes its damage limit ÷ <c>divisor</c>, once per cell it covers (the whole
    /// limit on the <c>final</c> rumble); on the final rumble a plan is removed and every burnable tree or plant (not a wood
    /// pile, not burning yet) catches fire (as <c>burn-obstacles</c>). Used by <see cref="SiteMotion"/> and the <c>rumble</c>
    /// piece.
    /// </summary>
    public static class SiteRumble
    {
        /// <summary>Turns a tree set alight by the rumble burns, with the fire at its foot.</summary>
        public const int FireTurns = 0x4c;

        /// <summary>Size of that fire, 1/16 of the fire object.</summary>
        public const int FireSize = 0x20;

        /// <summary>The fire scenery lit at a burning tree's foot.</summary>
        public const string FireScenery = "fire";

        /// <summary>The light effect of that fire (as <c>burn-cell-obstacles</c>).</summary>
        public const string FireLook = "burnt-fire-light";

        /// <summary>
        /// Rumbles around <paramref name="centre"/>; returns how many buildings, plans and trees it touched. <paramref name="scratch"/>
        /// holds the trees to set alight (cleared first and last). With <paramref name="only"/>, only those entities are touched.
        /// </summary>
        public static int Run(World world, CellCoord centre, int cells, int divisor, bool final, List<EntityId> scratch,
            HashSet<EntityId> only = null)
        {
            MapMetrics metrics = world.Map.Metrics;
            EntityRegistry entities = world.Entities;
            scratch.Clear();
            int touched = 0;
            for (int dz = -cells; dz <= cells; dz++)
            {
                for (int dx = -cells; dx <= cells; dx++)
                {
                    CellCoord cell = metrics.WrapCell(centre.X + dx, centre.Z + dz);
                    if (world.Footprints.TryGetBuilding(cell, out int slot) && entities.Buildings.IsAliveSlot(slot))
                    {
                        EntityId building = entities.Buildings.IdAt(slot);
                        ref BuildingData data = ref entities.Buildings.AtSlot(slot);
                        if (only != null && !only.Contains(building))
                        {
                            // not there yet (a head at level load touches only what was created before it)
                        }
                        else if (data.Phase == BuildingPhase.Plan)
                        {
                            if (final && BuildingSpawner.Remove(world, building, world.Tick, world.Events))
                            {
                                touched++;
                            }
                        }
                        else if (!entities.Buildings.IsDestroyRequested(building))
                        {
                            int limit = world.Definitions.Building(data.Definition).Definition.DamageLimit;
                            BuildingDamage.Apply(world, building, final ? limit : limit / System.Math.Max(1, divisor));
                            touched++;
                        }
                    }

                    if (final)
                    {
                        CollectBurnable(world, cell, scratch, only);
                    }
                }
            }

            touched += Ignite(world, scratch);
            scratch.Clear();
            return touched;
        }

        /// <summary>
        /// The heads of a level at load (scenery 9 in the first three world updates): each worship-site scenery placement
        /// rumbles once, finally, on what the placements before it created (the original creates the level's objects in record
        /// order). <paramref name="created"/> holds the entity of each placement. Like the rest of the level's creation it runs
        /// before the event buffer is attached: the view reads what it changed from the state.
        /// </summary>
        public static void AtLoad(World world, IReadOnlyList<EntityId> created)
        {
            var before = new HashSet<EntityId>();
            var scratch = new List<EntityId>();
            for (int i = 0; i < created.Count; i++)
            {
                EntityId id = created[i];
                if (id.IsNone)
                {
                    continue;
                }

                if (id.Kind == EntityKind.Scenery && world.Entities.Scenery.IsAlive(id))
                {
                    WorshipSiteDefinition rules = WorshipSites.DefinitionOf(world, id);
                    if (rules != null)
                    {
                        CellCoord cell = world.Map.Metrics.CellOf(world.Entities.Scenery.Get(id).Transform.Position);
                        Run(world, cell, rules.RumbleCells, rules.RumbleDivisor, true, scratch, before);
                    }
                }

                before.Add(id);
            }
        }

        // The final rumble's trees and plants on the cell (in the original: state 5, not type 11 the wood pile, not burning).
        private static void CollectBurnable(World world, CellCoord cell, List<EntityId> into, HashSet<EntityId> only)
        {
            EntityRegistry entities = world.Entities;
            int index = entities.Metrics.CellIndex(cell);
            for (int slot = entities.SceneryIndex.First(index); slot != SpatialIndex.None; slot = entities.SceneryIndex.Next(slot))
            {
                EntityId id = entities.Scenery.IdAt(slot);
                SceneryRoles roles = world.Definitions.Scenery(entities.Scenery.AtSlot(slot).Definition).Roles;
                if ((roles & SceneryRoles.Burnable) != 0 && (roles & (SceneryRoles.Pile | SceneryRoles.Fire)) == 0
                    && !entities.Scenery.IsDestroyRequested(id) && !world.Ignition.IsBurning(id) && (only == null || only.Contains(id)))
                {
                    into.Add(id);
                }
            }
        }

        private static int Ignite(World world, List<EntityId> trees)
        {
            if (trees.Count == 0)
            {
                return 0;
            }

            int fire = world.Definitions.TryFindScenery(FireScenery, out DefinitionIndex fireDefinition) ? fireDefinition.Value : -1;
            int look = world.EffectServices.Content.TryFindEffect(FireLook, out int lookEffect) ? lookEffect : -1;
            int lit = 0;
            for (int i = 0; i < trees.Count; i++)
            {
                EntityId tree = trees[i];
                if (!world.Entities.Scenery.IsAlive(tree))
                {
                    continue;
                }

                WorldCoord at = world.Entities.Scenery.Get(tree).Transform.Position;
                if (!world.Ignition.Ignite(tree, FireTurns, -1, TribeId.Neutral))
                {
                    continue;
                }

                if (world.Ignition.LightFire(at, fire, FireTurns, FireSize, true, true, out _) && look >= 0)
                {
                    world.EffectServices.Spawner.Spawn(look, new Effects.EffectSpawn { Owner = TribeId.Neutral, Target = at });
                }

                lit++;
            }

            return lit;
        }
    }
}
