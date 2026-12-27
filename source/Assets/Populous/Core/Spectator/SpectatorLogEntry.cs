using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Spectator
{
    /// <summary>One line of the spectator's event feed: what happened, who, where and when (real ms), and its hotspot.</summary>
    public readonly struct SpectatorLogEntry
    {
        /// <summary>A line.</summary>
        public SpectatorLogEntry(int serial, int kind, TribeId tribe, TribeId other, int detail, WorldCoord at, int hotspot, long ms)
        {
            Serial = serial;
            Kind = kind;
            Tribe = tribe;
            Other = other;
            Detail = detail;
            At = at;
            Hotspot = hotspot;
            Ms = ms;
        }

        /// <summary>Grows by one per line (1 the first).</summary>
        public int Serial { get; }

        /// <summary>Index into <c>SpectatorCatalog.Kinds</c>.</summary>
        public int Kind { get; }

        /// <summary>The tribe it is about.</summary>
        public TribeId Tribe { get; }

        /// <summary>The other tribe, Neutral if none.</summary>
        public TribeId Other { get; }

        /// <summary>The spell or building index (<see cref="InterestEvent.Detail"/>).</summary>
        public int Detail { get; }

        /// <summary>Where it happened (a click takes the camera there).</summary>
        public WorldCoord At { get; }

        /// <summary>The hotspot it went into (the director shows it while it lasts).</summary>
        public int Hotspot { get; }

        /// <summary>When (the tracker's real-time clock).</summary>
        public long Ms { get; }
    }
}
