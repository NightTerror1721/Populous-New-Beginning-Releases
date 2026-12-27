using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>tree-damage</c> (the whirlwind): each selected tree, with a chance of <c>chance</c> in <c>outOf</c>: when it holds at
    /// least <c>amount</c> wood a <c>branch</c> (owned by nobody) flies off and is taken by the whirlwind's spiral; then it
    /// loses <c>amount</c>: under a unit left it goes, leaving its dormant tree to grow back. The branch rides the effect's
    /// spiral by the lift parameters (<see cref="LiftParams"/>).
    /// </summary>
    internal sealed class TreeDamagePiece : IActionPiece
    {
        private const int Lift = 5;

        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("tree-damage", PieceFamily.Action, "The selected trees lose wood.", 0,
            LiftParams.With(PieceParam.Selector("targets"), PieceParam.Int("amount", 100, 0, int.MaxValue), PieceParam.Effect("branch", false),
            PieceParam.Int("chance", 4, 0, 100000), PieceParam.Int("outOf", 8, 1, 100000)));

        /// <summary>Takes wood off the selected trees.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            List<EntityId> trees = c.Services.Scratch;
            trees.Clear();
            int count = c.Services.Select(c.Arg(0), ref c);
            for (int i = 0; i < count; i++)
            {
                EntityId thing = c.Services.Selection[i];
                if (thing.Kind == EntityKind.Scenery && (world.Definitions.Scenery(world.Entities.Scenery.Get(thing).Definition).Roles & SceneryRoles.Tree) != 0)
                {
                    trees.Add(thing);
                }
            }

            int units = Math.Max(1, c.Arg(1) / Math.Max(1, world.Definitions.Source.Behaviour.Wood.PointsPerUnit));
            bool any = false;
            foreach (EntityId tree in trees)
            {
                if (c.NextInt(c.Arg(4)) >= c.Arg(3) || !world.Entities.Scenery.IsAlive(tree) || world.Entities.Scenery.IsDestroyRequested(tree))
                {
                    continue;
                }

                ref SceneryData item = ref world.Entities.Scenery.Get(tree);
                WorldCoord at = item.Transform.Position;
                if (c.Arg(2) >= 0 && item.Wood >= units)
                {
                    EntityId branch = c.Services.Spawner.Spawn(c.Arg(2), new EffectSpawn { Owner = TribeId.Neutral, Target = at, Origin = c.Position, Source = c.Effect });
                    if (!branch.IsNone)
                    {
                        world.Carries.AddThing(branch, c.Effect, LiftParams.Read(ref c, Lift), LiftParams.StreamFor(ref c, branch));
                    }

                    item = ref world.Entities.Scenery.Get(tree);
                }

                item.Wood = Math.Max(0, item.Wood - units);
                if (item.Wood <= 0)
                {
                    Wood.Remove(world, tree, SceneryRemoval.Depleted, world.Tick, world.Events);
                }

                any = true;
            }

            trees.Clear();
            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
