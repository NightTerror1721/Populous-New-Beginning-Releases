using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Simulation.Definitions;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Turns a level's placements into entities, before tick 0 and without events (plan F5, F5.4): in file order, so ids
    /// are deterministic; standing on the ground under their position; definitions looked up by id, so a level that
    /// names something the match does not define is reported instead of breaking the load.
    /// </summary>
    public static class LevelPopulator
    {
        /// <summary>Creates every placement of <paramref name="level"/> it can in <paramref name="registry"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="level"/>, <paramref name="definitions"/> or <paramref name="registry"/> is null.</exception>
        /// <remarks>
        /// With <paramref name="sceneryTemplates"/>, a scenery placement a trigger links is kept there instead (plan F12.5, D7);
        /// <paramref name="created"/>, when given, receives the entity of each placement in order (none when skipped).
        /// </remarks>
        public static EntitySpawnReport Populate(LevelDefinition level, MatchDefinitions definitions, EntityRegistry registry,
            TerrainSampler ground, List<LevelSceneryTemplate> sceneryTemplates = null, List<EntityId> created = null)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }

            var report = new EntitySpawnReport();
            HashSet<int> linked = sceneryTemplates != null ? LinkedPlacements(level) : null;
            created?.Clear();
            for (int i = 0; i < level.Placements.Count; i++)
            {
                LevelPlacement placement = level.Placements[i];
                created?.Add(EntityId.None);
                if (placement.Kind == EntityKind.Effect)
                {
                    continue; // effects need the world's services: LevelEffects (plan F10.2)
                }

                if (placement.Kind == EntityKind.Scenery && linked != null && linked.Contains(i)
                    && definitions.TryFindScenery(placement.DefinitionId, out DefinitionIndex template))
                {
                    sceneryTemplates.Add(new LevelSceneryTemplate(i, template, placement.Owner,
                        registry.SceneryPlace(template, placement.Position), placement.Heading, placement.Variant));
                    report.AddSkipped(placement.Kind, placement.DefinitionId, SpawnSkipReason.Template);
                    continue;
                }

                SpawnSkipReason reason = Spawn(level, definitions, registry, ground, placement, out EntityId id);
                if (created != null)
                {
                    created[i] = id;
                }

                if (reason == SpawnSkipReason.None)
                {
                    report.AddCreated(placement.Kind, placement.DefinitionId);
                }
                else
                {
                    report.AddSkipped(placement.Kind, placement.DefinitionId, reason);
                }
            }
            return report;
        }

        // The placements some trigger links.
        private static HashSet<int> LinkedPlacements(LevelDefinition level)
        {
            var linked = new HashSet<int>();
            foreach (LevelTrigger trigger in level.Triggers)
            {
                foreach (LevelElementRef link in trigger.Links)
                {
                    if (link.Kind == LevelElementKind.Placement)
                    {
                        linked.Add(link.Index);
                    }
                }
            }

            return linked;
        }

        private static SpawnSkipReason Spawn(LevelDefinition level, MatchDefinitions definitions, EntityRegistry registry,
            TerrainSampler ground, in LevelPlacement placement, out EntityId id)
        {
            id = EntityId.None;
            if (placement.Kind != EntityKind.Unit && placement.Kind != EntityKind.Building && placement.Kind != EntityKind.Scenery
                && placement.Kind != EntityKind.Vehicle)
            {
                return SpawnSkipReason.KindNotYetSupported;
            }
            if (placement.Owner != TribeId.Neutral && level.FindTribe(placement.Owner) == null)
            {
                return SpawnSkipReason.OwnerNotInPlay;
            }

            int altitude = ground.HeightAt(placement.Position);
            DefinitionIndex definition;
            switch (placement.Kind)
            {
                case EntityKind.Unit:
                    if (!definitions.TryFindUnit(placement.DefinitionId, out definition))
                    {
                        return SpawnSkipReason.UnknownDefinition;
                    }
                    if (!registry.TryCreateUnit(definition, placement.Owner, placement.Position, placement.Heading, altitude, 0, out id))
                    {
                        return SpawnSkipReason.PoolFull;
                    }

                    // A wild person placed by the level starts its roam standing (in the original: WILD_ROAM, substate 1
                    // entered), so it waits 64 … 127 turns before its first walk.
                    if (definitions.Unit(definition).Role == Populous.Data.Definitions.UnitRole.Wild)
                    {
                        registry.Units.Get(id).Needs.StandFirst = true;
                    }

                    return SpawnSkipReason.None;
                case EntityKind.Building:
                    if (!definitions.TryFindBuilding(placement.DefinitionId, out definition))
                    {
                        return SpawnSkipReason.UnknownDefinition;
                    }
                    return registry.TryCreateBuilding(definition, placement.Owner, placement.Position, placement.Heading, altitude,
                        placement.Variant, out id)
                        ? SpawnSkipReason.None
                        : SpawnSkipReason.PoolFull;
                case EntityKind.Vehicle:
                    if (!definitions.TryFindVehicle(placement.DefinitionId, out definition))
                    {
                        return SpawnSkipReason.UnknownDefinition;
                    }

                    // Vessels float at sea level; balloons start on the ground and climb when they move (F7.8).
                    return registry.TryCreateVehicle(definition, placement.Owner, placement.Position, placement.Heading,
                        definitions.Vehicle(definition).Movement.Profile.Height == Populous.Data.Definitions.HeightMode.SeaSurface ? 0 : altitude, out id)
                        ? SpawnSkipReason.None
                        : SpawnSkipReason.PoolFull;
                default:
                    if (!definitions.TryFindScenery(placement.DefinitionId, out definition))
                    {
                        return SpawnSkipReason.UnknownDefinition;
                    }
                    WorldCoord place = registry.SceneryPlace(definition, placement.Position);
                    return registry.TryCreateScenery(definition, placement.Owner, place, placement.Heading, ground.HeightAt(place),
                        placement.Variant, out id)
                        ? SpawnSkipReason.None
                        : SpawnSkipReason.PoolFull;
            }
        }
    }
}
