using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.Simulation.Hazards
{
    /// <summary>
    /// How a person knocked off its feet sounds in the air and lands (the lost-control branch, the same for every push): each
    /// turn in the air a shaman's flight sound, a person's while it still goes up at <see cref="FlightMinUp"/> or more; on land
    /// coming down at <see cref="LandMinSpeed"/> or faster the damage (forced through the shield) at <see cref="MinFallSpeed"/>
    /// or faster, then alive its landing sound; the landing effect wherever it comes down (land or water). The generic rule is
    /// the launch rules' (<see cref="Falls.Launch"/>); the whirlwind's throw gives its own from its piece's parameters (the
    /// same numbers, its own cues).
    /// </summary>
    public struct FallRule
    {
        /// <summary>Damage only when the vertical speed at landing is −this or less (200: <c>vy &lt; −199</c>).</summary>
        public int MinFallSpeed;

        /// <summary>Damage and landing sound only when the vertical speed at landing is −this or less (100: <c>vy &lt; −99</c>).</summary>
        public int LandMinSpeed;

        /// <summary>The wild land without a sound.</summary>
        public bool SilentWild;

        /// <summary>The cue every turn in flight of a person (sound 0xc4) while going up at least <see cref="FlightMinUp"/>.</summary>
        public int FlightCue;

        /// <summary>The cue every turn in flight of a shaman (sound 0x1a; 0x89 for an enemy's, F14).</summary>
        public int ShamanFlightCue;

        /// <summary>Upward speed from which <see cref="FlightCue"/> plays (91).</summary>
        public int FlightMinUp;

        /// <summary>The cue of a person landing alive (sound 9).</summary>
        public int LandCue;

        /// <summary>The cue of a shaman landing alive (sound 0x1b).</summary>
        public int ShamanLandCue;

        /// <summary>The effect spawned where it lands (smoke, effect 3), or −1.</summary>
        public int LandEffect;

        internal void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(MinFallSpeed);
            hasher.Add(LandMinSpeed | (SilentWild ? 1 << 30 : 0));
            hasher.Add(FlightCue | (ShamanFlightCue << 16));
            hasher.Add(FlightMinUp);
            hasher.Add(LandCue | (ShamanLandCue << 16));
            hasher.Add(LandEffect);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(MinFallSpeed);
            writer.Add(LandMinSpeed);
            writer.Add(SilentWild);
            writer.Add(FlightCue);
            writer.Add(ShamanFlightCue);
            writer.Add(FlightMinUp);
            writer.Add(LandCue);
            writer.Add(ShamanLandCue);
            writer.Add(LandEffect);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            MinFallSpeed = reader.ReadInt();
            LandMinSpeed = reader.ReadInt();
            SilentWild = reader.ReadBool();
            FlightCue = reader.ReadInt();
            ShamanFlightCue = reader.ReadInt();
            FlightMinUp = reader.ReadInt();
            LandCue = reader.ReadInt();
            ShamanLandCue = reader.ReadInt();
            LandEffect = reader.ReadInt();
        }
    }
}
