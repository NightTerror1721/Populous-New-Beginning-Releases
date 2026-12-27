namespace Populous.Simulation.Worship
{
    /// <summary>
    /// What a worship site's popup shows: read from the site's trigger by <see cref="WorshipSites.TryReadout"/>.
    /// </summary>
    public struct SiteReadout
    {
        /// <summary>The trigger bound to the site.</summary>
        public int Trigger;

        /// <summary>Worshipper slots: the people for the full rate (the trigger's P).</summary>
        public int Slots;

        /// <summary>The viewer's people counted at the site this turn.</summary>
        public int Filled;

        /// <summary>Only shamans worship here: the empty slots show a shaman.</summary>
        public bool ShamansOnly;

        /// <summary>The trigger rests between fires (inactive): the bar shows the rest, the empty slots solid braves.</summary>
        public bool Resting;

        /// <summary>The bar's value: worship progress, or the rest done while resting.</summary>
        public long Bar;

        /// <summary>The bar's max: progress needed (W · P²), or the rest's length; 0 = no bar.</summary>
        public long BarMax;
    }
}
