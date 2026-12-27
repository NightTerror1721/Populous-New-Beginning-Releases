using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// Finding and ending effects by what their definitions say: the owner's removal (<c>ownerRemoval</c>) and the effects a
    /// tag marks (the site levelling). No allocation.
    /// </summary>
    public static class OwnEffects
    {
        /// <summary>
        /// The first live effect of <paramref name="owner"/> (any owner when neutral), in slot order [P which one when several],
        /// whose definition lets its owner remove it and whose cell is within that range of <paramref name="point"/>'s cell, or none.
        /// </summary>
        public static EntityId FindRemovable(World world, TribeId owner, WorldCoord point)
        {
            CompiledEffects compiled = world.Definitions.Content.Effects;
            MapMetrics metrics = world.Map.Metrics;
            CellCoord at = metrics.CellOf(metrics.Wrap(point));
            EntityPool<EffectData> effects = world.Entities.Effects;
            for (int slot = 0; slot < effects.HighWater; slot++)
            {
                if (!effects.IsAliveSlot(slot) || effects.IsDestroyRequested(effects.IdAt(slot)))
                {
                    continue;
                }

                ref EffectData data = ref effects.AtSlot(slot);
                int range = compiled[data.Definition.Value].OwnerRemovalRange;
                if (range < 0 || (data.Flags & EffectFlags.Ending) != 0 || (!owner.IsNeutral && data.Owner != owner))
                {
                    continue;
                }

                CellCoord cell = metrics.CellOf(data.Transform.Position);
                if (Near(cell.X, at.X, range, metrics) && Near(cell.Z, at.Z, range, metrics))
                {
                    return effects.IdAt(slot);
                }
            }

            return EntityId.None;
        }

        /// <summary>True when an effect of kind <paramref name="effect"/> (compiled index) stands on cell <paramref name="cellIndex"/>.</summary>
        public static bool AnyOnCell(World world, int cellIndex, int effect)
        {
            EntityRegistry entities = world.Entities;
            EntityPool<EffectData> effects = entities.Effects;
            for (int slot = entities.EffectIndex.First(cellIndex); slot >= 0; slot = entities.EffectIndex.Next(slot))
            {
                if (effects.AtSlot(slot).Definition.Value == effect && !effects.IsDestroyRequested(effects.IdAt(slot)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Ends every effect with tag <paramref name="tag"/> standing on cell <paramref name="cellIndex"/>. True when one went.</summary>
        public static bool EndTaggedOnCell(World world, int cellIndex, string tag)
        {
            CompiledEffects compiled = world.Definitions.Content.Effects;
            EntityRegistry entities = world.Entities;
            EntityPool<EffectData> effects = entities.Effects;
            bool any = false;
            for (int slot = entities.EffectIndex.First(cellIndex); slot >= 0;)
            {
                int next = entities.EffectIndex.Next(slot);
                EntityId id = effects.IdAt(slot);
                if (!effects.IsDestroyRequested(id) && compiled[effects.AtSlot(slot).Definition.Value].HasTag(tag))
                {
                    any |= world.EffectServices.End(id);
                }

                slot = next;
            }

            return any;
        }

        // Within `range` cells on one axis, across the map edge.
        private static bool Near(int a, int b, int range, MapMetrics metrics)
        {
            int d = (a - b) & metrics.CellMask;
            return d <= range || d >= metrics.CellsPerSide - range;
        }
    }
}
