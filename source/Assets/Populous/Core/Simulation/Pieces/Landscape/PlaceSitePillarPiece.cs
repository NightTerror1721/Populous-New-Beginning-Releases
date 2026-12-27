using Populous.Core.Spatial;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>place-site-pillar</c> (where a moving shaman's shot lands): the owner's pillar of <c>slot</c> goes at once with
    /// <c>cue</c> (effect 9 <c>sphere-explode-1</c>) where it stood, and a new one rises round the owner's site with <c>cue</c>
    /// at the target. Nothing without a site. No allocation.
    /// </summary>
    internal sealed class PlaceSitePillarPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("place-site-pillar", PieceFamily.Action,
            "Replaces a pillar of the owner's reincarnation site by a new one rising.", 0,
            PieceParam.Int("slot", 0, 0, 63), PieceParam.Cue("cue", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            if (c.Owner.IsNeutral || !world.Sites[c.Owner].Active)
            {
                return StepOutcome.Continue;
            }

            bool raised = world.Sites.Pillars.Replace(c.Owner, c.Arg(0), world.Sites[c.Owner].Centre, out bool removed, out WorldCoord removedAt);
            if (raised)
            {
                c.Services.Cue(c.Effect, c.Arg(1), c.Target);
            }

            if (removed)
            {
                c.Services.Cue(c.Effect, c.Arg(1), removedAt);
            }

            return raised || removed ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
