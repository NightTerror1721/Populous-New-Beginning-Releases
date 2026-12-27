using System;

namespace Populous.Simulation.Orders
{
    /// <summary>Options an order carries (plan F6.5).</summary>
    [Flags]
    public enum OrderFlags : byte
    {
        /// <summary>No option.</summary>
        None = 0,

        /// <summary>
        /// Selection subject only: the units stay selected after the order (<i>Stay Selected</i>). Without it the order clears
        /// the tribe's selection.
        /// </summary>
        KeepSelection = 1,

        /// <summary>Ctrl: appended to each unit's queue instead of replacing it (plan F8, D8).</summary>
        Queue = 2,

        /// <summary>Shift: a forced order. Stored now; F11 gives it its meaning (ignore enemies; plan F8, D8, Q9).</summary>
        Force = 4,

        /// <summary>
        /// Cancelled: its activity ends on the unit's next turn (the original's command <c>byte1 |= 1</c>, set on every
        /// dismantle order of a building whose dismantle mode is turned off).
        /// </summary>
        Cancelled = 8,

        /// <summary>The unit only goes there: a cast order with Alt brings the shaman into range, facing the point.</summary>
        ApproachOnly = 16,

        /// <summary>Given by the unit itself (auto-guard, plan F11.4): ends when no enemy is left in its radius.</summary>
        Auto = 32,

        /// <summary>
        /// Pushed in front of the unit's queue by the game (call to arms): done, it leaves the queue even when the queue loops
        /// (plan F13.8), as <see cref="Auto"/> orders do.
        /// </summary>
        Interrupt = 64,

        /// <summary>
        /// Gather wood only: leave the last unit on each tree, so the tree keeps regrowing (design D14, every player; piles
        /// are taken whole). Not in the original. The last free bit of the byte: a new flag needs a wider type (command
        /// payloads, replays and the order hash).
        /// </summary>
        KeepLastWood = 128,
    }
}
