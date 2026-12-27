using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Visibility
{
    /// <summary>What the views ask the fog of war (plan F13.12 PR C); a null view is a match without fog.</summary>
    public static class VisibilityViewExtensions
    {
        /// <summary>True when <paramref name="viewer"/> is shown other tribes' things on the cell now.</summary>
        public static bool Shows(this IVisibilityView fog, TribeId viewer, CellCoord cell) =>
            fog == null || !fog.Enabled || fog.IsShown(viewer, cell);

        /// <summary>
        /// True when <paramref name="viewer"/> knows of what <paramref name="owner"/> does at <paramref name="at"/>: its own and
        /// its sight partners' always, others' (and no one's) where it is shown them. A neutral viewer sees all.
        /// </summary>
        public static bool ShowsOf(this IVisibilityView fog, TribeId viewer, TribeId owner, WorldCoord at) =>
            fog == null || !fog.Enabled || viewer.IsNeutral || (!owner.IsNeutral && (fog.PartnersOf(viewer) & (1 << owner.Index)) != 0)
            || fog.IsShown(viewer, fog.Metrics.CellIndex(fog.Metrics.CellOf(at)));

        /// <summary>The tribe of a unit, building, vehicle, scenery or effect; neutral for one that is gone.</summary>
        public static TribeId OwnerOf(this IEntityView entities, EntityId id)
        {
            int slot;
            switch (id.Kind)
            {
                case EntityKind.Unit when entities.Units.TryRead(id, out slot):
                    return entities.Units.Read(slot).Owner;
                case EntityKind.Building when entities.Buildings.TryRead(id, out slot):
                    return entities.Buildings.Read(slot).Owner;
                case EntityKind.Vehicle when entities.Vehicles.TryRead(id, out slot):
                    return entities.Vehicles.Read(slot).Owner;
                case EntityKind.Scenery when entities.Scenery.TryRead(id, out slot):
                    return entities.Scenery.Read(slot).Owner;
                case EntityKind.Effect when entities.Effects.TryRead(id, out slot):
                    return entities.Effects.Read(slot).Owner;
                default:
                    return TribeId.Neutral;
            }
        }

        /// <summary>The buildings <paramref name="viewer"/> remembers out of its sight; null without the grey fog.</summary>
        public static MemoryRecords<BuildingData> RememberedBuildings(this IVisibilityView fog, TribeId viewer) =>
            HasMemory(fog, viewer) ? fog.Memory.Buildings(viewer) : null;

        /// <summary>The scenery <paramref name="viewer"/> remembers out of its sight; null without the grey fog.</summary>
        public static MemoryRecords<SceneryData> RememberedScenery(this IVisibilityView fog, TribeId viewer) =>
            HasMemory(fog, viewer) ? fog.Memory.Scenery(viewer) : null;

        /// <summary>True when the grey fog applies to <paramref name="viewer"/>: a playing tribe that does not ignore the fog.</summary>
        public static bool HasMemory(this IVisibilityView fog, TribeId viewer) =>
            fog?.Memory != null && !viewer.IsNeutral && fog.Memory.Remembers(viewer) && !fog.IgnoresFog(viewer);
    }
}
