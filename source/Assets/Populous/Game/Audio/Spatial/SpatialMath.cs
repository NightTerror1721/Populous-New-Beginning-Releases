using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;

namespace Populous.Audio.Spatial
{
    /// <summary>
    /// Gain and pan of a positional voice. Pure: no Unity.
    /// </summary>
    public static class SpatialMath
    {
        /// <summary>Full gain in <see cref="Gain"/>'s scale.</summary>
        public const int FullGain = 0x10000;

        /// <summary>The own shaman's affirm is clamped to this share of R².</summary>
        public const int OwnShamanNumerator = 3;

        /// <summary>Denominator of <see cref="OwnShamanNumerator"/>.</summary>
        public const int OwnShamanDenominator = 4;

        /// <summary>The listener point: <paramref name="focus"/> moved <paramref name="ahead"/> units along <paramref name="heading"/>, wrapped.</summary>
        public static WorldCoord ListenerPoint(in MapMetrics metrics, WorldCoord focus, Angle heading, int ahead)
        {
            double radians = heading.Steps * (2 * Math.PI / Angle.StepsPerTurn);
            int dx = (int)Math.Round(Math.Sin(radians) * ahead * WorldCoord.SubUnitsPerUnit);
            int dz = (int)Math.Round(Math.Cos(radians) * ahead * WorldCoord.SubUnitsPerUnit);
            return metrics.Wrap(focus + WorldOffset.FromRaw(dx, dz));
        }

        /// <summary>Wrapped distance², whole units² (the map's torus distance).</summary>
        public static long DistanceSquared(in MapMetrics metrics, WorldCoord listener, WorldCoord source)
        {
            WorldOffset o = metrics.Offset(listener, source);
            long dx = o.RawX >> WorldCoord.SubUnitBits;
            long dz = o.RawZ >> WorldCoord.SubUnitBits;
            return dx * dx + dz * dz;
        }

        /// <summary>Gain 0 … <see cref="FullGain"/>: (R² − d²) / R², 0 beyond the range.</summary>
        public static int Gain(long distanceSquared, int range)
        {
            long r2 = (long)range * range;
            if (r2 <= 0 || distanceSquared >= r2)
            {
                return 0;
            }

            return (int)((r2 - Math.Max(0, distanceSquared)) * FullGain / r2);
        }

        /// <summary>d² clamped to ¾ R² (the own shaman's affirm, always audible).</summary>
        public static long ClampOwnShaman(long distanceSquared, int range) =>
            Math.Min(distanceSquared, (long)range * range * OwnShamanNumerator / OwnShamanDenominator);

        /// <summary>The voice's volume on the original's 0 … 127 scale: volume · gain » 16, at most 127.</summary>
        public static int Volume127(int volume, int gain) => Math.Min(127, (int)(((long)volume * gain) >> 16));

        /// <summary>The original's steal attenuation: (127 − volume) » 4 (0 … 7).</summary>
        public static int Attenuation(int volume127) => (127 - Math.Max(0, Math.Min(127, volume127))) >> 4;

        /// <summary>Bearing from the listener to the source minus the heading: 0 ahead, 512 right, 1024 behind, 1536 left.</summary>
        public static Angle Relative(in MapMetrics metrics, WorldCoord listener, WorldCoord source, Angle heading)
        {
            WorldOffset o = metrics.Offset(listener, source);
            if (o.RawX == 0 && o.RawZ == 0)
            {
                return Angle.Zero;
            }

            return Angle.Atan2(o) - heading;
        }

        /// <summary>
        /// The original's pan 0 … 127 (64 centre): b = relative − 512, folded (b &lt; 0x400 → b » 3, else (0x7ff − b) » 3).
        /// Right of the heading is 0, left 127; ahead and behind are both centre.
        /// </summary>
        public static int Pan127(Angle relative)
        {
            int b = (relative.Steps - Angle.QuarterTurn) & Angle.StepMask;
            return b < Angle.HalfTurn ? b >> 3 : (Angle.StepMask - b) >> 3;
        }

        /// <summary>Unity stereo pan (−1 left … +1 right) of the original's pan.</summary>
        public static float ClassicPan(Angle relative) => (64 - Pan127(relative)) / 64f;

        /// <summary>Equal-power pan of the modern profile: the sine of the relative bearing (−1 left … +1 right).</summary>
        public static float ModernPan(Angle relative) => (float)Math.Sin(relative.Steps * (2 * Math.PI / Angle.StepsPerTurn));
    }
}
