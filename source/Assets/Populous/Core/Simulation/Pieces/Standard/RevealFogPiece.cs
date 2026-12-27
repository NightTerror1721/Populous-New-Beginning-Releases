using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Visibility;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary>
    /// <c>reveal-fog</c>: clears the fog of war on a disc (plan F13.12). The original's Reveal Fog Area: radius 5 cells
    /// (<c>radiusCells</c> −1 = <c>economy.visibility.revealAreaCells</c>), for every tribe, seen for good. <c>for: owner</c>
    /// limits it to the effect's tribe (and its sight partners, who share it); <c>mode: explore</c> only explores (black fog)
    /// without keeping it in sight.
    /// </summary>
    internal sealed class RevealFogPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("reveal-fog", PieceFamily.Action, "Clears the fog of war on a disc.", 0,
            PieceParam.Int("radiusCells", -1, -1, VisibilityRulesLimit), PieceParam.Choice("at", "target", "self"),
            PieceParam.Choice("for", "all", "owner"), PieceParam.Choice("mode", "forever", "explore"));

        private const int VisibilityRulesLimit = Populous.Data.Definitions.VisibilityRules.RadiusLimit;

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            VisibilityLayer layer = world.Visibility;
            if (!layer.Enabled)
            {
                return StepOutcome.Continue;
            }

            WorldCoord at = c.Arg(1) == 1 ? c.Position : c.Target;
            byte tribes = c.Arg(2) == 0 ? byte.MaxValue : c.Owner.IsNeutral ? (byte)0 : (byte)(1 << c.Owner.Index);
            if (tribes == 0)
            {
                return StepOutcome.Continue;
            }

            int radius = c.Arg(0) < 0 ? world.Definitions.Source.Economy.Visibility.RevealAreaCells : c.Arg(0);
            layer.Reveal(tribes, world.Map.Metrics.CellOf(at), radius, forever: c.Arg(3) == 0);
            return StepOutcome.Hit;
        }
    }
}
