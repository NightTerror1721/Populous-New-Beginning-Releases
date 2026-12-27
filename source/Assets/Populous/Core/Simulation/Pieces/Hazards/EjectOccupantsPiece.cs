using Populous.Core.Identity;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>eject-occupants</c>: puts the people out of the selected buildings, or of the effect's target building with <c>on</c>
    /// = <c>target-entity</c> (an action list run for one building, such as <c>shed-wood</c>'s <c>before</c>). With <c>max</c>
    /// 0, no <c>flee</c> and no <c>damage</c> they all step out at the door (the whirlwind); otherwise up to <c>max</c> (0 =
    /// all) step out, run off with <c>flee</c> (<c>fleeCue</c>) and take <c>damage</c> (the plague: 6, flee, 100;
    /// <see cref="OccupantEjection"/>); <c>unmask</c> takes each ejected spy's disguise off.
    /// </summary>
    internal sealed class EjectOccupantsPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("eject-occupants", PieceFamily.Action, "Puts the people out of buildings.", 0,
            PieceParam.Selector("targets", false), PieceParam.Choice("on", "selected", "target-entity"), PieceParam.Int("max", 0, 0, 10000),
            PieceParam.Bool("flee", false), PieceParam.Cue("fleeCue", false), PieceParam.Int("damage", 0, 0, int.MaxValue),
            PieceParam.Bool("unmask"));

        /// <summary>Empties the buildings.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            if (c.Arg(1) == 1)
            {
                return Eject(world, c.TargetEntity, ref c) ? StepOutcome.Hit : StepOutcome.Continue;
            }

            var buildings = c.Services.Scratch;
            buildings.Clear();
            int count = c.Services.Select(c.Arg(0), ref c);
            for (int i = 0; i < count; i++)
            {
                if (c.Services.Selection[i].Kind == EntityKind.Building)
                {
                    buildings.Add(c.Services.Selection[i]);
                }
            }

            bool any = false;
            for (int i = 0; i < buildings.Count; i++)
            {
                any |= Eject(world, buildings[i], ref c);
            }

            buildings.Clear();
            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }

        private bool Eject(World world, EntityId building, ref PieceContext c)
        {
            if (building.Kind != EntityKind.Building || !world.Entities.Buildings.IsAlive(building))
            {
                return false;
            }

            if (c.Arg(2) == 0 && c.Arg(3) == 0 && c.Arg(5) == 0)
            {
                OccupantEjection.All(world, building);
                return true;
            }

            // The depth's second list: its first holds the selected buildings (actions run from here use the next depth's).
            return OccupantEjection.Some(world, building, c.Arg(2), c.Arg(3) != 0, c.Arg(5), c.Arg(4), c.Arg(6) != 0, c.Services.SecondScratch,
                ref c) > 0;
        }
    }
}
