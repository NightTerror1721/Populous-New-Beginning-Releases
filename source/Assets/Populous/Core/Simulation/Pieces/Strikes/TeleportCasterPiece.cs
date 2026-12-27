using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>teleport-caster</c>: the owner's shaman leaves her building, <c>leaveCount</c> puffs of <c>leaveCue</c> rise from the
    /// cell she leaves, and she appears at the target cell's centre, or at the door of the building on it; then the effect
    /// ends. Only when the ground at the target is at least <c>minAltitude</c> high (the original fires at turn 8 on ground
    /// from 0x334, 9 from 0x268, 10 from 0x19c, 11 from 0xd0, else 12: one step a band, each with its least height).
    /// </summary>
    internal sealed class TeleportCasterPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("teleport-caster", PieceFamily.Action, "Moves the tribe's shaman to the target.", 0,
            PieceParam.Cue("leaveCue", false), PieceParam.Int("leaveCount", 1, 1, 256), PieceParam.Int("minAltitude", 0, 0, 65535));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            if (new TerrainSampler(world.Map).HeightAt(c.Target) < c.Arg(2))
            {
                return StepOutcome.Continue;
            }

            EntityId shaman = world.ShamanLife.ShamanOf(c.Owner);
            if (shaman.IsNone)
            {
                return StepOutcome.Continue;
            }

            ref UnitData unit = ref world.Entities.Units.Get(shaman);
            if (unit.InBuilding)
            {
                HutOccupancy.Leave(world, shaman, world.Tick, world.Events);
            }
            else if (unit.InVehicle)
            {
                world.Crew.Drop(shaman, world.Tick, world.Events); // Teleport takes her out first
            }

            MapMetrics metrics = world.Map.Metrics;
            CellCoord left = metrics.CellOf(world.Entities.Units.Get(shaman).Transform.Position);
            for (int i = 0; i < c.Arg(1); i++)
            {
                // Smoke at random points of the cell she leaves (in the original: 81 puffs, cell origin + 0 … 511 each axis).
                WorldCoord corner = metrics.CellCenter(left);
                c.Services.Cue(c.Effect, c.Arg(0), WorldCoord.FromUnits(corner.UnitsX - (MapMetrics.UnitsPerCell / 2) + c.NextInt(MapMetrics.UnitsPerCell),
                    corner.UnitsZ - (MapMetrics.UnitsPerCell / 2) + c.NextInt(MapMetrics.UnitsPerCell)));
            }

            world.Harm.Disarm(shaman, ref world.Entities.Units.Get(shaman));
            CellCoord cell = metrics.CellOf(c.Target);
            WorldCoord to = metrics.CellCenter(cell);
            if (world.Footprints.TryGetBuilding(cell, out int slot))
            {
                // Onto a building: its entrance.
                BuildingPoints.DoorPoints(world.Entities, world.Entities.Buildings.IdAt(slot), out to, out _);
            }

            int altitude = new TerrainSampler(world.Map).HeightAt(to);
            world.Entities.MoveUnit(shaman, to, altitude, world.Entities.Units.Get(shaman).Transform.Heading, world.Tick);
            return StepOutcome.EndEffect;
        }
    }
}
