using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Spectator
{
    /// <summary>
    /// A place where interesting things keep happening (plan F19.7 §3.3): events of one group close together, their summed
    /// and fading score, where they are centred and who is involved. Kept by <see cref="HotspotTracker"/>.
    /// </summary>
    public struct Hotspot
    {
        /// <summary>Score fixed-point shift (points × 1024).</summary>
        public const int ScoreShift = 10;

        /// <summary>Serial, never 0 for a live hotspot and never reused in one tracker.</summary>
        public int Id { get; internal set; }

        /// <summary>Index into the catalog's groups.</summary>
        public int Group { get; internal set; }

        /// <summary>The kind of its strongest event so far.</summary>
        public int Kind { get; internal set; }

        /// <summary>Points-weighted centre of its events (wrapped).</summary>
        public WorldCoord Centre { get; internal set; }

        /// <summary>How far its farthest event was from the centre when it joined, in world units.</summary>
        public int RadiusUnits { get; internal set; }

        /// <summary>Tribes involved: bit <c>raw</c> per tribe (bit 0 neutral).</summary>
        public int Tribes { get; internal set; }

        /// <summary>The subject of its strongest event.</summary>
        public EntityId Subject { get; internal set; }

        /// <summary>The tribe of its strongest event.</summary>
        public TribeId Tribe { get; internal set; }

        /// <summary>Score in points × 1024 (<see cref="ScoreShift"/>), fading by its group's half-life.</summary>
        public long ScoreFx { get; internal set; }

        /// <summary>Score in points.</summary>
        public int Score => (int)(ScoreFx >> ScoreShift);

        /// <summary>A forced kind joined it and the director has not cut to it yet.</summary>
        public bool Forced { get; internal set; }

        /// <summary>Events summed into it.</summary>
        public int Events { get; internal set; }

        /// <summary>Real time it was made (tracker clock, ms).</summary>
        public long BornMs { get; internal set; }

        /// <summary>Real time of its last event.</summary>
        public long LastMs { get; internal set; }

        /// <summary>The points of its strongest single event.</summary>
        internal int PeakPoints;

        /// <summary>True when <paramref name="tribe"/> is involved.</summary>
        public bool Involves(TribeId tribe) => (Tribes & (1 << tribe.Raw)) != 0;
    }
}
