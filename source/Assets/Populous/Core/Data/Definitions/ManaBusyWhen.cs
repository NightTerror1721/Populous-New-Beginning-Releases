namespace Populous.Data.Definitions
{
    /// <summary>What makes a unit busy for mana (plan F9.10).</summary>
    public enum ManaBusyWhen : byte
    {
        /// <summary>Has an order or is inside a building (the original's command or housed test).</summary>
        Order = 0,

        /// <summary>Only while preaching (preachers; preaching comes with F11, so idle until then).</summary>
        Preaching = 1,
    }
}
