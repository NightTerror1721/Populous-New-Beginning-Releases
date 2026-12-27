using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// The one entry point for pushing a mover (plan F7.13, D25): spells, blasts and the whirlwind (F10/F11) and
    /// <c>debug.push</c> call it. The push is clamped to the profile's caps. A person is knocked off its feet, in the air at
    /// once when it is above the ground, and its flight is recorded for its landing (<see cref="Hazards.Falls"/>); it tumbles
    /// (<see cref="PushPhysics"/>), it does not spin. A vehicle's hit sets a spin of max(|vx|, |vz|) × SpinScale / MaxAcross +
    /// rand(SpinRandom) with a random sign.
    /// </summary>
    public static class MoverPush
    {
        /// <summary>Pushes <paramref name="id"/> by (vx, vz) world units per turn and vy height units per turn. False when it cannot be pushed.</summary>
        public static bool Apply(World world, EntityId id, int vx, int vy, int vz)
        {
            if (!world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                return false;
            }

            MovementStats stats = pool.Stats(slot);
            PushProfile push = stats.Profile.Push;
            if (push == null)
            {
                return false;
            }

            vx = Clamp(vx, push.MaxAcross);
            vz = Clamp(vz, push.MaxAcross);
            vy = Clamp(vy, push.MaxVertical);
            ref MoverState m = ref pool.Mover(slot);
            int perTick = 256 / stats.TicksPerTurn;
            m.PushX = (short)Clamp(m.PushX + (vx * perTick), short.MaxValue);
            m.PushZ = (short)Clamp(m.PushZ + (vz * perTick), short.MaxValue);
            m.PushY = (short)Clamp(m.PushY + vy, short.MaxValue);
            EntityId pushed = pool.IdAt(slot);
            if (pushed.Kind == EntityKind.Unit)
            {
                ref Entities.EntityTransform at = ref pool.Transform(slot);
                bool aboveGround = new Terrain.TerrainSampler(world.Map).HeightAt(at.Position) < at.Altitude;
                BodyMachine.KnockDown(ref m, aboveGround, world.KnockDown.KeepsActivity(pushed), world.Tick);
                m.Spin = 0;
                world.Falls.Launch(id);
                return true;
            }

            int across = Math.Max(Math.Abs(vx), Math.Abs(vz));
            int spin = (push.MaxAcross == 0 ? 0 : across * push.SpinScale / push.MaxAcross) + world.Rng.NextInt(push.SpinRandom + 1);
            m.Spin = (short)Clamp(world.Rng.NextBool() ? spin : -spin, short.MaxValue);
            return true;
        }

        /// <summary>
        /// A person jumps off a vehicle: <paramref name="speed"/> along <paramref name="heading"/> and <paramref name="up"/>
        /// upward, through the push physics (the profile's caps), off its feet until it lands and slows (its activity starts
        /// again then), with no fall recorded (the jump is not a fall). False when it cannot be pushed.
        /// </summary>
        public static bool Jump(World world, EntityId id, Core.Mathematics.Angle heading, int speed, int up)
        {
            if (id.Kind != EntityKind.Unit || !world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                return false;
            }

            MovementStats stats = pool.Stats(slot);
            PushProfile push = stats.Profile.Push;
            if (push == null)
            {
                return false;
            }

            int vx = Clamp((int)(((long)heading.Sin().Raw * speed) >> 16), push.MaxAcross);
            int vz = Clamp((int)(((long)heading.Cos().Raw * speed) >> 16), push.MaxAcross);
            ref MoverState m = ref pool.Mover(slot);
            int perTick = 256 / stats.TicksPerTurn;
            m.PushX = (short)Clamp(vx * perTick, short.MaxValue);
            m.PushZ = (short)Clamp(vz * perTick, short.MaxValue);
            m.PushY = (short)Clamp(up, push.MaxVertical);
            ref Entities.EntityTransform at = ref pool.Transform(slot);
            bool aboveGround = new Terrain.TerrainSampler(world.Map).HeightAt(at.Position) < at.Altitude;
            BodyMachine.KnockDown(ref m, aboveGround, false, world.Tick);
            m.Spin = 0;
            return true;
        }

        /// <summary>
        /// Lifts <paramref name="id"/> <paramref name="height"/> units off the ground at once and lets the push gravity bring
        /// it back (the shaman's hop at a launch); no spin, no sideways push. False when it cannot be pushed.
        /// </summary>
        public static bool Hop(World world, EntityId id, int height)
        {
            if (height <= 0 || !world.Movers.TryGet(id, out IMoverPool pool, out int slot) || pool.Stats(slot).Profile.Push == null)
            {
                return false;
            }

            pool.Transform(slot).Altitude += height;
            ref MoverState m = ref pool.Mover(slot);
            m.PushY = (short)Math.Min((int)m.PushY, -1); // falling: gravity takes over from the next turn
            return true;
        }

        private static int Clamp(int value, int cap) => value > cap ? cap : value < -cap ? -cap : value;
    }
}
