namespace Populous.Data.Saving
{
    /// <summary>The rules summary of the Load panel (plan F17.3 L8).</summary>
    public sealed class SaveRules
    {
        /// <summary>Special spell id of a skirmish, or null.</summary>
        public string SpecialSpell { get; set; }

        /// <summary>Mana each tribe started with.</summary>
        public int StartMana { get; set; }

        /// <summary>Population cap per tribe (0 = the game's).</summary>
        public int MaxPopulation { get; set; }

        /// <summary>The black fog of war: unexplored land hidden (level rule <c>fog-of-war</c>).</summary>
        public bool Fog { get; set; }

        /// <summary>The grey fog of war: others' things hidden out of sight (level rule <c>line-of-sight</c>, plan F13.12).</summary>
        public bool LineOfSight { get; set; }
    }
}
