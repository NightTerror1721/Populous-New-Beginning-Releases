using Populous.Simulation.Orders;

namespace Populous.Simulation.Queries
{
    /// <summary>
    /// One order of a person's info popup, the official display of its order queue: its kind and whether its target picks the
    /// kind's second icon. Views map it to a sprite through data, so a new order kind needs only a new icon entry.
    /// </summary>
    public readonly struct ThingInfoOrder
    {
        /// <summary>An order of <paramref name="kind"/>, on its second icon when <paramref name="alternate"/>.</summary>
        public ThingInfoOrder(OrderKind kind, bool alternate)
        {
            Kind = kind;
            Alternate = alternate;
        }

        /// <summary>The order's kind.</summary>
        public OrderKind Kind { get; }

        /// <summary>
        /// True when the target asks for the kind's second icon: a wood pile instead of a tree (the original's command flag 8
        /// → icon 37). The original's other case, a boat or balloon to board (icon 32), comes with the vehicles.
        /// </summary>
        public bool Alternate { get; }
    }
}
