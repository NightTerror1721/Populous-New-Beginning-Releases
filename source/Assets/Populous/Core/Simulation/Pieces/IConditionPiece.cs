using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>A piece that measures progress (trigger conditions, phase waits, end conditions).</summary>
    public interface IConditionPiece : IPiece
    {
        /// <summary>Updates the progress and says whether, and for which tribe, the condition is met.</summary>
        void Evaluate(ref ConditionContext context);
    }
}
