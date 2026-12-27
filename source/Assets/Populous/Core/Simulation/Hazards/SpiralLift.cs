using System;
using Populous.Core.Hashing;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Hazards
{
    /// <summary>
    /// How something carried goes round its carrier and is thrown (the whirlwind): point n of the spiral is at angle n ·
    /// <see cref="AngleStep"/>, radius (n · <see cref="Rise"/> &gt;&gt; 8) · <see cref="RadiusScale"/> /
    /// <see cref="RadiusDivisor"/>, height the carrier's + (n · <see cref="Rise"/> &gt;&gt; 8) + (rand % <see cref="Jitter"/>
    /// &gt;&gt; 8) − <see cref="Drop"/>; after <see cref="Turns"/> points it is thrown <see cref="ThrowSpeed"/> a turn at a
    /// random heading and <see cref="ThrowUp"/> up, falling under <see cref="Gravity"/> to at most <see cref="MaxFall"/> a
    /// turn. Data: the values come from the pieces' parameters (the original's as their defaults, given by the importer).
    /// </summary>
    public struct SpiralLift
    {
        /// <summary>The last spiral point (0x13): people are thrown when their count reaches it, things after it.</summary>
        public int Turns;

        /// <summary>Angle steps between two points (0x143).</summary>
        public int AngleStep;

        /// <summary>Rise a point, in 1/256 (0x4bca).</summary>
        public int Rise;

        /// <summary>Radius factor over the rise (0xff).</summary>
        public int RadiusScale;

        /// <summary>Radius divisor (0x5a0).</summary>
        public int RadiusDivisor;

        /// <summary>Random height added, in 1/256 (rand % 0x4bca).</summary>
        public int Jitter;

        /// <summary>Height taken off every point (0x25).</summary>
        public int Drop;

        /// <summary>The throw's speed along the ground (0xc0).</summary>
        public int ThrowSpeed;

        /// <summary>The throw's upward speed (0xe6).</summary>
        public int ThrowUp;

        public int Gravity;

        public int MaxFall;

        /// <summary>A number in 0 … <paramref name="maxExclusive"/> − 1 from <paramref name="rng"/> (the effect streams' rule).</summary>
        public static int Next(ref uint rng, int maxExclusive)
        {
            rng = EffectRandom.Next(rng);
            return maxExclusive <= 0 ? 0 : (int)((ulong)rng * (uint)maxExclusive >> 32);
        }

        /// <summary>
        /// Point <paramref name="n"/> of the spiral round <paramref name="centre"/> (at <paramref name="carrierAltitude"/>):
        /// <paramref name="at"/> moved there, <paramref name="altitude"/> raised to it (never lowered).
        /// </summary>
        public readonly void Point(MapMetrics metrics, WorldCoord centre, int carrierAltitude, int n, ref uint rng, ref WorldCoord at, ref int altitude)
        {
            int angle = (n * AngleStep) & Angle.StepMask;
            int rise = (n * Rise) >> 8;
            int radius = rise * RadiusScale / Math.Max(1, RadiusDivisor);
            int up = (Next(ref rng, Jitter) >> 8) + rise - Drop;
            Angle a = Angle.FromSteps(angle);
            at = metrics.Wrap(WorldCoord.FromUnits(centre.UnitsX + (int)(((long)a.Cos().Raw * radius) >> 16),
                centre.UnitsZ + (int)(((long)a.Sin().Raw * radius) >> 16)));
            altitude = Math.Max(altitude, carrierAltitude + up);
        }

        /// <summary>The throw's push along the ground at a heading drawn from <paramref name="rng"/>.</summary>
        public readonly void Throw(ref uint rng, out int vx, out int vz)
        {
            Angle heading = Angle.FromSteps(Next(ref rng, Angle.StepsPerTurn));
            vx = (int)(((long)ThrowSpeed * heading.Sin().Raw) >> 16);
            vz = (int)(((long)ThrowSpeed * heading.Cos().Raw) >> 16);
        }

        /// <summary>Adds the values to a state hash.</summary>
        public readonly void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Turns | (AngleStep << 16));
            hasher.Add(Rise);
            hasher.Add(RadiusScale | (RadiusDivisor << 16));
            hasher.Add(Jitter);
            hasher.Add(Drop);
            hasher.Add(ThrowSpeed | (ThrowUp << 16));
            hasher.Add(Gravity | (MaxFall << 16));
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Turns);
            writer.Add(AngleStep);
            writer.Add(Rise);
            writer.Add(RadiusScale);
            writer.Add(RadiusDivisor);
            writer.Add(Jitter);
            writer.Add(Drop);
            writer.Add(ThrowSpeed);
            writer.Add(ThrowUp);
            writer.Add(Gravity);
            writer.Add(MaxFall);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Turns = reader.ReadInt();
            AngleStep = reader.ReadInt();
            Rise = reader.ReadInt();
            RadiusScale = reader.ReadInt();
            RadiusDivisor = reader.ReadInt();
            Jitter = reader.ReadInt();
            Drop = reader.ReadInt();
            ThrowSpeed = reader.ReadInt();
            ThrowUp = reader.ReadInt();
            Gravity = reader.ReadInt();
            MaxFall = reader.ReadInt();
        }
    }
}
