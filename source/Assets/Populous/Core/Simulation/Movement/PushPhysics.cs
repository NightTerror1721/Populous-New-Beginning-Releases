using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// Push integration, every tick inside the locomotion (plan F7.13, D25).
    /// <para>
    /// The first is the external force's (then vy −= gravity); the second, in the air, takes the gravity off again, brings vx
    /// and vz toward 0 by the record's air friction (2), clamps to the record's caps (in the original: 192 / 512), moves by v
    /// again and tumbles the heading by 0x93; on the ground (landing first when it was in the air:
    /// <see cref="BodyFlags.Landed"/>, its vy kept for the fall's damage and sounds) it slows by the land or water friction on
    /// a walkable cell (28 / 72) after the slope's drag (<see cref="TerrainSampler.SlopeForce"/>), moves by v and faces its
    /// motion, and gets control back on a walkable cell once |v|² ≤ base² + base / 4: standing, to start its default activity
    /// again (<see cref="BodyFlags.Recovered"/>) unless it keeps it (<see cref="BodyFlags.KeepActivity"/>). A building's or
    /// blocking scenery's cell in its way bounces it (in the original: the speed across the crossed side negated); nothing else
    /// stops it: steep cells, no-access cells and the sea do not, so a body slides down a cliff until a walkable cell's
    /// friction stops it. No spin.
    /// </para>
    /// <para>
    /// Other movers (vessels, balloons): the position moves by the push every tick (move rules apply; a blocked push stops);
    /// once per turn the push loses the friction of the medium (the air's while it is in the air or flies), the spin turns the
    /// body (spread over the turn) and keeps 28/32 of itself (16/32 more on land), the balloon roll follows the spin (/4, cap
    /// 28,
    /// none under 41); a vertical push rises and falls back with the record's gravity and lands with a splash or dust (303).
    /// </para>
    /// </summary>
    public static class PushPhysics
    {
        internal static void Step(World world, MoveRules rules, in TerrainSampler ground, IMoverPool pool, int slot, ref MoverState m, SimContext context)
        {
            MovementStats stats = pool.Stats(slot);
            PushProfile push = stats.Profile.Push;
            if (push == null)
            {
                m.PushX = 0;
                m.PushY = 0;
                m.PushZ = 0;
                m.Spin = 0;
                return;
            }

            if (m.Body == BodyState.Carried)
            {
                return; // the whirlwind moves it
            }

            if (m.HasLostControl)
            {
                LostControl(world, rules, in ground, pool, slot, ref m, context, stats, push);
                return;
            }

            int ticks = stats.TicksPerTurn;
            int k = (int)((context.Tick + pool.TurnPhase(slot)) % ticks);
            ref EntityTransform transform = ref pool.Transform(slot);
            WorldCoord position = transform.Position;
            MapMetrics map = world.Map.Metrics;
            WorldCoord next = map.Wrap(position + WorldOffset.FromRaw(m.PushX, m.PushZ));
            // A vehicle flies where the push takes it, over land too: a boat thrown ashore lands there and is stranded.
            bool free = pool.IdAt(slot).Kind == EntityKind.Vehicle;
            if (!free && rules.Check(stats.Domain, stats.LayerIndex, true, position, next) != MoveBlock.None)
            {
                next = position;
                m.PushX = 0;
                m.PushZ = 0;
            }

            int groundHere = ground.HeightAt(next);
            bool onWater = groundHere <= 0;
            int altitude = transform.Altitude;
            int floor = Math.Max(0, groundHere); // the sea's surface or the land (in the original: altitude = max(altitude, ground))
            if (m.PushY != 0)
            {
                altitude += TurnSpread.Share(m.PushY, k, ticks);
                if (altitude <= floor && m.PushY < 0)
                {
                    altitude = floor;
                    m.PushY = 0;
                    context.Events.Emit(MovementEvents.Landed(context.Tick, pool.IdAt(slot), onWater));
                }
            }
            else if (stats.Profile.Height == HeightMode.Ground)
            {
                altitude = groundHere;
            }
            else if (stats.Profile.Height == HeightMode.SeaSurface)
            {
                altitude = floor; // sliding on the water or over the land it was thrown onto
            }

            m.BodyHeading = m.BodyHeading + TurnSpread.Share(m.Spin, k, ticks);
            if (k == 0)
            {
                bool inAir = stats.Profile.Height == HeightMode.Flight || m.PushY != 0;
                int friction = (inAir ? push.AirFriction : onWater ? push.WaterFriction : push.LandFriction) * (256 / ticks);
                m.PushX = (short)TowardZero(m.PushX, friction);
                m.PushZ = (short)TowardZero(m.PushZ, friction);
                if (m.PushY != 0)
                {
                    // At the top of the arc the speed may come to exactly 0: it falls from there (the original takes the
                    // gravity off every turn; a 0 here would leave it hanging in the air for good).
                    int vy = m.PushY - push.Gravity;
                    m.PushY = (short)(vy == 0 ? -1 : vy);
                }

                int spin = m.Spin * push.SpinDecay / 32;
                if (!onWater && stats.Profile.Height != HeightMode.Flight)
                {
                    spin = spin * push.LandSpinDecay / 32;
                }

                m.Spin = (short)spin;
                if (push.RollDivisor > 0)
                {
                    int roll = Math.Abs(m.Spin) < push.RollMinSpin ? 0 : Math.Min(Math.Abs(m.Spin) / push.RollDivisor, push.RollCap);
                    m.Roll = (short)(m.Spin < 0 ? -roll : roll);
                }
            }

            if (!m.IsMoving)
            {
                m.MoveHeading = m.BodyHeading;
            }

            pool.Move(slot, next, altitude, m.BodyHeading, context.Tick);
        }

        /// <summary>
        /// True when a mover at <paramref name="vx"/>, <paramref name="vz"/> (world units a half-step) is slow enough to get
        /// control back for base speed <paramref name="baseSpeed"/> (world units a turn): |v|² ≤ base² + base /
        /// <paramref name="divisor"/>.
        /// </summary>
        public static bool SlowEnough(int vx, int vz, int baseSpeed, int divisor)
        {
            int margin = divisor > 0 ? baseSpeed / divisor : 0;
            return ((long)vx * vx) + ((long)vz * vz) <= ((long)baseSpeed * baseSpeed) + margin;
        }

        // One tick of a person knocked off its feet (checked against the 1.5 by a per-turn log, 2026-11-28). A turn that
        // follows a push has two steps: the push's (clamp, move, gravity) then the lost-control one (gravity again in the air,
        // friction, clamp, move); every other turn of the flight has the lost-control step alone: one move and one gravity a
        // turn. Each move is spread over the ticks of its part of the turn.
        private static void LostControl(World world, MoveRules rules, in TerrainSampler ground, IMoverPool pool, int slot, ref MoverState m,
            SimContext context, MovementStats stats, PushProfile push)
        {
            LaunchRules launch = world.Definitions.Source.Behaviour.Launch;
            int ticks = Math.Max(1, stats.TicksPerTurn);
            int k = (int)((context.Tick + pool.TurnPhase(slot)) % ticks);
            if (BodyMachine.IsFresh(in m))
            {
                if (k != 0)
                {
                    return; // knocked down during its turn: it moves from its next turn on
                }

                BodyMachine.EndFresh(ref m);
            }

            if (k == 0 && BodyMachine.StartTurn(ref m))
            {
                ClampPush(ref m, push, 256 / ticks); // the external force's caps on the sum of the pushes
            }

            bool two = BodyMachine.IsTwoStep(in m);
            if (ticks == 1)
            {
                if (two)
                {
                    Move(world, rules, in ground, pool, slot, ref m, context, stats, 0, 1, launch.AirMove32);
                }

                SecondHalf(world, rules, in ground, pool, slot, ref m, context, stats, push, launch, two);
                if (m.HasLostControl)
                {
                    Move(world, rules, in ground, pool, slot, ref m, context, stats, 0, 1, launch.AirMove32);
                }

                return;
            }

            if (!two)
            {
                if (k == 0)
                {
                    SecondHalf(world, rules, in ground, pool, slot, ref m, context, stats, push, launch, false);
                    if (!m.HasLostControl)
                    {
                        return; // control back: its state moves it from here
                    }
                }

                Move(world, rules, in ground, pool, slot, ref m, context, stats, k, ticks, launch.AirMove32);
                return;
            }

            int half = ticks / 2;
            if (k == half)
            {
                SecondHalf(world, rules, in ground, pool, slot, ref m, context, stats, push, launch, true);
                if (!m.HasLostControl)
                {
                    return;
                }
            }

            bool first = k < half;
            int span = first ? half : ticks - half;
            int index = first ? k : k - half;
            Move(world, rules, in ground, pool, slot, ref m, context, stats, index, span, launch.AirMove32);
        }

        private static void ClampPush(ref MoverState m, PushProfile push, int perTick)
        {
            m.PushX = (short)Clamp(m.PushX, push.MaxAcross * perTick);
            m.PushZ = (short)Clamp(m.PushZ, push.MaxAcross * perTick);
            m.PushY = (short)Clamp(m.PushY, push.MaxVertical);
        }

        // The second half-step's update: gravity, then air or ground.
        private static void SecondHalf(World world, MoveRules rules, in TerrainSampler ground, IMoverPool pool, int slot, ref MoverState m,
            SimContext context, MovementStats stats, PushProfile push, LaunchRules launch, bool afterPush)
        {
            int ticks = Math.Max(1, stats.TicksPerTurn);
            int perTick = 256 / ticks;
            ref EntityTransform transform = ref pool.Transform(slot);
            WorldCoord position = transform.Position;
            int groundHere = ground.HeightAt(position);
            if (afterPush)
            {
                m.PushY = (short)(m.PushY - launch.Gravity); // the external force's gravity, after its move
            }
            if (groundHere < transform.Altitude)
            {
                BodyMachine.TakeOff(ref m); // its pose stays

                m.PushY = (short)Clamp(m.PushY - launch.Gravity, push.MaxVertical);
                m.PushX = (short)Clamp(TowardZero(m.PushX, push.AirFriction * perTick), push.MaxAcross * perTick);
                m.PushZ = (short)Clamp(TowardZero(m.PushZ, push.AirFriction * perTick), push.MaxAcross * perTick);
                m.BodyHeading = m.BodyHeading + launch.Tumble;
                m.MoveHeading = m.BodyHeading;
                return;
            }

            bool onWater = groundHere <= 0;
            if (m.Body == BodyState.Airborne)
            {
                BodyMachine.Land(ref m, (short)Clamp(m.PushY, short.MaxValue), context.Tick); // rolling
                context.Events.Emit(MovementEvents.Landed(context.Tick, pool.IdAt(slot), onWater));
            }

            // On the ground the original keeps the speed down, only limited, and the height is max(h + vy, ground): sliding
            // down a slope it stays on the ground instead of taking off again each step (and screaming each time).
            m.PushY = (short)Clamp(Math.Min(0, (int)m.PushY), push.MaxVertical);
            // The slope drags it downhill (before the friction): it slides until the ground levels.
            ground.SlopeForce(position, out int slopeX, out int slopeZ);
            m.PushX = (short)Clamp(m.PushX + (slopeX * perTick), short.MaxValue);
            m.PushZ = (short)Clamp(m.PushZ + (slopeZ * perTick), short.MaxValue);
            // The original's walk bitmap is by slope: the flat sea is walkable there, so a body down in the sea gets the water
            // friction (72) from its landing update and control back by speed, then drowns.
            bool walkable = onWater || rules.Check(stats.Domain, stats.LayerIndex, false, position, position) == MoveBlock.None;
            if (walkable)
            {
                int friction = (onWater ? push.WaterFriction : push.LandFriction) * perTick;
                m.PushX = (short)TowardZero(m.PushX, friction);
                m.PushZ = (short)TowardZero(m.PushZ, friction);
            }

            m.PushX = (short)Clamp(m.PushX, push.MaxAcross * perTick);
            m.PushZ = (short)Clamp(m.PushZ, push.MaxAcross * perTick);
            if (m.PushX != 0 || m.PushZ != 0)
            {
                m.MoveHeading = Angle.Atan2(m.PushX, m.PushZ); // heading = the direction of motion
                m.BodyHeading = m.MoveHeading;
            }

            int vx = m.PushX * ticks / 256;
            int vz = m.PushZ * ticks / 256;
            // Stopped on a cell it may not walk with no slope to move it on (a no-access cell) it would wait for ever: ours gives it
            // control back there at once.
            bool stuck = !walkable && m.PushX == 0 && m.PushZ == 0;
            if ((walkable && SlowEnough(vx, vz, stats.BaseSpeedPerTurn, launch.RecoverDivisor)) || stuck)
            {
                bool keep = BodyMachine.Recover(ref m, context.Tick);
                if (!keep)
                {
                    MovementOrders.Stop(world, pool.IdAt(slot), context.Tick);
                }

                m.PushX = 0;
                m.PushY = 0;
                m.PushZ = 0;
                m.Spin = 0;
            }
        }

        // Moves share index of span of a half-step (v: the push, a turn's worth of raw units, and vy height units); building
        // and blocking scenery cells bounce and nothing else blocks it. Stopping it on a steep cell or at the shore left it
        // rolling in place for ever: the slope gave it speed again every turn, so it never got slow enough to get control back.
        private static void Move(World world, MoveRules rules, in TerrainSampler ground, IMoverPool pool, int slot, ref MoverState m,
            SimContext context, MovementStats stats, int index, int span, int airMove32)
        {
            ref EntityTransform transform = ref pool.Transform(slot);
            WorldCoord position = transform.Position;
            MapMetrics map = world.Map.Metrics;
            int ticks = Math.Max(1, stats.TicksPerTurn);
            int altitude = transform.Altitude + TurnSpread.Share(m.PushY, index, span);
            bool inAir = altitude > ground.HeightAt(position);
            int share = inAir ? airMove32 : 32; // in the air its share of the speed across (LaunchRules.AirMove32)
            int dx = TurnSpread.Share(m.PushX * ticks * share / 32, index, span);
            int dz = TurnSpread.Share(m.PushZ * ticks * share / 32, index, span);

            WorldCoord next = map.Wrap(position + WorldOffset.FromRaw(dx, dz));
            int layer = stats.LayerIndex;
            if (rules.Bounces(layer, next) && !rules.Bounces(layer, position))
            {
                // out of the building or blocking scenery's cell, the speed across the side it crossed turned back. One already
                // inside such a cell (it was raised under it) moves out freely.
                WorldCoord acrossX = map.Wrap(position + WorldOffset.FromRaw(dx, 0));
                if (rules.Bounces(layer, acrossX))
                {
                    m.PushX = (short)-m.PushX;
                }
                else
                {
                    m.PushZ = (short)-m.PushZ;
                }

                next = position;
            }

            int floor = ground.HeightAt(next);
            if (altitude < floor)
            {
                altitude = floor;
            }

            pool.Move(slot, next, altitude, m.BodyHeading, context.Tick);
        }

        private static int TowardZero(int value, int amount) => value > 0 ? Math.Max(0, value - amount) : Math.Min(0, value + amount);

        private static int Clamp(int value, int cap) => value > cap ? cap : value < -cap ? -cap : value;
    }
}
