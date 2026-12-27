namespace Populous.Simulation.Orders
{
    /// <summary>
    /// Why a unit did not take an order (plan F8, D29), reported per unit in <c>order.refused</c>. An open set: later
    /// phases add reasons; the numbers are stable.
    /// </summary>
    public enum OrderRefusal : byte
    {
        /// <summary>Taken.</summary>
        None = 0,

        /// <summary>Its queue already holds the most orders (Ctrl + click).</summary>
        QueueFull = 1,

        /// <summary>It cannot carry wood (gather-wood; reported from F8.5).</summary>
        CannotCarryWood = 2,

        /// <summary>No route to the order's point (reserved).</summary>
        NoPath = 3,

        /// <summary>A listed unit of another tribe.</summary>
        NotOwned = 4,

        /// <summary>No activity carries out this order kind for the unit.</summary>
        Unsupported = 5,

        /// <summary>Only braves build (build orders, plan F9.7).</summary>
        CannotBuild = 6,

        /// <summary>It is dead: dying, a corpse or about to die in the air (no one controls the dead).</summary>
        Dead = 7,
    }
}
