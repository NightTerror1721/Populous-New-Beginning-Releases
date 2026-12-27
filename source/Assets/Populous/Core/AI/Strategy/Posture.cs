namespace Populous.AI.Strategy
{
    /// <summary>The tribe's stance, from its military goal (design module <c>strategist</c>).</summary>
    public enum Posture : byte
    {
        /// <summary>No military goal: build up.</summary>
        Develop = 0,

        /// <summary>Defend: no new waves.</summary>
        Defend = 1,

        /// <summary>Attack or Harass: waves allowed.</summary>
        Attack = 2,

        /// <summary>Everything at the enemy (the finale; later the last stand).</summary>
        AllIn = 3,

        /// <summary>Turtle: no waves, more towers.</summary>
        Turtle = 4,

        /// <summary>Lost: the last-stand reaction (later).</summary>
        GiveUp = 5,
    }
}
