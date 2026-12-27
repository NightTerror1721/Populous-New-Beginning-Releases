using System;
using Populous.AI.MapAnalysis;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;

namespace Populous.AI.Operations
{
    // Door lanes: the rules only ask the door cell to be standable, and the door looked at the base centre, so the next ring's
    // buildings closed the doors of the last one (a quarter of all buildings had another body 1-1.5 cells in front of the
    // door). With doorLane = n: the n cells straight past the door cell of every own building and plan being placed are kept
    // free of new bodies, and a new building takes a quarter whose own lane is free walkable land when it has one (then the one
    // looking most towards the centre). Marked once per think: one stamp per map cell, no allocation after the first think.
    public sealed partial class ConstructionModule
    {
        private int[] _lane;
        private int _laneStamp;
        private int _laneCells;
        private long _narrowSince = -1; // first think a narrow spot was refused for want of growth (NarrowWaitTicks)

        /// <summary>Longest a building waits for the base to grow instead of taking a narrow passage (60 s).</summary>
        public const int NarrowWaitTicks = 2880;

        // Marks the lanes of every own building (any phase but collapsing) and Build task still placing.
        private void MarkLanes(in AiContext context)
        {
            _laneCells = context.Parameters.Get(_ai.OperationsParameters.DoorLane);
            if (_laneCells <= 0)
            {
                return;
            }

            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            if (_lane == null || _lane.Length != metrics.CellCount)
            {
                _lane = new int[metrics.CellCount];
                _laneStamp = 0;
            }

            if (++_laneStamp == int.MaxValue)
            {
                Array.Clear(_lane, 0, _lane.Length);
                _laneStamp = 1;
            }

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                if (building.Owner == context.Tribe && building.Phase != BuildingPhase.Collapsing)
                {
                    MarkLane(view, building.Definition.Value, metrics.CellOf(building.Transform.Position), FootprintStats.QuarterOf(building.Transform.Heading));
                }
            }

            Tasks.AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (Mine(tasks, slot, Tasks.AiTaskKind.Build) && tasks.At(slot).Phase == BuildTaskHandler.Placing)
                {
                    MarkLane(view, tasks.At(slot).DefinitionId, tasks.At(slot).TargetCell, tasks.At(slot).Quarter);
                }
            }
        }

        private void MarkLane(IWorldView view, int building, CellCoord anchor, int quarter)
        {
            if (_laneCells <= 0 || _lane == null || building < 0 || building >= view.Definitions.BuildingCount)
            {
                return;
            }

            MapMetrics metrics = view.Map.Metrics;
            LaneStart(view, building, anchor, quarter, out CellCoord door, out int sx, out int sz);
            for (int k = 1; k <= _laneCells; k++)
            {
                _lane[metrics.CellIndex(new CellCoord(door.X + (k * sx), door.Z + (k * sz)))] = _laneStamp;
            }
        }

        // The door cell and the unit step straight out of it (the entrance's main axis).
        private static void LaneStart(IWorldView view, int building, CellCoord anchor, int quarter, out CellCoord door, out int sx, out int sz)
        {
            MapMetrics metrics = view.Map.Metrics;
            // The door people use: the look's footprint (huts have several looks, DoorQueue.SlotPoint), chosen by the anchor.
            BuildingStats stats = view.Definitions.Building(DefinitionIndex.FromInt(building));
            WorldOffset entrance = stats.LookFootprint(BuildingLookChoice.At(anchor.X, anchor.Z, stats.Definition.LookFootprints.Count)).Entrance(quarter);
            door = metrics.CellOf(metrics.Wrap(metrics.CellCenter(anchor) + entrance));
            sx = 0;
            sz = 0;
            if (Math.Abs(entrance.RawX) >= Math.Abs(entrance.RawZ))
            {
                sx = Math.Sign(entrance.RawX);
            }
            else
            {
                sz = Math.Sign(entrance.RawZ);
            }
        }

        // True when a body cell of `building` at (anchor, quarter) lies on a marked lane.
        private bool CoversLane(IWorldView view, int building, CellCoord anchor, int quarter)
        {
            if (_laneCells <= 0 || _lane == null)
            {
                return false;
            }

            MapMetrics metrics = view.Map.Metrics;
            ReadOnlySpan<FootprintCell> cells = view.Definitions.Building(DefinitionIndex.FromInt(building)).Footprint.Cells(quarter);
            for (int i = 0; i < cells.Length; i++)
            {
                if ((cells[i].Flags & FootprintCellFlags.Body) != 0
                    && _lane[metrics.CellIndex(new CellCoord(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z))] == _laneStamp)
                {
                    return true;
                }
            }

            return false;
        }

        // True when the lane cells past the door of `building` at (anchor, quarter) are walkable land with no building on them.
        private bool LaneIsFree(IWorldView view, NavGrid land, int building, CellCoord anchor, int quarter)
        {
            if (_laneCells <= 0 || land == null)
            {
                return true;
            }

            MapMetrics metrics = view.Map.Metrics;
            LaneStart(view, building, anchor, quarter, out CellCoord door, out int sx, out int sz);
            for (int k = 1; k <= _laneCells; k++)
            {
                CellCoord cell = metrics.WrapCell(door.X + (k * sx), door.Z + (k * sz));
                if (view.Footprints[cell].Building != 0 || !land.IsUsable(land.Metrics.NodeOf(metrics.CellCenter(cell))))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
