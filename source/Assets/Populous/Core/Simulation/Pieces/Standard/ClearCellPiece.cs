using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary><c>clear-cell</c>: removes every unit and piece of scenery of a cell (the original's level effect 52).</summary>
    internal sealed class ClearCellPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("clear-cell", PieceFamily.Action, "Removes the people and scenery of a cell.", 0,
            PieceParam.Choice("at", "target", "self"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            EntityRegistry entities = world.Entities;
            WorldCoord at = c.Arg(0) == 1 ? c.Position : c.Target;
            int cell = entities.Metrics.CellIndex(entities.Metrics.CellOf(at));
            bool any = false;
            for (int slot = entities.UnitIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.UnitIndex.Next(slot))
            {
                any |= entities.RequestDestroy(entities.Units.IdAt(slot));
            }

            for (int slot = entities.SceneryIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.SceneryIndex.Next(slot))
            {
                any |= entities.RequestDestroy(entities.Scenery.IdAt(slot));
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
