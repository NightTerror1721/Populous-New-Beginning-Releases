using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>destroy-buildings</c>: the selected buildings collapse as an explosion (the volcano); their occupants come out when
    /// they fall, not before.
    /// </summary>
    internal sealed class DestroyBuildingsPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("destroy-buildings", PieceFamily.Action, "The selected buildings collapse.", 0,
            PieceParam.Selector("targets"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int count = c.Services.Select(c.Arg(0), ref c);
            List<EntityId> buildings = c.Services.Scratch; // copied: ejecting and collapsing may select again
            buildings.Clear();
            for (int i = 0; i < count; i++)
            {
                if (c.Services.Selection[i].Kind == EntityKind.Building)
                {
                    buildings.Add(c.Services.Selection[i]);
                }
            }

            int found = buildings.Count;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingDamage.HarmedBy(world, buildings[i], c.Owner);
                BuildingDamage.StartCollapse(world, buildings[i], CollapseCause.Explode); // the occupants come out when it falls (Destroy)
            }

            buildings.Clear();
            return found > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
