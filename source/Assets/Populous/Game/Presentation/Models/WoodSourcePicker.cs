using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The tree or wood pile under the pointer (plan F8.5): the nearest one with wood within <see cref="PickUnits"/> of the
    /// ground point picked, so a click on a tree gives a gather-wood order. Reads the world's view; no allocation.
    /// </summary>
    public static class WoodSourcePicker
    {
        /// <summary>How close to the ground point a tree counts as clicked (world units).</summary>
        public const int PickUnits = 192;

        /// <summary>The wood source nearest <paramref name="ground"/>; false when none is within <see cref="PickUnits"/>.</summary>
        /// <summary>True when <paramref name="id"/> is a tree or pile with wood left; <paramref name="at"/> = its position.</summary>
        public static bool IsWoodSource(IWorldView world, EntityId id, out WorldCoord at)
        {
            at = default;
            if (world == null || id.Kind != Populous.Core.Identity.EntityKind.Scenery || !world.Entities.Scenery.TryRead(id, out int slot))
            {
                return false;
            }

            ref readonly SceneryData item = ref world.Entities.Scenery.Read(slot);
            if (item.Wood <= 0 || (world.Definitions.Scenery(item.Definition).Roles & (SceneryRoles.Tree | SceneryRoles.Pile)) == 0)
            {
                return false;
            }

            at = item.Transform.Position;
            return true;
        }

        /// <summary>The nearest tree or pile with wood within <see cref="PickUnits"/> of <paramref name="ground"/> (fallback when no model is under the pointer).</summary>
        public static bool TryFind(IWorldView world, WorldCoord ground, out EntityId source, out WorldCoord at)
        {
            source = EntityId.None;
            at = default;
            if (world == null)
            {
                return false;
            }

            EntityPoolView<SceneryData> scenery = world.Entities.Scenery;
            MapMetrics metrics = world.Map.Metrics;
            long best = (long)PickUnits << WorldCoord.SubUnitBits;
            best *= best;
            foreach (int slot in scenery.Slots)
            {
                ref readonly SceneryData item = ref scenery.Read(slot);
                if (item.Wood <= 0 || (world.Definitions.Scenery(item.Definition).Roles & (SceneryRoles.Tree | SceneryRoles.Pile)) == 0)
                {
                    continue;
                }

                long d = metrics.DistanceSquaredRaw(ground, item.Transform.Position);
                if (d <= best)
                {
                    best = d;
                    source = scenery.IdAt(slot);
                    at = item.Transform.Position;
                }
            }

            return !source.IsNone;
        }
    }
}
