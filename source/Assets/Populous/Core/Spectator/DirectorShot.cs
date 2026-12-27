using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Spectator
{
    /// <summary>
    /// What the director wants on screen (plan F19.7 §3.4): the state, the place, the tribe whose panel to show and the
    /// hotspot shown. <see cref="Serial"/> changes on every cut (the camera rig then pans there with the "zoom to" glide);
    /// between cuts <see cref="Focus"/> may drift with its hotspot.
    /// </summary>
    public readonly struct DirectorShot
    {
        /// <summary>A shot.</summary>
        public DirectorShot(int serial, DirectorState state, int hotspot, int kind, WorldCoord focus, TribeId tribe, long sinceMs)
        {
            Serial = serial;
            State = state;
            Hotspot = hotspot;
            Kind = kind;
            Focus = focus;
            Tribe = tribe;
            SinceMs = sinceMs;
        }

        /// <summary>Changes on every cut; 0 before the first.</summary>
        public int Serial { get; }

        /// <summary>The director's state.</summary>
        public DirectorState State { get; }

        /// <summary>Hotspot id shown, 0 when touring or not driving.</summary>
        public int Hotspot { get; }

        /// <summary>Kind index of the shown hotspot's strongest event, −1 when none.</summary>
        public int Kind { get; }

        /// <summary>The point to look at.</summary>
        public WorldCoord Focus { get; }

        /// <summary>The tribe the panel follows (Q4 a); Neutral: keep the current one.</summary>
        public TribeId Tribe { get; }

        /// <summary>Director clock time of the cut.</summary>
        public long SinceMs { get; }

        /// <summary>The same shot looking at <paramref name="focus"/> (no cut).</summary>
        public DirectorShot WithFocus(WorldCoord focus) => new DirectorShot(Serial, State, Hotspot, Kind, focus, Tribe, SinceMs);

        /// <summary>The same shot in <paramref name="state"/> (no cut).</summary>
        public DirectorShot WithState(DirectorState state) => new DirectorShot(Serial, state, Hotspot, Kind, Focus, Tribe, SinceMs);
    }
}
