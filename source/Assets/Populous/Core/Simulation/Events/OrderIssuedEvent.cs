using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.OrderIssued"/> (plan F6.5): an order was accepted for some of a tribe's
    /// units. Feedback (the destination sparkle, F6.7) and scripts read it. A = tribe (raw), B = <see cref="OrderKind"/>,
    /// C = destination (raw x in the high 32 bits, raw z in the low ones), D = how many units took it.
    /// </summary>
    public static class OrderIssuedEvent
    {
        /// <summary>The event for an order of <paramref name="tribe"/> on <paramref name="tick"/>.</summary>
        public static SimEvent Create(long tick, TribeId tribe, OrderKind kind, WorldCoord destination, int units) =>
            new SimEvent(tick, SimEventKinds.OrderIssued, tribe.Raw, (long)kind, ((long)destination.RawX << 32) | (uint)destination.RawZ,
                units);

        /// <summary>The tribe whose units took the order.</summary>
        public static TribeId ReadTribe(in SimEvent simEvent) => TribeId.FromRaw((int)simEvent.A);

        /// <summary>The order's kind.</summary>
        public static OrderKind ReadKind(in SimEvent simEvent) => (OrderKind)simEvent.B;

        /// <summary>Where the units go (wrapped).</summary>
        public static WorldCoord ReadDestination(in SimEvent simEvent) =>
            WorldCoord.FromRaw((int)(simEvent.C >> 32), unchecked((int)simEvent.C));

        /// <summary>How many units took the order.</summary>
        public static int ReadUnits(in SimEvent simEvent) => (int)simEvent.D;
    }
}
