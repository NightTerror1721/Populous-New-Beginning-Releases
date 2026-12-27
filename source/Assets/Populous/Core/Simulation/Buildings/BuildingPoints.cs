using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The points of a placed building from its footprint shape, turned to its heading and measured from the centre of its
    /// anchor cell: the shape's spawn point, its entrance (door) and its attach points. The shape is the one of the model the
    /// building shows (a hut's three models each have their own: <see cref="BuildingStats.LookFootprint"/>,
    /// <see cref="BuildingLookChoice"/>), as the original reads the points from its object's own shape. The one place that does
    /// this sum. Pure.
    /// </summary>
    public static class BuildingPoints
    {
        /// <summary>The centre of the building's anchor cell, which every shape point is measured from.</summary>
        public static WorldCoord AnchorCentre(MapMetrics metrics, in BuildingData building) =>
            metrics.CellCenter(metrics.CellOf(building.Transform.Position));

        /// <summary>The shape's spawn point (also the centre of the builders' work circle).</summary>
        public static WorldCoord Spawn(MatchDefinitions definitions, MapMetrics metrics, in BuildingData building) =>
            metrics.Wrap(AnchorCentre(metrics, in building) + Shape(definitions, metrics, in building).Spawn(Quarter(in building)));

        /// <summary>
        /// The centre of the first <see cref="FootprintCellFlags.Launch"/> cell of the building's shape, in the original's cell
        /// order (rows, then cells); false when the shape has none.
        /// </summary>
        public static bool TryLaunch(MatchDefinitions definitions, MapMetrics metrics, in BuildingData building, out WorldCoord at)
        {
            CellCoord anchor = metrics.CellOf(building.Transform.Position);
            foreach (FootprintCell cell in Shape(definitions, metrics, in building).Cells(Quarter(in building)))
            {
                if (cell.Has(FootprintCellFlags.Launch))
                {
                    at = metrics.CellCenter(metrics.WrapCell(anchor.X + cell.Offset.X, anchor.Z + cell.Offset.Z));
                    return true;
                }
            }

            at = default;
            return false;
        }

        /// <summary>The door: the shape's entrance point.</summary>
        public static WorldCoord Door(MatchDefinitions definitions, MapMetrics metrics, in BuildingData building) =>
            metrics.Wrap(AnchorCentre(metrics, in building) + Shape(definitions, metrics, in building).Entrance(Quarter(in building)));

        /// <summary>
        /// Attach point <paramref name="index"/> (its place and its height above the building's ground, world units), moved by
        /// the offset of the model the building shows for its owner (<see cref="BuildingDefinition.TryAttachOffset"/>: the
        /// original's <c>smoke.txt</c>, so a red hut smokes from its own chimney); false when the shape has no such point.
        /// </summary>
        public static bool TryAttach(MatchDefinitions definitions, MapMetrics metrics, in BuildingData building, int index, out WorldCoord at,
            out int height)
        {
            BuildingStats stats = definitions.Building(building.Definition);
            int look = LookOf(metrics, in building, stats);
            if (!TryAttach(stats.LookFootprint(look), metrics, in building, index, out at, out height))
            {
                return false;
            }

            if (stats.Definition.TryAttachOffset(look, definitions.BuildingLayerOf(building.Owner), Quarter(in building), index, out int x, out int up, out int z))
            {
                at = metrics.Wrap(at + WorldOffset.FromUnits(x, z));
                height += up;
            }

            return true;
        }

        /// <summary>
        /// Attach point <paramref name="index"/> of <paramref name="footprint"/> (one of the building's look footprints,
        /// <see cref="BuildingStats.LookFootprint"/>) placed on <paramref name="building"/>; false when it has no such point.
        /// </summary>
        public static bool TryAttach(FootprintStats footprint, MapMetrics metrics, in BuildingData building, int index, out WorldCoord at,
            out int height)
        {
            ReadOnlySpan<WorldOffset> points = footprint.AttachPoints(Quarter(in building));
            if (index < 0 || index >= points.Length)
            {
                at = building.Transform.Position;
                height = 0;
                return false;
            }

            at = metrics.Wrap(AnchorCentre(metrics, in building) + points[index]);
            height = footprint.AttachHeight(index);
            return true;
        }

        // The shape of the model the building shows (its own footprint when the look has one choice).
        private static FootprintStats Shape(MatchDefinitions definitions, MapMetrics metrics, in BuildingData building)
        {
            BuildingStats stats = definitions.Building(building.Definition);
            return stats.LookFootprint(LookOf(metrics, in building, stats));
        }

        // The look's choice the building shows (the hut's three models), from its anchor cell.
        private static int LookOf(MapMetrics metrics, in BuildingData building, BuildingStats stats)
        {
            CellCoord cell = metrics.CellOf(building.Transform.Position);
            return BuildingLookChoice.At(cell.X, cell.Z, stats.Definition.LookFootprints.Count);
        }

        private static int Quarter(in BuildingData building) => FootprintStats.QuarterOf(building.Transform.Heading);

        /// <summary>
        /// A building's door point (the centre of its anchor cell plus its footprint's entrance) and its drop point, one cell
        /// further out along the door's main axis.
        /// </summary>
        public static void DoorPoints(EntityRegistry entities, EntityId id, out WorldCoord door, out WorldCoord drop)
        {
            ref BuildingData building = ref entities.Buildings.Get(id);
            MapMetrics metrics = entities.Metrics;
            door = BuildingPoints.Door(entities.Definitions, metrics, in building);
            WorldOffset entrance = metrics.Offset(BuildingPoints.AnchorCentre(metrics, in building), door);
            WorldOffset outward = Math.Abs(entrance.RawX) > Math.Abs(entrance.RawZ)
                ? WorldOffset.FromUnits(entrance.RawX < 0 ? -MapMetrics.UnitsPerCell : MapMetrics.UnitsPerCell, 0)
                : WorldOffset.FromUnits(0, entrance.RawZ < 0 ? -MapMetrics.UnitsPerCell : MapMetrics.UnitsPerCell);
            drop = metrics.Wrap(door + outward);
        }
    }
}
