namespace Populous.Data.Definitions
{
    /// <summary>How a tribe's people take vehicles by themselves when they walk an order (plan F12.1.4).</summary>
    public enum VehicleUse : byte
    {
        /// <summary>Never: they walk to the nearest point they can reach (the original's human players).</summary>
        Never = 0,

        /// <summary>
        /// As the original's computer players: a far goal takes the nearest usable vehicle nearby; a goal that cannot be
        /// reached on foot takes one farther away.
        /// </summary>
        Original = 1,

        /// <summary>Only when the goal cannot be reached on foot (the 1.5's <c>SMART_AUTO_USE_VEHICLES</c>, without its defence check).</summary>
        Smart = 2,
    }
}
