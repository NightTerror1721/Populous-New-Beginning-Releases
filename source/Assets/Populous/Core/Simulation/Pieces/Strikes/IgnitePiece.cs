using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Effects;
using Populous.Simulation.Fire;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>ignite</c>: the selected trees burn for <c>turns</c> turns (with the <c>look</c> effect) and buildings catch fire
    /// with their own fire sceneries (<see cref="Ignition"/>: <c>look</c> is not used for them); the selected people are set on
    /// fire for the owner (a ghost vanishes), dying <c>death</c> if they burn out of life; when nothing caught, the
    /// <c>orElse</c> effect (a fire on the ground) starts at the target.
    /// </summary>
    internal sealed class IgnitePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("ignite", PieceFamily.Action, "Sets the selected people, trees and buildings on fire.", 0,
            PieceParam.Selector("targets"), PieceParam.Int("turns", 32, 1, 100000), PieceParam.Effect("look", false), PieceParam.Effect("orElse", false),
            PieceParam.Definition("death", "deaths", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            int count = c.Services.Select(c.Arg(0), ref c);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                EntityId thing = c.Services.Selection[i];
                if (thing.Kind == EntityKind.Unit)
                {
                    any |= BurningActivity.Begin(c.Services.World, thing, c.Owner, c.Arg(4));
                }
                else if (thing.Kind == EntityKind.Building
                    || (thing.Kind == EntityKind.Scenery
                        && (c.Services.World.Definitions.Scenery(c.Services.World.Entities.Scenery.Get(thing).Definition).Roles & SceneryRoles.Tree) != 0))
                {
                    any |= c.Services.World.Ignition.Ignite(thing, c.Arg(1), c.Arg(2), c.Owner);
                }
            }

            if (!any && c.Arg(3) >= 0)
            {
                // Nothing caught: a fire on the ground instead (24 turns).
                var spawn = new EffectSpawn { Owner = c.Owner, Target = c.Target, Origin = c.Origin, Source = c.Effect, Beneficiary = c.Beneficiary };
                any = !c.Services.Spawner.Spawn(c.Arg(3), in spawn).IsNone;
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
