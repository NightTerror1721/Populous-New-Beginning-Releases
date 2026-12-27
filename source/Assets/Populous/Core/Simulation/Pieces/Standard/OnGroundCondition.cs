using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary>
    /// <c>on-ground</c>: met while the effect is lower than the land under it plus <c>margin</c> (which the meteor's init sets
    /// to 2).
    /// </summary>
    internal sealed class OnGroundCondition : IConditionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("on-ground", PieceFamily.Condition, "The effect reached the land.", 0,
            PieceParam.Int("margin", 2, -4096, 4096));

        /// <inheritdoc />
        public void Evaluate(ref ConditionContext c)
        {
            c.Met = c.Altitude < new TerrainSampler(c.Services.World.Map).HeightAt(c.Position) + c.Arg(0);
            c.MetTribe = c.Owner;
        }
    }
}
