namespace Populous.Data.Skirmish
{
    /// <summary>The one special spell of a skirmish (R7, Q5-Q6): an ordinary availability entry once the level is built (D4).</summary>
    public enum SpecialSpellChoice : byte
    {
        /// <summary>No special spell.</summary>
        None = 0,

        /// <summary>Bloodlust.</summary>
        Bloodlust = 1,

        /// <summary>Teleport.</summary>
        Teleport = 2,

        /// <summary>Armageddon.</summary>
        Armageddon = 3,

        /// <summary>One of the three, drawn from the match seed when the level is built (plan: "Random").</summary>
        Drawn = 4,
    }
}
