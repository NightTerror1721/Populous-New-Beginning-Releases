using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The door queue of a building with role <see cref="BuildingRoles.DoorQueue"/> (training and vehicle huts): people who
    /// come within <see cref="HutRules.QueueJoinReach"/> of the door while the room is taken (or a queue is already there) line
    /// up, in join order (<see cref="RosterKind.Waiters"/>), on points <see cref="HutRules.QueueStep"/> apart that follow the
    /// outline of the building's body: slot 0 is the door itself, the rest start in the door cell next to the body and walk
    /// around it through the footprint's margin cells, the body always on the same side. Only the head goes in. Pure.
    /// </summary>
    public static class DoorQueue
    {
        // The four axis directions in the original's turn order (heading h moves by (sin h, cos h): 0 = +z, 1 = +x, 2 = −z,
        // 3 = −x; a quarter turn adds 1).
        private static readonly int[] StepX = { 0, 1, 0, -1 };
        private static readonly int[] StepZ = { 1, 0, -1, 0 };

        /// <summary>
        /// Whether <paramref name="unit"/> lines up at <paramref name="building"/>'s door when it cannot go in at once: a
        /// building with a door queue; at a training building only one who can train there (one of the type it makes, or one
        /// that can never train).
        /// </summary>
        public static bool Queues(World world, in BuildingData building, in UnitData unit)
        {
            if (!world.Definitions.Building(building.Definition).Has(BuildingRoles.DoorQueue))
            {
                return false;
            }

            if (world.BuildingWorks.Of(building.Definition) != world.BuildingWorks.Training)
            {
                return true;
            }

            return world.BuildingWorks.Training.TryProduced(building.Definition, out DefinitionIndex produced)
                && unit.Definition != produced && TrainingWork.CanTrain(world, in unit);
        }

        /// <summary>
        /// Where queue slot <paramref name="slot"/> of <paramref name="building"/> stands.
        /// </summary>
        public static WorldCoord SlotPoint(World world, EntityId building, int slot)
        {
            ref BuildingData b = ref world.Entities.Buildings.Get(building);
            MapMetrics metrics = world.Map.Metrics;
            BuildingStats stats = world.Definitions.Building(b.Definition);
            CellCoord anchorCell = metrics.CellOf(b.Transform.Position);
            FootprintStats shape = stats.LookFootprint(BuildingLookChoice.At(anchorCell.X, anchorCell.Z, stats.Definition.LookFootprints.Count));
            int quarter = FootprintStats.QuarterOf(b.Transform.Heading);
            WorldCoord centre = metrics.CellCenter(anchorCell);
            WorldOffset door = shape.Entrance(quarter);
            if (slot <= 0)
            {
                return metrics.Wrap(centre + door);
            }

            // Units from the anchor cell's corner, so the original's cell (512) and sub-cell (64) snapping keeps its grid.
            const int half = MapMetrics.UnitsPerCell / 2;
            int doorX = (door.RawX >> WorldCoord.SubUnitBits) + half;
            int doorZ = (door.RawZ >> WorldCoord.SubUnitBits) + half;
            WorldOffset spawn = shape.Spawn(quarter);
            int inward = Quarter((spawn.RawX >> WorldCoord.SubUnitBits) + half - doorX, (spawn.RawZ >> WorldCoord.SubUnitBits) + half - doorZ);

            // The start: in the door cell, on the sub-cell row next to the body, the cross axis on a sub-cell centre.
            const int cellMask = ~(MapMetrics.UnitsPerCell - 1);
            int x = doorX, z = doorZ;
            switch (inward)
            {
                case 0: z = (doorZ & cellMask) + 0x1c0; x = SubCellCentre(doorX); break;
                case 1: x = (doorX & cellMask) + 0x1c0; z = SubCellCentre(doorZ); break;
                case 2: z = (doorZ & cellMask) + 0x40; x = SubCellCentre(doorX); break;
                default: x = (doorX & cellMask) + 0x40; z = SubCellCentre(doorZ); break;
            }

            // Then one step per slot along the outline: turn toward the body where it ends, turn away where the margin ends.
            int step = world.Definitions.Source.Economy.Huts.QueueStep;
            ReadOnlySpan<FootprintCell> cells = shape.Cells(quarter);
            int dir = (inward + 3) & 3;
            for (int n = 0; n < slot; n++)
            {
                int side = (dir + 1) & 3;
                if (!Has(cells, x + (StepX[side] * step), z + (StepZ[side] * step), FootprintCellFlags.Body))
                {
                    dir = side;
                }

                if (!Has(cells, x + (StepX[dir] * step), z + (StepZ[dir] * step), FootprintCellFlags.Clear))
                {
                    dir = (dir + 3) & 3;
                }

                x += StepX[dir] * step;
                z += StepZ[dir] * step;
            }

            return metrics.Wrap(centre + WorldOffset.FromUnits(x - half, z - half));
        }

        // The original: ((v >> 6) − 1 | 1) << 6, an odd multiple of 64 (a 128-unit sub-cell's centre).
        private static int SubCellCentre(int v) => (((v >> 6) - 1) | 1) << 6;

        // The quarter (0 +z, 1 +x, 2 −z, 3 −x) nearest to a direction (the original: >> 9 & 3).
        private static int Quarter(int dx, int dz)
        {
            int ax = Math.Abs(dx), az = Math.Abs(dz);
            if (az != ax)
            {
                return az > ax ? (dz >= 0 ? 0 : 2) : (dx >= 0 ? 1 : 3);
            }

            // On a diagonal the original rounds up to the next quarter.
            return dx >= 0 ? (dz >= 0 ? 1 : 2) : (dz < 0 ? 3 : 0);
        }

        // Whether the footprint cell under a point (units from the anchor cell's corner) has the flags.
        private static bool Has(ReadOnlySpan<FootprintCell> cells, int x, int z, FootprintCellFlags flags)
        {
            int cx = x >> MapMetrics.UnitsPerCellShift, cz = z >> MapMetrics.UnitsPerCellShift; // floor: arithmetic shift
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i].Offset.X == cx && cells[i].Offset.Z == cz)
                {
                    return cells[i].Has(flags);
                }
            }

            return false;
        }
    }
}
