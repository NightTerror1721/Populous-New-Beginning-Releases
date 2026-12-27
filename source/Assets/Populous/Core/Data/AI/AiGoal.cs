namespace Populous.Data.AI
{
    /// <summary>A strategist goal (catalogue <c>goals</c>, plan F15.11a); a character weighs each one (percent, 100 = neutral).</summary>
    public enum AiGoal : byte
    {
        /// <summary>Population and economy.</summary>
        Grow = 0,
        /// <summary>New land, outposts.</summary>
        Expand = 1,
        /// <summary>Buildings, spells, training.</summary>
        Tech = 2,
        /// <summary>Hold the base.</summary>
        Defend = 3,
        /// <summary>Raids and sabotage.</summary>
        Harass = 4,
        /// <summary>Waves on a target.</summary>
        Attack = 5,
        /// <summary>Preachers and conversion.</summary>
        Convert = 6,
        /// <summary>Terrain spells against the enemy.</summary>
        TerrainWar = 7,
        /// <summary>Fortify and wait.</summary>
        Turtle = 8,
        /// <summary>Accept the loss.</summary>
        GiveUp = 9,
    }
}
