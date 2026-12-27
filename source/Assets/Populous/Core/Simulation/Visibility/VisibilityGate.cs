using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Visibility
{
    /// <summary>
    /// What a tribe may order against under the fog of war (plan F13.12 A.5): people and vehicles it is shown now, buildings and
    /// scenery it is shown or remembers (the grey fog draws their last state; without line of sight, on explored cells), points on explored cells.
    /// Own and allied things always pass. Without fog everything passes.
    /// </summary>
    public static class VisibilityGate
    {
        /// <summary>True when <paramref name="tribe"/> may target <paramref name="target"/>; a dead or unknown id passes (the handlers reject it).</summary>
        public static bool MayTarget(World world, TribeId tribe, EntityId target)
        {
            VisibilityLayer layer = world.Visibility;
            if (!layer.Enabled || tribe.IsNeutral || target.IsNone)
            {
                return true;
            }

            EntityRegistry entities = world.Entities;
            MapMetrics metrics = world.Map.Metrics;
            switch (target.Kind)
            {
                case EntityKind.Unit:
                    if (!entities.Units.IsAlive(target))
                    {
                        return true;
                    }

                    ref readonly UnitData unit = ref entities.Units.Get(target);
                    return Own(layer, tribe, unit.Owner) || layer.IsShown(tribe, metrics.CellOf(unit.Transform.Position));
                case EntityKind.Vehicle:
                    if (!entities.Vehicles.IsAlive(target))
                    {
                        return true;
                    }

                    ref readonly VehicleData vehicle = ref entities.Vehicles.Get(target);
                    return Own(layer, tribe, vehicle.Owner) || layer.IsShown(tribe, metrics.CellOf(vehicle.Transform.Position));
                case EntityKind.Building:
                    if (!entities.Buildings.IsAlive(target))
                    {
                        return true;
                    }

                    ref readonly BuildingData building = ref entities.Buildings.Get(target);
                    return Own(layer, tribe, building.Owner) || Known(layer, tribe, target, metrics.CellOf(building.Transform.Position));
                case EntityKind.Scenery:
                    return !entities.Scenery.IsAlive(target)
                        || Known(layer, tribe, target, metrics.CellOf(entities.Scenery.Get(target).Transform.Position));
                default:
                    return true;
            }
        }

        /// <summary>True when <paramref name="tribe"/> may target the point <paramref name="at"/> (an explored cell).</summary>
        public static bool MayTarget(World world, TribeId tribe, WorldCoord at) =>
            tribe.IsNeutral || world.Visibility.IsExplored(tribe, world.Map.Metrics.CellOf(world.Map.Metrics.Wrap(at)));

        // Shown now, or remembered from when it was (the exploration rule alone shows every explored cell).
        private static bool Known(VisibilityLayer layer, TribeId tribe, EntityId id, CellCoord cell) =>
            layer.IsShown(tribe, cell) || (layer.Memory != null && layer.Memory.Knows(tribe, id));

        private static bool Own(VisibilityLayer layer, TribeId tribe, TribeId owner) =>
            !owner.IsNeutral && (layer.PartnersOf(tribe) & (1 << owner.Index)) != 0;
    }
}
