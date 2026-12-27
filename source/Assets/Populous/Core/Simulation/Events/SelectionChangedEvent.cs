using Populous.Core.Identity;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.SelectionChanged"/>: a tribe's selection or command groups changed during a
    /// tick (at most one per tribe and tick, plan F6.2). Views re-read the units' flags. A = tribe (raw), B = its new
    /// selection version.
    /// </summary>
    public static class SelectionChangedEvent
    {
        /// <summary>The event for <paramref name="tribe"/> on <paramref name="tick"/>.</summary>
        public static SimEvent Create(long tick, TribeId tribe, int version) =>
            new SimEvent(tick, SimEventKinds.SelectionChanged, tribe.Raw, version, 0, 0);

        /// <summary>The tribe whose selection changed.</summary>
        public static TribeId ReadTribe(in SimEvent simEvent) => TribeId.FromRaw((int)simEvent.A);

        /// <summary>Its selection version after the change.</summary>
        public static int ReadVersion(in SimEvent simEvent) => (int)simEvent.B;
    }
}
