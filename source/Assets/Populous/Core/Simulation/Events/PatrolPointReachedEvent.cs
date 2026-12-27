using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// A patroller reached one of its guard posts. A = tribe, B = point.
    /// </summary>
    public static class PatrolPointReachedEvent
    {
        /// <summary>The event.</summary>
        public static SimEvent Create(long tick, TribeId tribe, WorldCoord point) =>
            new SimEvent(tick, SimEventKinds.PatrolPointReached, tribe.Raw, ((long)point.RawX << 32) | (uint)point.RawZ, 0, 0);

        /// <summary>The patroller's tribe.</summary>
        public static TribeId ReadTribe(in SimEvent simEvent) => TribeId.FromRaw((int)simEvent.A);

        /// <summary>The post's point (its cell centre).</summary>
        public static WorldCoord ReadPoint(in SimEvent simEvent) => WorldCoord.FromRaw((int)(simEvent.B >> 32), unchecked((int)simEvent.B));
    }
}
