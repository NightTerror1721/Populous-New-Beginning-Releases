using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.SiteCreated"/>, <see cref="SimEventKinds.SiteMoved"/> and
    /// <see cref="SimEventKinds.SiteRemoved"/> (plan F9.15, D27): A = tribe, B = centre x, C = centre z (cells), D = height.
    /// The pillars are a view of these events.
    /// </summary>
    public static class ReincarnationSiteEvent
    {
        /// <summary>The event.</summary>
        public static SimEvent Create(long tick, SimEventKind kind, TribeId tribe, CellCoord centre, int height) =>
            new SimEvent(tick, kind, tribe.Raw, centre.X, centre.Z, height);

        /// <summary>The tribe of the event.</summary>
        public static TribeId ReadTribe(in SimEvent simEvent) => TribeId.FromRaw((int)simEvent.A);

        /// <summary>The site's centre cell.</summary>
        public static CellCoord ReadCentre(in SimEvent simEvent) => new CellCoord((int)simEvent.B, (int)simEvent.C);
    }
}
