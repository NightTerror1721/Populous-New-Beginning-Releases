using System;
using Populous.Core.Mathematics;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// The original's per-turn motions of effect sprites, as plain functions of the state: the thrust mover, the orbit around a
    /// parent and the fall once the parent is gone. View only, whole units, the original's 2,048-step sine (×65,536).
    /// </summary>
    public static class EffectMotion
    {
        /// <summary>Gravity of every effect move class.</summary>
        public const int Gravity = 32;

        /// <summary>Horizontal drag a turn.</summary>
        public const int Drag = 2;

        /// <summary>Sine of <paramref name="steps"/> (2,048 a turn), ×65,536.</summary>
        public static int Sin(int steps) => Angle.FromSteps(steps & Angle.StepMask).Sin().Raw;

        /// <summary>Cosine of <paramref name="steps"/>, ×65,536.</summary>
        public static int Cos(int steps) => Angle.FromSteps(steps & Angle.StepMask).Cos().Raw;

        /// <summary>
        /// One turn of the thrust mover: horizontal velocity (and vertical without gravity) rebuilt from speed, heading and pitch
        /// (up = cos(pitch) · speed / 2, flat = sin(pitch) · speed, x += sin(heading) · flat, z += cos(heading) · flat), gravity,
        /// drag 2 towards 0, then the move; on or below <paramref name="ground"/> the fall stops and the body sits on it.
        /// </summary>
        public static void Thrust(ref EffectBody body, int ground)
        {
            body.Vx = 0;
            body.Vz = 0;
            if (body.NoGravity)
            {
                body.Vy = 0;
            }

            if (body.Speed >= 0)
            {
                int up = 0;
                int flat = 0;
                if (body.Speed != 0)
                {
                    up = (int)(((long)Cos(body.Pitch) * (body.Speed >> 1)) >> 16);
                    flat = (int)(((long)Sin(body.Pitch) * body.Speed) >> 16);
                }

                body.Vx += (int)(((long)Sin(body.Heading) * flat) >> 16);
                body.Vz += (int)(((long)Cos(body.Heading) * flat) >> 16);
                body.Vy += up;
            }

            if (!body.NoGravity)
            {
                body.Vy -= Gravity;
            }

            body.Vx = TowardZero(body.Vx);
            body.Vz = TowardZero(body.Vz);
            body.X += body.Vx;
            body.Z += body.Vz;
            body.Y += body.Vy;
            if (body.Y <= ground)
            {
                body.Vy = 0;
                body.Y = ground;
            }
        }

        /// <summary>
        /// The place of an orbiter around its parent at (<paramref name="x"/>, <paramref name="z"/>, <paramref name="altitude"/>):
        /// azimuth <paramref name="azimuth"/>, elevation <paramref name="elevation"/> (0 = below, 1,024 = above), radius
        /// <paramref name="radius"/>; the vertical half-axis is half the radius.
        /// </summary>
        public static void Orbit(ref EffectBody body, int x, int z, int altitude, int azimuth, int elevation, int radius)
        {
            int tilt = elevation - Angle.QuarterTurn;
            int flat = (int)(((long)Cos(tilt) * radius) >> 16);
            body.X = x + (int)(((long)Cos(azimuth) * flat) >> 16);
            body.Z = z + (int)(((long)Sin(azimuth) * flat) >> 16);
            body.Y = altitude + (int)(((long)Sin(tilt) * radius) >> 17);
        }

        /// <summary>
        /// Starts the fall of an orbiter whose parent is gone: speed 0x60 + <paramref name="speedRoll"/> &amp; 0x7f towards
        /// <paramref name="heading"/>, up 0x100 + <paramref name="upRoll"/> &amp; 0x7f.
        /// </summary>
        public static void StartFall(ref EffectBody body, int speedRoll, int heading, int upRoll)
        {
            int speed = (speedRoll & 0x7f) + 0x60;
            body.Vx = (int)(((long)Sin(heading) * speed) >> 16);
            body.Vz = (int)(((long)Cos(heading) * speed) >> 16);
            body.Vy = (upRoll & 0x7f) + 0x100;
        }

        /// <summary>One turn of the fall: gravity 0x20, then the move; false once below <paramref name="ground"/> (the orbiter is gone).</summary>
        public static bool Fall(ref EffectBody body, int ground)
        {
            body.Vy -= Gravity;
            body.X += body.Vx;
            body.Z += body.Vz;
            body.Y += body.Vy;
            return body.Y >= ground;
        }

        /// <summary>
        /// The draw scale (/256) of a growing and fading sprite: 16 at the start, + 16 a turn to 256, then life · 16 once fewer
        /// than 16 turns are left.
        /// </summary>
        public static int GrowFade(int age, int turnsLeft)
        {
            if (turnsLeft < 16)
            {
                return Math.Max(0, turnsLeft) * 16;
            }

            return Math.Min(256, 16 + (age * 16));
        }

        private static int TowardZero(int v) => Math.Abs(v) < Drag ? 0 : v - (Math.Sign(v) * Drag);
    }
}
