namespace Populous.AI
{
    /// <summary>Who chooses the tribe's goals (design module <c>strategist</c>, Strategy modes).</summary>
    public enum StrategyMode : byte
    {
        /// <summary>The strategist (with the character).</summary>
        Auto = 0,

        /// <summary>A Lua script; the strategist does not run, managers still do.</summary>
        Script = 1,

        /// <summary>The strategist, but goals pushed by a script (<see cref="Strategy.StrategyState.PushGoal"/>) win their slot.</summary>
        Guided = 2,

        /// <summary>Nothing new starts (no task is created, the strategist does not run); running tasks finish.</summary>
        Frozen = 3,
    }
}
