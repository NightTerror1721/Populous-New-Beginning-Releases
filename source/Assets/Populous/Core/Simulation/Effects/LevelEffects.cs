using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// The level's effect placements (plan F10.2): those no trigger links spawn when the match is built (origin = the placement,
    /// target = its target or itself); linked ones become templates for the triggers.
    /// </summary>
    public static class LevelEffects
    {
        /// <summary>Spawns the unlinked effect placements of <paramref name="level"/> and keeps the linked ones as templates.</summary>
        public static void Populate(LevelDefinition level, World world, EntitySpawnReport report)
        {
            if (level == null || world == null)
            {
                throw new ArgumentNullException(level == null ? nameof(level) : nameof(world));
            }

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

            EffectServices services = world.EffectServices;
            for (int i = 0; i < level.Placements.Count; i++)
            {
                LevelPlacement placement = level.Placements[i];
                if (placement.Kind != EntityKind.Effect)
                {
                    continue;
                }

                if (!placement.Owner.IsNeutral && level.FindTribe(placement.Owner) == null)
                {
                    report?.AddSkipped(EntityKind.Effect, placement.DefinitionId, SpawnSkipReason.OwnerNotInPlay);
                    continue;
                }

                if (!services.Content.TryFindEffect(placement.DefinitionId, out int effect))
                {
                    report?.AddSkipped(EntityKind.Effect, placement.DefinitionId, SpawnSkipReason.UnknownDefinition);
                    continue;
                }

                WorldCoord target = placement.Target ?? placement.Position;
                if (linked.Contains(i))
                {
                    world.EffectTemplates.Add(new LevelEffectTemplate(i, effect, placement.Owner, placement.Position, target));
                    report?.AddSkipped(EntityKind.Effect, placement.DefinitionId, SpawnSkipReason.Template);
                    continue;
                }

                var spawn = new EffectSpawn { Owner = placement.Owner, Target = target, Origin = placement.Position };
                if (services.Spawner.Spawn(effect, in spawn).IsNone)
                {
                    report?.AddSkipped(EntityKind.Effect, placement.DefinitionId, SpawnSkipReason.PoolFull);
                }
                else
                {
                    report?.AddCreated(EntityKind.Effect, placement.DefinitionId);
                }
            }
        }
    }
}
