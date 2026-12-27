using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Spells;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Spells
{
    /// <summary>
    /// The shaman's range ring as the original lays it out: 85 dots 24 of 2,048 steps apart (the last gap 32) from a start
    /// angle that turns 8 steps every rendered frame of the 1.5 (<see cref="SpinFramesPerSecond"/>), each dot at the range from
    /// the shaman (in the original: x += r·sin, z += r·cos) and at the terrain's height under it, its frame of the 12-frame
    /// strip (hfx0-0 1466–1477) offset by its index: (animation clock + i) mod 12 on the 30 Hz clock
    /// (<see cref="AnimClockPerSecond"/>), a wave running round. Centre and range come from <see cref="SpellRange.TryOf"/>, the
    /// rule the cast uses. No ring without a shaman, or for a spell that hides it (Teleport, <c>ShowRangeRing</c> false). Pure
    /// and read-only; no allocation.
    /// </summary>
    public static class SpellRangeRing
    {
        /// <summary>Dots in the ring.</summary>
        public const int Dots = 85;

        /// <summary>Steps between two dots.</summary>
        public const int AngleStep = 24;

        /// <summary>Steps the start angle turns a frame of the 1.5.</summary>
        public const int SpinPerFrame = 8;

        /// <summary>
        /// Ours counts these frames on real time, so the spin is the same at any screen rate.
        /// </summary>
        public const double SpinFramesPerSecond = 1000.0 / 16;

        /// <summary>Steps a second the start angle turns (<see cref="SpinPerFrame"/> · <see cref="SpinFramesPerSecond"/>).</summary>
        public const int SpinStepsPerSecond = 500;

        public const double AnimClockPerSecond = 30.0;

        /// <summary>Frames of the dot's strip.</summary>
        public const int Frames = 12;

        /// <summary>The angle of dot <paramref name="i"/> from start angle <paramref name="start"/>, wrapped to 0 … 2047.</summary>
        public static int AngleOf(int start, int i) => (start + (AngleStep * i)) & Angle.StepMask;

        /// <summary>The start angle after <paramref name="spinFrames"/> rendered frames of the 1.5.</summary>
        public static int StartAngle(long spinFrames) => (int)((spinFrames * SpinPerFrame) & Angle.StepMask);

        /// <summary>
        /// The start angle <paramref name="seconds"/> of real time in, turned on the dots' frame clock: 500 steps a second as
        /// the 1.5, but moved only when the frames step (the 30 Hz animation clock, 16⅔ steps a tick), wrapped to [0, 2048).
        /// The 1.5 turns it 8 steps a frame at about 62.5 frames a second, near enough the frames' rate that the two read as
        /// one wave; a spin slid between them on a faster screen makes the shapes, which jump back a dot each tick, seem to go
        /// two forward and one back (Krampus, 144 Hz, 2026-11-28). Spin and frames on one clock keep them together.
        /// </summary>
        public static double SyncedStartAngleAt(double seconds)
        {
            double steps = (AnimClockAt(seconds) * (SpinStepsPerSecond / AnimClockPerSecond)) % Angle.StepsPerTurn;
            return steps < 0 ? steps + Angle.StepsPerTurn : steps;
        }

        /// <summary>
        /// The offset in cells (x, z) of a dot <paramref name="range"/> units from the centre at <paramref name="angle"/> steps
        /// (fractional): x += r·sin, z += r·cos, as <see cref="DotAt"/>.
        /// </summary>
        public static Vector2 OffsetCells(int range, double angle)
        {
            double radians = angle * (2.0 * Math.PI / Angle.StepsPerTurn);
            double cells = range / (double)MapMetrics.UnitsPerCell;
            return new Vector2((float)(cells * Math.Sin(radians)), (float)(cells * Math.Cos(radians)));
        }

        /// <summary>
        /// The ring's centre and range: the slot of <paramref name="tribe"/>'s shaman and the range of <paramref name="spell"/>
        /// (<see cref="SpellRange.TryOf"/>); false when no ring shows (no shaman, a spell that hides it).
        /// </summary>
        public static bool TryRing(IWorldView world, TribeId tribe, int spell, out int shamanSlot, out int range)
        {
            shamanSlot = -1;
            range = 0;
            if (world == null || (uint)spell >= (uint)world.Definitions.Source.Spells.Count || !world.Definitions.Source.Spells[spell].ShowRangeRing)
            {
                return false;
            }

            Populous.Core.Identity.EntityId shaman = world.ShamanLife.ShamanOf(tribe);
            if (shaman.IsNone || !world.Entities.Units.TryRead(shaman, out shamanSlot))
            {
                return false;
            }

            range = SpellRange.Of(world, shaman, spell);
            return true;
        }

        /// <summary>The start angle <paramref name="seconds"/> of real time in: ⌊seconds · 62.5⌋ frames of 8 steps.</summary>
        public static int StartAngleAt(double seconds) => StartAngle((long)Math.Floor(seconds * SpinFramesPerSecond));

        /// <summary>The animation clock <paramref name="seconds"/> of real time in: ⌊seconds · 30⌋.</summary>
        public static long AnimClockAt(double seconds) => (long)Math.Floor(seconds * AnimClockPerSecond);

        /// <summary>The strip frame of dot <paramref name="i"/> at animation clock <paramref name="animClock"/>.</summary>
        public static int FrameOf(long animClock, int i) => (int)(((animClock + i) % Frames + Frames) % Frames);

        /// <summary>The point <paramref name="range"/> units from <paramref name="centre"/> at <paramref name="angle"/> steps (Q16 sine table), wrapped.</summary>
        public static WorldCoord DotAt(in MapMetrics metrics, WorldCoord centre, int range, int angle)
        {
            Angle a = Angle.FromSteps(angle);
            int dx = (int)(((long)range * a.Sin().Raw) >> Fixed32.FractionBits);
            int dz = (int)(((long)range * a.Cos().Raw) >> Fixed32.FractionBits);
            return metrics.Wrap(WorldCoord.FromUnits(centre.UnitsX + dx, centre.UnitsZ + dz));
        }

        /// <summary>
        /// The ring of <paramref name="tribe"/>'s <paramref name="spell"/> into <paramref name="into"/> (at least
        /// <see cref="Dots"/> long) from start angle <paramref name="start"/> at animation clock <paramref name="animClock"/>:
        /// returns the dots written, 0 when there is no ring.
        /// </summary>
        public static int Fill(IWorldView world, TribeId tribe, int spell, int start, long animClock, RingDot[] into)
        {
            if (world == null || into == null || into.Length < Dots || (uint)spell >= (uint)world.Definitions.Source.Spells.Count
                || !world.Definitions.Source.Spells[spell].ShowRangeRing || !SpellRange.TryOf(world, tribe, spell, out WorldCoord centre, out int range))
            {
                return 0;
            }

            MapMetrics metrics = world.Map.Metrics;
            var ground = new TerrainSampler(world.Map);
            for (int i = 0; i < Dots; i++)
            {
                WorldCoord point = DotAt(metrics, centre, range, AngleOf(start, i));
                into[i] = new RingDot { Point = point, Height = ground.HeightAt(point), Frame = FrameOf(animClock, i) };
            }

            return Dots;
        }
    }
}
