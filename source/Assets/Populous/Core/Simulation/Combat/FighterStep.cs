namespace Populous.Simulation.Combat
{
    /// <summary>A fighter's step in its fight. Written only by <see cref="FightSystem"/>.</summary>
    public enum FighterStep : byte
    {
        /// <summary>Walks to its spot (pre-fight: to the other fighter); within snap distance → ready (sub 0).</summary>
        Approach = 0,

        /// <summary>On its spot, facing; may strike (sub 1).</summary>
        Ready = 1,

        /// <summary>The light move 2: the opponent reels if it was ready.</summary>
        StrikeLight = 2,

        /// <summary>The heavy move 3.</summary>
        StrikeHeavy = 3,

        /// <summary>The special move 4: only the opponent is hurt.</summary>
        StrikeSpecial = 4,

        /// <summary>Reels after a light blow, then is knocked back (sub 5).</summary>
        Stagger = 5,

        /// <summary>Blocks a blow (the shaman, sub 6).</summary>
        Block = 6,

        /// <summary>Knocked back, waiting to land (sub 7).</summary>
        KnockedBack = 7,

        /// <summary>Pre-fight: waits facing the walker (sub 4).</summary>
        Wait = 8,

        /// <summary>Pre-fight: the walker shoves the waiter away, no damage (sub 6).</summary>
        Shove = 9,

        /// <summary>Pre-fight: the waiter is thrown back by the shove, then waits again (sub 7).</summary>
        Thrown = 10,

        /// <summary>Pre-fight: the walker walks up again after its shove; the fight forms when it gets there (sub 8).</summary>
        Rewalk = 11,
    }
}
