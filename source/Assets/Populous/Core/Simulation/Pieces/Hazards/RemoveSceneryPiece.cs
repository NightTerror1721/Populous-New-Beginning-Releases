using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary><c>remove-scenery</c>: removes the selected scenery of a kind (plants, wood piles, trees or any but worship sites).</summary>
    internal sealed class RemoveSceneryPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("remove-scenery", PieceFamily.Action, "Removes the selected scenery.", 0,
            PieceParam.Selector("targets"), PieceParam.Choice("what", "plants", "piles", "trees", "any"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int count = c.Services.Select(c.Arg(0), ref c);
            List<EntityId> removed = c.Services.Scratch;
            removed.Clear();
            for (int i = 0; i < count; i++)
            {
                EntityId thing = c.Services.Selection[i];
                if (thing.Kind == EntityKind.Scenery && Fits(world.Definitions.Scenery(world.Entities.Scenery.Get(thing).Definition).Roles, c.Arg(1)))
                {
                    removed.Add(thing);
                }
            }

            foreach (EntityId thing in removed)
            {
                Wood.Remove(world, thing, SceneryRemoval.Destroyed, world.Tick, world.Events);
            }

            bool any = removed.Count > 0;
            removed.Clear();
            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }

        private static bool Fits(SceneryRoles roles, int what) => what switch
        {
            0 => (roles & SceneryRoles.Edible) != 0 && (roles & SceneryRoles.Tree) == 0,
            1 => (roles & SceneryRoles.Pile) != 0,
            2 => (roles & SceneryRoles.Tree) != 0,
            _ => (roles & SceneryRoles.WorshipSite) == 0,
        };
    }
}
