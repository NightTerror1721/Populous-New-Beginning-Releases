namespace Populous.Spectator
{
    /// <summary>One tribe's numbers at one moment of the match (plan F19.7 P14, <see cref="MatchStats"/>).</summary>
    public struct TribeSample
    {
        /// <summary>Its people (economy state).</summary>
        public int People;

        /// <summary>Braves among them.</summary>
        public int Braves;

        /// <summary>Warriors, firewarriors, preachers and spies.</summary>
        public int Soldiers;

        /// <summary>Its buildings.</summary>
        public int Buildings;

        /// <summary>Its mana.</summary>
        public int Mana;

        /// <summary>Spells cast so far.</summary>
        public int Spells;

        /// <summary>Enemies its people and spells killed so far.</summary>
        public int Kills;

        /// <summary>Its people killed so far.</summary>
        public int Losses;

        /// <summary>People it converted so far.</summary>
        public int Converts;

        /// <summary>Strength for the lead: people, soldiers counting twice.</summary>
        public readonly int Strength => People + Soldiers;
    }
}
