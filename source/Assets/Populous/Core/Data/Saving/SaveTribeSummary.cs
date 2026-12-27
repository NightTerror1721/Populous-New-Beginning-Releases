namespace Populous.Data.Saving
{
    /// <summary>One tribe as the Load panel shows it (plan F17.3 L6): read from the header alone.</summary>
    public sealed class SaveTribeSummary
    {
        /// <summary>Tribe 1-8.</summary>
        public int Tribe { get; set; }

        /// <summary>The tribe's colour id (<c>MatchTribeLooks</c>), or null for the tribe's own.</summary>
        public string Colour { get; set; }

        /// <summary>The shaman's design id (<c>MatchTribeLooks</c>; the Load panel's portrait), or null for the tribe's own.</summary>
        public string Shaman { get; set; }

        /// <summary>Played by a person (the local player) rather than the computer.</summary>
        public bool Human { get; set; }

        /// <summary>The computer's character id, or null.</summary>
        public string Character { get; set; }

        /// <summary>The computer's skill preset id, or null.</summary>
        public string Skill { get; set; }

        /// <summary>Team number (0 = none).</summary>
        public int Team { get; set; }

        /// <summary>Followers alive.</summary>
        public int Population { get; set; }

        /// <summary>Buildings standing.</summary>
        public int Buildings { get; set; }

        /// <summary>Shaman lives left, or −1 for unlimited.</summary>
        public int ShamanLives { get; set; } = -1;

        /// <summary>Still in the match.</summary>
        public bool Alive { get; set; } = true;
    }
}
