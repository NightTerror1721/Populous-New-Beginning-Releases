using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Hunters
{
    /// <summary>
    /// A flying hunter's body (the original: the angel person is invisible). Its keyframe counter is not stepped here: the
    /// original advances it on the animation tick (in the original: +4 per tick, 30 ticks a second of real time in the 1.5,
    /// every drawn frame in the original, 48 wraps, still while the shape is held), not on the world update, so the view runs
    /// it (HunterBodiesView) from where the simulation says each pose starts (<see cref="HunterState.BodyFrame"/>,
    /// <see cref="HunterState.BodyPoseSets"/>). The hand point is the pose's point 6 turned by heading, pitch and roll. The
    /// pose, its change and hold, pitch, roll and size are state of the original's body thing, so they are the simulation's.
    /// </summary>
    internal static class HunterBody
    {
        /// <summary>The body as made: flying, counter 0, its own size.</summary>
        internal static void Start(ref HunterState s)
        {
            s.BodyPose = HunterState.PoseFly;
            s.BodyWant = HunterState.PoseFly;
            s.BodyStep = 0;
            SetPose(ref s, HunterState.PoseFly);
            s.PreviousBodyScale = s.BodyScale;
            s.Pitch = 0;
            s.Roll = 0;
            s.PreviousPitch = 0;
            s.PreviousRoll = 0;
            s.BodyGone = false;
        }

        /// <summary>The start of the hunter's turn: what the view slides from that the turn's sub-state changes (its size).</summary>
        internal static void BeginTurn(ref HunterState s)
        {
            s.PreviousBodyScale = s.BodyScale;
        }

        internal static void SetPose(ref HunterState s, byte pose)
        {
            s.BodyPose = pose;
            s.BodyFrame = 0;
            s.BodyPoseSets++; // a new pose's beat starts here (the view restarts its counter)
            s.BodyFrozen = false;
            s.BodyScale = -1;
        }

        /// <summary>
        /// One turn of the body after the flight: pose, pitch and roll (the keyframe counter is the view's).
        /// <paramref name="goalBefore"/> = the speed goal at the flight's start; <paramref name="alongTurn"/> = flying along a
        /// heading it is not on yet (mode 4), turning <paramref name="alongSign"/>.
        /// </summary>
        internal static void Turn(ref HunterState s, HunterRules r, int goalBefore, bool alongTurn, int alongSign)
        {
            s.PreviousPitch = s.Pitch;
            s.PreviousRoll = s.Roll;
            bool dive = s.Mode == HunterState.ModeDive;
            bool carry = s.Sub == HunterState.Attack && s.Phase == 2;
            byte want = s.Sub != HunterState.Fade && s.Sub != HunterState.End && (dive || carry) ? HunterState.PoseDive : HunterState.PoseFly;
            Change(ref s, want, r);

            bool level = s.Mode == HunterState.ModeHover || s.Mode == HunterState.ModeDrift || s.Mode == HunterState.ModeStill
                || (s.Flags & HunterFlags.Backwards) != 0;
            int pitch = 0;
            int pitchRate = r.PitchSettle;
            if (!level && !dive && !carry && s.Speed < goalBefore)
            {
                int deficit = r.PitchSpan;
                if (goalBefore / r.PitchSlowDivisor < s.Speed)
                {
                    deficit = goalBefore - s.Speed;
                }

                deficit = deficit < 0 ? 0 : deficit > r.PitchSpan ? r.PitchSpan : deficit;
                pitch = deficit * r.PitchMax / r.PitchSpan;
                pitchRate = r.PitchRate;
            }

            s.Pitch = Ease(s.Pitch, pitch, pitchRate);
            int roll = 0;
            if ((!level && !dive) || alongTurn)
            {
                int amount;
                int sign;
                if (alongTurn)
                {
                    amount = r.RollAlong;
                    sign = alongSign;
                }
                else
                {
                    amount = Distance(s.Body, s.MoveHeading);
                    sign = 0;
                    if (amount > r.RollTurnMin)
                    {
                        amount /= r.RollTurnDivisor;
                        sign = SignOf(s.Body, s.MoveHeading);
                    }
                }

                if (amount > r.RollMax)
                {
                    amount = r.RollMax;
                }

                roll = sign * amount;
            }

            s.Roll = Ease(s.Roll, roll, r.RollRate);
        }

        internal static void Change(ref HunterState s, byte want, HunterRules r)
        {
            if (s.BodyPose != want)
            {
                s.BodyWant = want;
            }

            if (s.BodyWant == s.BodyPose)
            {
                return;
            }

            bool done;
            if (s.BodyWant == HunterState.PoseDive)
            {
                done = s.BodyStep > r.BodyMorphSteps - 1;
                if (!done)
                {
                    s.BodyStep++;
                }
            }
            else
            {
                done = s.BodyStep < 1;
                if (!done)
                {
                    s.BodyStep--;
                }
            }

            if (done)
            {
                SetPose(ref s, s.BodyWant);
                return;
            }

            s.BodyFrozen = true;
        }

        /// <summary>
        /// The statue's pose: flying, its counter at the keyframe 0x4a stands for, the shape held there.
        /// </summary>
        internal static void HoldStatue(ref HunterState s, HunterRules r)
        {
            SetPose(ref s, HunterState.PoseFly);
            s.BodyWant = HunterState.PoseFly;
            s.BodyStep = 0;
            s.BodyFrame = (short)r.StatueFrame;
            s.BodyFrozen = true;
        }

        /// <summary>Freed from the statue (the morph off): it beats its wings on from 0x4a.</summary>
        internal static void ReleaseStatue(ref HunterState s, HunterRules r)
        {
            SetPose(ref s, HunterState.PoseFly);
            s.BodyWant = HunterState.PoseFly;
            s.BodyStep = 0;
            s.BodyFrame = (short)r.StatueFrame;
        }

        /// <summary>
        /// The hand point: the pose's point 6 at the body's size (its own while appearing or fading), turned by pitch, roll and
        /// heading (<see cref="ThingMatrix.Oriented"/>), x and z doubled into world units, y added to the altitude. False when
        /// the unit has no body (then the unit's own point).
        /// </summary>
        internal static bool HandPoint(World world, EntityId id, in HunterState s, out WorldCoord at, out int altitude)
        {
            ref UnitData unit = ref world.Entities.Units.Get(id);
            at = unit.Transform.Position;
            altitude = unit.Transform.Altitude;
            UnitBody body = world.Definitions.Source.Units[unit.Definition.Value].Body;
            if (body == null)
            {
                return false;
            }

            int scale = s.BodyScale >= 0 ? s.BodyScale : body.Scale;
            int px = (body.HoldX(s.BodyPose) * scale) >> 8;
            int py = (body.HoldY(s.BodyPose) * scale) >> 8;
            int pz = (body.HoldZ(s.BodyPose) * scale) >> 8;
            ThingMatrix m = ThingMatrix.Oriented(s.Body, s.Pitch, s.Roll);
            int dx = (short)m.X(px, py, pz) * 2;
            int dz = (short)m.Z(px, py, pz) * 2;
            at = world.Map.Metrics.Wrap(WorldCoord.FromUnits(at.UnitsX + dx, at.UnitsZ + dz));
            altitude += m.Y(px, py, pz);
            return true;
        }

        /// <summary>
        /// from <paramref name="current"/> toward <paramref name="goal"/> by at most <paramref name="rate"/>, the short way
        /// round (masked to a turn unless it arrives). As the original, a signed goal (a roll left) against a masked current
        /// more than a turn away snaps to the goal (the distance goes negative): kept, it is what the original does.
        /// </summary>
        internal static int Ease(int current, int goal, int rate)
        {
            int d = goal - current;
            int distance = d < 0 ? -d : d;
            if (distance > Angle.HalfTurn)
            {
                distance = Angle.StepsPerTurn - distance;
            }

            int sign = 0;
            if (d != 0)
            {
                int wrapped = d;
                if ((d < 0 ? -d : d) > Angle.HalfTurn)
                {
                    wrapped = d < 0 ? d + Angle.StepsPerTurn : d - Angle.StepsPerTurn;
                }

                sign = wrapped < 0 ? -1 : 1;
            }

            return rate < distance ? ((sign * rate) + current) & Angle.StepMask : goal;
        }

        // the angle between two headings (0 … 0x400).
        private static int Distance(int a, int b)
        {
            int d = (short)a - (short)b;
            d = d < 0 ? -d : d;
            return d > Angle.HalfTurn ? Angle.StepsPerTurn - d : d;
        }

        /// <summary>the sign of <paramref name="a"/> − <paramref name="b"/> the short way round (0 when equal).</summary>
        internal static int SignOf(int a, int b)
        {
            int d = a - b;
            if (d == 0)
            {
                return 0;
            }

            if ((d < 0 ? -d : d) > Angle.HalfTurn)
            {
                d = d < 0 ? d + Angle.StepsPerTurn : d - Angle.StepsPerTurn;
            }

            return d < 0 ? -1 : 1;
        }
    }
}
