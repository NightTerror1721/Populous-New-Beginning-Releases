using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary><c>timer</c>: met once the condition has been watched for <c>turns</c> turns.</summary>
    internal sealed class TimerCondition : IConditionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("timer", PieceFamily.Condition, "Met after a number of turns.", 0,
            PieceParam.Int("turns", 0, 0, int.MaxValue, true));

        /// <inheritdoc />
        public void Evaluate(ref ConditionContext c)
        {
            c.Met = c.Checks >= c.Arg(0);
            c.MetTribe = c.Owner;
        }
    }
}
