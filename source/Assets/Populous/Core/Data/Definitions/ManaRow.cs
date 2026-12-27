namespace Populous.Data.Definitions
{
    /// <summary>
    /// One row of <c>economy.mana.rows</c> (plan F9.10, D16): the mana a unit type makes per mana update while idle and
    /// while busy, and what makes it busy.
    /// </summary>
    public readonly struct ManaRow
    {
        /// <summary>A row.</summary>
        /// <exception cref="System.ArgumentException">An empty unit id or a negative amount.</exception>
        public ManaRow(string unit, int idle, int busy, ManaBusyWhen busyWhen)
        {
            Unit = DefinitionId.Require(unit, "economy.mana.rows unit");
            Idle = DefinitionId.NotNegative(idle, "economy.mana.rows." + unit, "idle");
            Busy = DefinitionId.NotNegative(busy, "economy.mana.rows." + unit, "busy");
            BusyWhen = busyWhen;
        }

        /// <summary>Unit definition id.</summary>
        public string Unit { get; }

        /// <summary>Mana per update while idle.</summary>
        public int Idle { get; }

        /// <summary>Mana per update while busy.</summary>
        public int Busy { get; }

        /// <summary>What counts as busy.</summary>
        public ManaBusyWhen BusyWhen { get; }
    }
}
