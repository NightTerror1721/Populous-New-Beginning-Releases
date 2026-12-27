using System;

namespace Populous.Simulation.Orders
{
    /// <summary>
    /// Options of an attack order.
    /// </summary>
    [Flags]
    public enum AttackOptions : byte
    {
        /// <summary>People only.</summary>
        None = 0,

        /// <summary>Enemy buildings are targets too (a player's area attack; an auto attack that hit a building).</summary>
        Buildings = 1,

        /// <summary>Full fights may be watched until there is room (an auto attack given while idle).</summary>
        FullFights = 2,

        /// <summary>Shamans are not targets.</summary>
        NoShaman = 4,

        /// <summary>The seeker shoots (F11.7): people in a fight are targets too, it does not join fights.</summary>
        Shoot = 8,

        /// <summary>
        /// The named person is let go once it sits listening to a preacher of the attackers' tribe or an ally: the order was given
        /// while it was not. An order given on a seated listener goes through (the original's ATTACK_TARGET kills listeners).
        /// </summary>
        SpareListener = 16,
    }
}
