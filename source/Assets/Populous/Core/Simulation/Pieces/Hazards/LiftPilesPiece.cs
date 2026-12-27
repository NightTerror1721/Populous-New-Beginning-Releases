using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Hazards;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>lift-piles</c> (the whirlwind's wood piles): the selected wood piles not yet taken go round the effect's spiral for
    /// its turns (19), are thrown at a random heading (192, 230 up) and land where they fall (sinking on water)
    /// (<see cref="WhirlwindCarries"/>, the lift parameters <see cref="LiftParams"/>).
    /// </summary>
    internal sealed class LiftPilesPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("lift-piles", PieceFamily.Action, "Takes the selected wood piles up the effect's spiral and throws them.", 0,
            LiftParams.With(PieceParam.Selector("targets")));

        /// <summary>Takes the selected piles up.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int count = c.Services.Select(c.Arg(0), ref c);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                EntityId thing = c.Services.Selection[i];
                if (thing.Kind == EntityKind.Scenery && (world.Definitions.Scenery(world.Entities.Scenery.Get(thing).Definition).Roles & SceneryRoles.Pile) != 0
                    && !world.Carries.IsCarried(thing))
                {
                    world.Carries.AddThing(thing, c.Effect, LiftParams.Read(ref c, 1), LiftParams.StreamFor(ref c, thing));
                    any = true;
                }
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
