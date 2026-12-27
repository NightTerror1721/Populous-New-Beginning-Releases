using System;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Flattening a site: a level point's target is the plan's height (the ground at the anchor when placed), a sea-level
    /// point's is 0 (the builders dig a boathouse's slipway down to the sea). A flattener picks a random point off by more than
    /// 1 (match RNG), and each hit moves it at most <c>flattenStep</c>. On completion every point is set to its target and the
    /// sea-level points one step lower. Heights change only through <see cref="HeightLayer.Set"/>. No allocation.
    /// </summary>
    public static class SiteLevelling
    {
        /// <summary>The target of a level point with <paramref name="flags"/>.</summary>
        public static int TargetOf(in BuildingData building, FootprintCellFlags flags) =>
            (flags & FootprintCellFlags.SeaLevel) != 0 ? 0 : building.TargetHeight;

        /// <summary>True when the point at <paramref name="point"/> is off <paramref name="target"/> by more than 1.</summary>
        public static bool IsOff(World world, CellCoord point, int target) => Math.Abs(world.Map.Heights[point.X, point.Z] - target) > 1;

        /// <summary>A random level point of the building in <paramref name="slot"/> that is still off; false when none is.</summary>
        public static bool TryPick(World world, int slot, out CellCoord point, out int target)
        {
            ref BuildingData building = ref world.Entities.Buildings.AtSlot(slot);
            ReadOnlySpan<FootprintCell> cells = CellsOf(world, building, out CellCoord anchor);
            int off = CountOff(world, building, cells, anchor);
            point = default;
            target = 0;
            if (off == 0)
            {
                return false;
            }

            int pick = world.Rng.NextInt(off);
            for (int i = 0; i < cells.Length; i++)
            {
                if (!IsLevelPoint(cells[i].Flags))
                {
                    continue;
                }

                var at = new CellCoord(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z);
                int t = TargetOf(building, cells[i].Flags);
                if (IsOff(world, at, t) && pick-- == 0)
                {
                    point = world.Map.Metrics.WrapCell(at.X, at.Z);
                    target = t;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Moves the point toward <paramref name="target"/> by at most <paramref name="step"/>; true when it got there (within 1).</summary>
        public static bool Step(World world, CellCoord point, int target, int step)
        {
            HeightLayer heights = world.Map.Heights;
            int height = heights[point.X, point.Z];
            int delta = target - height;
            int move = Math.Min(Math.Max(1, step), Math.Abs(delta));
            heights.Set(point.X, point.Z, height + (delta < 0 ? -move : move));
            return !IsOff(world, point, target);
        }

        /// <summary>
        /// Completion: every level point set to its target, the sea-level points one <c>flattenStep</c> lower (the slope
        /// meets the sea).
        /// </summary>
        public static void Snap(World world, int slot)
        {
            ref BuildingData building = ref world.Entities.Buildings.AtSlot(slot);
            ReadOnlySpan<FootprintCell> cells = CellsOf(world, building, out CellCoord anchor);
            int step = world.Definitions.Building(building.Definition).Definition.FlattenStep;
            for (int i = 0; i < cells.Length; i++)
            {
                FootprintCellFlags flags = cells[i].Flags;
                if (!IsLevelPoint(flags))
                {
                    continue;
                }

                int target = TargetOf(building, flags) - ((flags & FootprintCellFlags.SeaLevel) != 0 ? step : 0);
                world.Map.Heights.Set(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z, target);
            }
        }

        /// <summary>Level points of the building still off their target.</summary>
        public static int CountOff(World world, int slot)
        {
            ref BuildingData building = ref world.Entities.Buildings.AtSlot(slot);
            ReadOnlySpan<FootprintCell> cells = CellsOf(world, building, out CellCoord anchor);
            return CountOff(world, building, cells, anchor);
        }

        private static int CountOff(World world, in BuildingData building, ReadOnlySpan<FootprintCell> cells, CellCoord anchor)
        {
            int off = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (IsLevelPoint(cells[i].Flags)
                    && IsOff(world, new CellCoord(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z), TargetOf(building, cells[i].Flags)))
                {
                    off++;
                }
            }

            return off;
        }

        private static bool IsLevelPoint(FootprintCellFlags flags) => (flags & (FootprintCellFlags.Level | FootprintCellFlags.SeaLevel)) != 0;

        private static ReadOnlySpan<FootprintCell> CellsOf(World world, in BuildingData building, out CellCoord anchor)
        {
            anchor = world.Map.Metrics.CellOf(building.Transform.Position);
            return world.Definitions.Building(building.Definition).Footprint.Cells(FootprintStats.QuarterOf(building.Transform.Heading));
        }
    }
}
