using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Spatial;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>spawn-units</c>: creates units around the target with a status (the ghost army): the unit is the highest-ranked own
    /// person in the 3 × 3 cells (else <c>unit</c>), the count by that rank (brave / specialist / shaman); at most <c>cap</c> per
    /// tribe with that status, the farthest ones going first.
    /// </summary>
    internal sealed class SpawnUnitsPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("spawn-units", PieceFamily.Action, "Creates units around the target.", 0,
            PieceParam.Choice("rule", "unit", "copy-highest-rank"), PieceParam.Definition("unit", "units"), PieceParam.Int("braves", 6, 0, 100),
            PieceParam.Int("specialists", 3, 0, 100), PieceParam.Int("shamans", 1, 0, 100), PieceParam.Definition("status", "statuses", false),
            PieceParam.Int("cap", 60, 0, 10000), PieceParam.Int("spread", 256, 0, 8192));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            DefinitionIndex unit = DefinitionIndex.FromInt(c.Arg(1));
            int count = c.Arg(2);
            if (c.Arg(0) == 1 && TryHighestRank(world, c.Target, c.Owner, out DefinitionIndex copied, out int rank))
            {
                unit = copied;
                count = rank == 3 ? c.Arg(4) : rank == 2 ? c.Arg(3) : c.Arg(2);
            }

            int spawned = 0;
            var ground = new TerrainSampler(world.Map);
            for (int i = 0; i < count; i++)
            {
                WorldCoord at = world.Map.Metrics.Wrap(WorldCoord.FromUnits(c.Target.UnitsX + c.NextRange(-c.Arg(7), c.Arg(7)),
                    c.Target.UnitsZ + c.NextRange(-c.Arg(7), c.Arg(7))));
                if (!world.Entities.TryCreateUnit(unit, c.Owner, at, Angle.FromSteps(c.NextInt(2048)), ground.HeightAt(at), world.Tick, out EntityId id))
                {
                    break;
                }

                if (c.Arg(5) >= 0)
                {
                    world.Statuses.Apply(id, c.Arg(5), c.Owner);
                }

                spawned++;
            }

            if (c.Arg(5) >= 0 && c.Arg(6) > 0)
            {
                Cap(world, c.Owner, c.Arg(5), c.Arg(6), c.Target);
            }

            world.Tribes.Recount(world.Entities);
            return spawned > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }

        // The highest-ranked own person in the 3 × 3 cells around the point: shaman 3, specialists 2, braves 1.
        private static bool TryHighestRank(World world, WorldCoord at, TribeId tribe, out DefinitionIndex definition, out int rank)
        {
            definition = default;
            rank = 0;
            MapMetrics metrics = world.Map.Metrics;
            CellCoord centre = metrics.CellOf(at);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cell = metrics.CellIndex(new CellCoord(centre.X + dx, centre.Z + dz));
                    for (int slot = world.Entities.UnitIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = world.Entities.UnitIndex.Next(slot))
                    {
                        ref UnitData unit = ref world.Entities.Units.AtSlot(slot);
                        if (unit.Owner != tribe || unit.Statuses.Has(StatusModifierKind.Ghost))
                        {
                            continue;
                        }

                        UnitRole role = world.Definitions.Unit(unit.Definition).Role;
                        int r = role == UnitRole.Shaman ? 3 : role == UnitRole.Brave ? 1 : role <= UnitRole.Firewarrior ? 2 : 0;
                        if (r > rank)
                        {
                            rank = r;
                            definition = unit.Definition;
                        }
                    }
                }
            }

            return rank > 0;
        }

        // Over the cap: the units with the status farthest from the point go, braves first, then shamans, then the rest.
        private static void Cap(World world, TribeId tribe, int status, int cap, WorldCoord at)
        {
            var units = world.Entities.Units;
            int have = 0;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (units.IsAliveSlot(slot) && units.AtSlot(slot).Owner == tribe && StatusService.HasStatus(in units.AtSlot(slot), status)
                    && !units.IsDestroyRequested(units.IdAt(slot)))
                {
                    have++;
                }
            }

            while (have > cap)
            {
                int best = -1;
                long bestKey = -1;
                for (int slot = 0; slot < units.HighWater; slot++)
                {
                    if (!units.IsAliveSlot(slot) || units.IsDestroyRequested(units.IdAt(slot)) || units.AtSlot(slot).Owner != tribe
                        || !StatusService.HasStatus(in units.AtSlot(slot), status))
                    {
                        continue;
                    }

                    UnitRole role = world.Definitions.Unit(units.AtSlot(slot).Definition).Role;
                    long order = role == UnitRole.Brave ? 2L << 58 : role == UnitRole.Shaman ? 1L << 58 : 0;
                    long key = order + world.Map.Metrics.DistanceSquaredRaw(at, units.AtSlot(slot).Transform.Position);
                    if (key > bestKey)
                    {
                        bestKey = key;
                        best = slot;
                    }
                }

                if (best < 0)
                {
                    return;
                }

                // A ghost is unmade with 0x22 and its flash.
                Units.PersonSoundCues.EmitGhostDeath(world, units.IdAt(best));
                world.Entities.RequestDestroy(units.IdAt(best));
                have--;
            }
        }
    }
}
