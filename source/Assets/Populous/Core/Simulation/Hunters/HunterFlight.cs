using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Hunters
{
    /// <summary>
    /// A flying hunter's flight, once a turn after its sub-state ran: by flight mode (drift: a new heading and height every 8 …
    /// 23 turns; to a point; diving; along a heading; still; spinning), the speed easing to its goal (×38/32 up, ×30/32 down),
    /// the body turning 0x38 a turn (0x70 diving) where the mode steers it, the velocity capped per axis, its own velocity
    /// while ballistic (losing 8 a turn), the height easing to its goal by the climb (halved twice near it; to a point it
    /// arrives level), never lower than 100 above the land (climbing back 64 a turn); then its body (<see cref="HunterBody"/>).
    /// </summary>
    internal static class HunterFlight
    {
        /// <summary>The land under <paramref name="at"/> as the hunter sees it (in the original: the cell's top [P: the land
        /// itself]).</summary>
        internal static int Top(World world, WorldCoord at) => new TerrainSampler(world.Map).HeightAt(at);

        /// <summary>Flies to <paramref name="point"/>.</summary>
        internal static void SetGoal(ref HunterState s, WorldCoord point)
        {
            s.Goal = point;
            s.Flags &= ~HunterFlags.Along;
        }

        /// <summary>Flies along <paramref name="heading"/>.</summary>
        internal static void SetAlong(ref HunterState s, int heading)
        {
            s.AlongHeading = heading & Angle.StepMask;
            s.Flags |= HunterFlags.Along;
        }

        /// <summary>Its own velocity: <paramref name="speed"/> along <paramref name="heading"/>, ballistic.</summary>
        internal static void Launch(ref HunterState s, int speed, int heading)
        {
            Angle h = Angle.FromSteps(heading & Angle.StepMask);
            s.Vx = (int)(((long)speed * h.Sin().Raw) >> 16);
            s.Vz = (int)(((long)speed * h.Cos().Raw) >> 16);
            s.Flags |= HunterFlags.Thrown | HunterFlags.Ballistic;
        }

        /// <summary>One turn of flight of hunter <paramref name="unit"/>; <paramref name="low"/> = it may come down to the land (diving or carrying).</summary>
        internal static void Fly(World world, EntityId unit, ref HunterState s, bool low)
        {
            HunterRules r = world.Definitions.Source.Behaviour.Hunter;
            ref UnitData data = ref world.Entities.Units.Get(unit);
            WorldCoord at = data.Transform.Position;
            int altitude = data.Transform.Altitude;
            int goalBefore = s.SpeedGoal;
            bool alongTurn = s.Mode == HunterState.ModeAlong && s.AlongHeading != s.MoveHeading;
            int alongSign = alongTurn ? HunterBody.SignOf(s.MoveHeading, s.AlongHeading) : 0;
            if (s.Mode == HunterState.ModeStill)
            {
                HunterBody.Turn(ref s, r, goalBefore, false, 0); // mode 7 skips the move, not the body
                return;
            }

            MapMetrics metrics = world.Map.Metrics;
            int climb = s.Climb;
            switch (s.Mode)
            {
                case HunterState.ModeDrift:
                    s.SpeedGoal = r.DriftSpeed;
                    if (s.DriftTimer == 0)
                    {
                        SetAlong(ref s, world.Rng.NextInt(Angle.StepsPerTurn));
                        s.HeightGoal = s.Cruise + Top(world, at) + world.Rng.NextInt(r.DriftHeightRandom);
                        s.DriftTimer = (byte)(r.DriftEvery + world.Rng.NextInt(r.DriftEveryRandom));
                    }
                    else
                    {
                        s.DriftTimer--;
                    }

                    break;
                case HunterState.ModePoint:
                case HunterState.ModeDive:
                    climb = r.PointClimb;
                    if (s.Speed != 0)
                    {
                        int turns = Math.Max(1, metrics.DistanceUnits(at, s.Goal) / s.Speed);
                        climb = Math.Abs(s.HeightGoal - altitude) / turns;
                    }

                    break;
                case HunterState.ModeSpin:
                    s.Body = (s.Body + (s.Aux * r.SpinRate)) & Angle.StepMask;
                    s.MoveHeading = s.Body;
                    break;
            }

            EaseSpeed(ref s, r);
            s.Flags &= ~HunterFlags.Thrown; // the push is taken in
            int vx = 0;
            int vz = 0;
            if ((s.Flags & HunterFlags.Ballistic) == 0)
            {
                if (s.Speed != 0)
                {
                    WorldOffset toGoal = metrics.Offset(at, s.Goal);
                    int move = (s.Flags & HunterFlags.Along) != 0 ? s.AlongHeading
                        : toGoal.RawX == 0 && toGoal.RawZ == 0 ? s.MoveHeading : Angle.Atan2(toGoal).Steps;
                    s.MoveHeading = move;
                    if (Steers(s.Mode))
                    {
                        int want = (s.Flags & HunterFlags.Backwards) != 0 ? move + Angle.HalfTurn : move;
                        s.Body = Angle.FromSteps(s.Body).RotateTowards(Angle.FromSteps(want & Angle.StepMask),
                            s.Mode == HunterState.ModeDive ? r.DiveTurnRate : r.TurnRate).Steps;
                    }

                    Angle h = Angle.FromSteps(move);
                    vx = Clamp((int)(((long)s.Speed * h.Sin().Raw) >> 16), r.MaxAcross);
                    vz = Clamp((int)(((long)s.Speed * h.Cos().Raw) >> 16), r.MaxAcross);
                }
            }
            else
            {
                int cap = s.Mode == HunterState.ModeSpin ? r.MaxAcross : r.ThrownMaxAcross;
                s.Vx = Clamp(TowardZero(s.Vx, r.ThrownFriction), cap);
                s.Vz = Clamp(TowardZero(s.Vz, r.ThrownFriction), cap);
                if (s.Vx == 0 && s.Vz == 0)
                {
                    s.Flags &= ~HunterFlags.Ballistic;
                }

                vx = s.Vx;
                vz = s.Vz;
            }

            at = metrics.Wrap(WorldCoord.FromUnits(at.UnitsX + vx, at.UnitsZ + vz));
            altitude += VerticalStep(s.HeightGoal - altitude, climb);
            int ground = new TerrainSampler(world.Map).HeightAt(at);
            int floor = (low ? ground : Top(world, at)) + r.Clearance;
            if (altitude <= floor)
            {
                altitude = floor - altitude < r.ClearanceStep ? floor : altitude + r.ClearanceStep;
            }

            if (altitude < ground)
            {
                altitude = ground;
            }

            world.Entities.MoveUnit(unit, at, altitude, Angle.FromSteps(s.Body), world.Tick);
            HunterBody.Turn(ref s, r, goalBefore, alongTurn, alongSign);
        }

        /// <summary>Speed toward its goal (in the original: below it ×38/32 from at least 4, above it ×30/32; never past
        /// it).</summary>
        private static void EaseSpeed(ref HunterState s, HunterRules r)
        {
            if (s.Speed < s.SpeedGoal)
            {
                s.Speed = s.Speed < r.SpeedMin ? r.SpeedMin : Math.Min(s.SpeedGoal, (s.Speed * r.SpeedUp) >> 5);
            }
            else if (s.Speed > s.SpeedGoal)
            {
                s.Speed = Math.Max(s.SpeedGoal, (s.Speed * r.SpeedDown) >> 5);
            }
        }

        // The modes whose flight turns the body: to a point, diving, along, spinning.
        private static bool Steers(byte mode) =>
            mode == HunterState.ModePoint || mode == HunterState.ModeDive || mode == HunterState.ModeAlong;

        // the climb, halved within twice of it and halved again within it, at most the gap.
        private static int VerticalStep(int gap, int climb)
        {
            int distance = Math.Abs(gap);
            if (distance <= climb * 2)
            {
                climb /= 2;
            }

            if (distance <= climb)
            {
                climb /= 2;
            }

            int step = Math.Min(distance, climb);
            return gap > 0 ? step : -step;
        }

        private static int Clamp(int value, int cap) => value > cap ? cap : value < -cap ? -cap : value;

        private static int TowardZero(int value, int amount) => value > 0 ? Math.Max(0, value - amount) : Math.Min(0, value + amount);
    }
}
