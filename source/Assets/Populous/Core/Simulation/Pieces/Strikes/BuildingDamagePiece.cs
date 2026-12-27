using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Buildings;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>building-damage</c>: damage points to the selected buildings, each time they are selected (selector <c>perCell</c>).
    /// With <c>centreTwice</c> the target's cell counts twice, as the original's ring walk does (see <see cref="PushPiece"/>).
    /// </summary>
    internal sealed class BuildingDamagePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("building-damage", PieceFamily.Action, "Damages the selected buildings.", 0,
            PieceParam.Selector("targets"), PieceParam.Int("amount", 0, 0, int.MaxValue, true), PieceParam.Bool("centreTwice", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            int count = c.Services.Select(c.Arg(0), ref c);
            World world = c.Services.World;
            int amount = c.Arg(1);
            bool centreTwice = c.Arg(2) != 0;
            CellCoord centre = world.Map.Metrics.CellOf(c.Target);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                EntityId building = c.Services.Selection[i];
                if (building.Kind != EntityKind.Building)
                {
                    continue;
                }

                BuildingDamage.HarmedBy(world, building, c.Owner);
                BuildingDamage.Apply(world, building, amount);
                any = true;

                // The centre's second visit, once a building: the selection may hold it several times.
                if (centreTwice && !HeldBefore(ref c, i, building) && world.Entities.Buildings.IsAlive(building))
                {
                    if (world.Footprints.TryGetBuilding(centre, out int slot) && world.Entities.Buildings.IdAt(slot) == building)
                    {
                        BuildingDamage.Apply(world, building, amount);
                    }

                    if (world.Map.Metrics.CellOf(world.Entities.Buildings.Get(building).Transform.Position) == centre)
                    {
                        BuildingDamage.Apply(world, building, amount);
                    }
                }
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }

        private static bool HeldBefore(ref PieceContext c, int index, EntityId building)
        {
            for (int i = 0; i < index; i++)
            {
                if (c.Services.Selection[i] == building)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
