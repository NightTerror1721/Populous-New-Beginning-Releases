namespace Populous.AI.Operations
{
    /// <summary>Who made a <see cref="DefencePost"/> (plan F15.7b).</summary>
    public enum DefencePostOrigin : byte
    {
        /// <summary>The AI's own defence plan.</summary>
        Ai = 0,

        /// <summary>The level data.</summary>
        Level = 1,

        /// <summary>A Lua script.</summary>
        Script = 2,

        /// <summary>A worship escort (Economy): removed when the worship ends; staffed outside the posts' budget.</summary>
        Escort = 3,
    }
}
