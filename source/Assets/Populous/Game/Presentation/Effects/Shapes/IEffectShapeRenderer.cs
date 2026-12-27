using Populous.Simulation;

namespace Populous.Presentation.Effects.Shapes
{
    /// <summary>
    /// Steps and draws one kind of <see cref="EffectShape"/> (column, bolt, swarm, cell decor). The shapes themselves stay in one
    /// list in cue order (<see cref="EffectShapes"/>), so the view's rolls are drawn in the same order whatever their kinds.
    /// </summary>
    internal interface IEffectShapeRenderer
    {
        /// <summary>Rebuilds the shape's points for a new game turn (after its place was taken).</summary>
        void Step(IWorldView world, EffectShape shape);

        /// <summary>Draws the shape this frame, its points slid by (<paramref name="dx"/>, <paramref name="dz"/>) cells.</summary>
        void Draw(IWorldView world, EffectShape shape, float dx, float dz);

        /// <summary>True when the shape stands where the turn put it (no slide between turns).</summary>
        bool Still(EffectShape shape);
    }
}
