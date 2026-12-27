using Populous.Core.Identity;

namespace Populous.AI.Ports
{
    /// <summary>What Military and Tactics ask of the Strategist: whom to attack.</summary>
    public interface ITargetChooser
    {
        /// <summary>Draws the tribe to attack (Neutral: none).</summary>
        TribeId DrawTarget(in AiContext context);

        /// <summary>True when some tribe can be drawn as a target.</summary>
        bool IsTargetCandidate(in AiContext context);

        /// <summary>Makes <paramref name="tribe"/> the target if it may be one.</summary>
        bool TryAdopt(in AiContext context, TribeId tribe);

        /// <summary>What the strategist judged at its last think.</summary>
        ref readonly Strategy.StrategyFacts Facts { get; }
    }
}
