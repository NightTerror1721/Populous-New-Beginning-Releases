using System;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>dig-channel</c> (the boathouse's <c>boat-hut-repair</c>): digs the water channel of the finished building standing on
    /// the effect's cell (<see cref="WaterChannel"/>) down to sea level. Each turn every channel point within the reach of a
    /// centre <c>back</c> 768 behind the building's spawn point moves <c>step</c> 8 toward 0 and stops being destroyed land;
    /// the reach starts at <c>reach</c> 768 and grows by <c>grow</c> 64, then 96 more each turn, so the dig sweeps out from the
    /// building to the sea. It ends once the channel has water access or the building is gone or not finished. Another building
    /// within <c>sides</c> 3 points beside the channel's start on either hand (the first found on each) whose door then stands
    /// off land is doomed with its damage meter at its limit less <c>doomMargin</c> 128. [P] The original refreshes the ground
    /// per point only when no such building stands by (so a neighbour does not settle); ours refreshes every changed point. No
    /// state (the reach comes from the effect's age). No allocation.
    /// </summary>
    internal sealed class DigChannelPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("dig-channel", PieceFamily.Action,
            "Digs the water channel of the building on the effect's cell down to sea level, in a growing sweep.", 0,
            PieceParam.Int("reach", 768, 0, 65536), PieceParam.Int("grow", 64, 0, 65536), PieceParam.Int("growMore", 96, 0, 65536),
            PieceParam.Int("back", 768, -65536, 65536), PieceParam.Int("length", 6, 1, 64), PieceParam.Int("step", 8, 1, 4096),
            PieceParam.Int("sides", 3, 0, 64), PieceParam.Int("doomMargin", 128, 0, 100000));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            MapMetrics metrics = world.Map.Metrics;
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            if (!world.Footprints.TryGetBuilding(metrics.CellOf(c.Target), out int slot) || !buildings.IsAliveSlot(slot)
                || buildings.AtSlot(slot).Phase != BuildingPhase.Active || buildings.IsDestroyRequested(buildings.IdAt(slot)))
            {
                return StepOutcome.EndEffect;
            }

            ref BuildingData building = ref buildings.AtSlot(slot);
            int length = c.Arg(4);
            long age = Math.Max(0, c.Age);
            long reach = c.Arg(0) + (c.Arg(1) * age) + (c.Arg(2) * (age * (age - 1) / 2));
            long reachSquared = reach * reach;

            // The centre, in the points' frame: the original's building stands on its anchor's corner, ours on its centre.
            WorldCoord spawn = BuildingPoints.Spawn(world.Definitions, metrics, in building);
            int back = c.Arg(3);
            long cx = spawn.UnitsX - (MapMetrics.UnitsPerCell / 2) - (((long)building.Transform.Heading.Sin().Raw * back) >> 16);
            long cz = spawn.UnitsZ - (MapMetrics.UnitsPerCell / 2) - (((long)building.Transform.Heading.Cos().Raw * back) >> 16);

            BuildingStats stats = world.Definitions.Building(building.Definition);
            int quarter = FootprintStats.QuarterOf(building.Transform.Heading);
            ReadOnlySpan<FootprintCell> cells = stats.Footprint.Cells(quarter);
            CellCoord anchor = metrics.CellOf(building.Transform.Position);
            HeightLayer heights = world.Map.Heights;
            ScorchedLand scorched = world.ScorchedLand;
            int span = metrics.CellsPerSide * MapMetrics.UnitsPerCell;

            // Neighbours beside the channel's start (the first found on each hand, the scan stops once one is found).
            int nextHand = -1;
            int otherHand = -1;
            for (int i = 0; i < cells.Length && nextHand < 0 && otherHand < 0; i++)
            {
                if (!cells[i].Has(FootprintCellFlags.SeaLevel))
                {
                    continue;
                }

                var start = new CellCoord(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z);
                for (int s = 1; s <= c.Arg(6) && nextHand < 0 && otherHand < 0; s++)
                {
                    nextHand = Other(world, WaterChannel.Beside(start, quarter, s, false), slot);
                    otherHand = Other(world, WaterChannel.Beside(start, quarter, s, true), slot);
                }
            }

            for (int i = 0; i < cells.Length; i++)
            {
                if (!cells[i].Has(FootprintCellFlags.SeaLevel))
                {
                    continue;
                }

                var start = new CellCoord(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z);
                for (int along = 0; along < length; along++)
                {
                    for (int lane = 0; lane < WaterChannel.Lanes; lane++)
                    {
                        CellCoord p = WaterChannel.Point(start, quarter, along, lane);
                        p = metrics.WrapCell(p.X, p.Z);
                        long dx = Near(((long)p.X * MapMetrics.UnitsPerCell) - cx, span);
                        long dz = Near(((long)p.Z * MapMetrics.UnitsPerCell) - cz, span);
                        if ((dx * dx) + (dz * dz) > reachSquared)
                        {
                            continue;
                        }

                        scorched.Clear(p);
                        int height = heights[p.X, p.Z];
                        if (height != 0)
                        {
                            int move = Math.Min(c.Arg(5), Math.Abs(height));
                            heights.Set(p.X, p.Z, height > 0 ? height - move : height + move);
                        }
                    }
                }
            }

            if (!WaterChannel.HasAccess(world, in buildings.AtSlot(slot), length))
            {
                return StepOutcome.Continue;
            }

            Doom(world, nextHand, c.Arg(7));
            Doom(world, otherHand, c.Arg(7));
            return StepOutcome.EndEffect;
        }

        // The slot of a building other than `self` on the point's cell, or −1.
        private static int Other(World world, CellCoord cell, int self)
        {
            MapMetrics metrics = world.Map.Metrics;
            return world.Footprints.TryGetBuilding(metrics.WrapCell(cell.X, cell.Z), out int slot) && slot != self
                && world.Entities.Buildings.IsAliveSlot(slot) ? slot : -1;
        }

        // A neighbour whose door stands off land falls apart (meter at its limit less the margin).
        private static void Doom(World world, int slot, int margin)
        {
            if (slot < 0 || !world.Entities.Buildings.IsAliveSlot(slot))
            {
                return;
            }

            ref BuildingData other = ref world.Entities.Buildings.AtSlot(slot);
            WorldCoord door = BuildingPoints.Door(world.Definitions, world.Map.Metrics, in other);
            if (ShoreShapes.ClassOf(world.Map.Cells[world.Map.Metrics.CellOf(door)].Shore) == TerrainClass.Land)
            {
                return;
            }

            other.Doomed = true;
            other.DamageMeter = Math.Max(0, world.Definitions.Building(other.Definition).Definition.DamageLimit - margin);
        }

        // The shortest signed distance across the map's wrap.
        private static long Near(long d, int span)
        {
            d %= span;
            if (d > span / 2)
            {
                d -= span;
            }
            else if (d < -span / 2)
            {
                d += span;
            }

            return d;
        }
    }
}
