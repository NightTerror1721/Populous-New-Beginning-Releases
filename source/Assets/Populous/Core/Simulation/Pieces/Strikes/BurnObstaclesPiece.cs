using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Fire;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>burn-obstacles</c> (BURN_CELL_OBSTACLES 5; the lightning's trees): every burnable scenery selected (trees, plants)
    /// goes up in flames: it burns for <c>turns</c> turns, a tree or pile losing 4 wood points a turn and shrinking with them
    /// (a tree leaving a dormant tree), and a fire scenery burns at its foot for <c>turns</c> turns, at <c>size</c> (1/16 of
    /// the fire object: 0x20, twice a lightning ground fire's), growing, smoking and shrinking (<see cref="Ignition.Kindle"/>),
    /// with the <c>look</c> effect (its light). When nothing burns the <c>orElse</c> effect starts at the target.
    /// </summary>
    internal sealed class BurnObstaclesPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("burn-obstacles", PieceFamily.Action, "Burns the selected trees, plants and wood piles to fires.", 0,
            PieceParam.Selector("targets"), PieceParam.Definition("fire", "scenery"), PieceParam.Int("turns", 76, 1, 100000),
            PieceParam.Effect("look", false), PieceParam.Effect("orElse", false), PieceParam.Int("size", 0x20, 1, 0x1000));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int count = c.Services.Select(c.Arg(0), ref c);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                EntityId thing = c.Services.Selection[i];
                if (thing.Kind != EntityKind.Scenery || !world.Entities.Scenery.IsAlive(thing) || world.Ignition.IsBurning(thing)
                    || (world.Definitions.Scenery(world.Entities.Scenery.Get(thing).Definition).Roles & SceneryRoles.Burnable) == 0)
                {
                    continue;
                }

                WorldCoord at = world.Entities.Scenery.Get(thing).Transform.Position;
                // State 5 (flag 4): it burns for `turns`, a tree or pile shrinking with its wood (Ignition), then goes; its
                // fire is lit at its foot.
                world.Ignition.Ignite(thing, c.Arg(2), -1, c.Owner);
                if (world.Ignition.LightFire(at, c.Arg(1), c.Arg(2), c.Arg(5), true, true, out _))
                {
                    any = true;
                    if (c.Arg(3) >= 0)
                    {
                        c.Services.Spawner.Spawn(c.Arg(3), new EffectSpawn { Owner = c.Owner, Target = at, Origin = c.Origin, Source = c.Effect });
                    }
                }
            }

            if (!any && c.Arg(4) >= 0)
            {
                var spawn = new EffectSpawn { Owner = c.Owner, Target = c.Target, Origin = c.Origin, Source = c.Effect, Beneficiary = c.Beneficiary };
                any = !c.Services.Spawner.Spawn(c.Arg(4), in spawn).IsNone;
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
