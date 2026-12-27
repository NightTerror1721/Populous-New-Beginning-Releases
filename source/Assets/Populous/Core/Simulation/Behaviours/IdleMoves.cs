using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours
{
    /// <summary>Movement helpers shared by the idle activities (plan F8.4): random legs, standing, facing, being pushed.</summary>
    public static class IdleMoves
    {
        /// <summary>
        /// A leg along a random heading (one draw of a full turn) as far as the unit walks in <paramref name="turns"/>
        /// turns, an exact walk (the original's angle destination; an unwalkable end becomes the nearest walkable cell).
        /// </summary>
        public static void RandomLeg(in ActivityContext c, ref UnitData unit, int turns)
        {
            Angle heading = Angle.FromSteps(c.World.Rng.NextInt(Angle.StepsPerTurn));
            MovementStats stats = c.World.Definitions.UnitMovement(unit.Definition);
            long reach = (long)stats.BaseSpeed * c.TicksPerTurn * turns;
            var offset = WorldOffset.FromRaw((int)((heading.Sin().Raw * reach) >> 16), (int)((heading.Cos().Raw * reach) >> 16));
            WorldCoord goal = c.World.Map.Metrics.Wrap(unit.Transform.Position + offset);
            MovementOrders.Begin(c.World, c.Id, goal, c.Tick, exact: true);
        }

        /// <summary>Stops the unit where it stands (speed 0).</summary>
        public static void Stand(in ActivityContext c) => MovementOrders.Stop(c.World, c.Id, c.Tick);

        /// <summary>Turns the unit's body toward <paramref name="point"/> for <paramref name="turns"/> turns (nothing when it is on it).</summary>
        public static void FaceTowards(in ActivityContext c, in UnitData unit, WorldCoord point, int turns)
        {
            WorldOffset d = c.World.Map.Metrics.Offset(unit.Transform.Position, point);
            if (d.RawX != 0 || d.RawZ != 0)
            {
                MovementOrders.Face(c.World, c.Id, Angle.Atan2(d), turns);
            }
        }

        /// <summary>Counts a turn timer down; true when it reaches 0 (an expired timer stays 0).</summary>
        public static bool CountDown(ref ushort timer)
        {
            if (timer <= 1)
            {
                timer = 0;
                return true;
            }

            timer--;
            return false;
        }

        /// <summary>True while a push moves the unit (plan F7.13).</summary>
        public static bool IsPushed(in MoverState m) => m.PushX != 0 || m.PushZ != 0 || m.PushY != 0;

        /// <summary>The live position of <paramref name="target"/> (a unit, scenery or vehicle); false when it is gone.</summary>
        public static bool TryPosition(World world, Core.Identity.EntityId target, out WorldCoord position)
        {
            EntityRegistry entities = world.Entities;
            position = default;
            switch (target.Kind)
            {
                case Core.Identity.EntityKind.Unit:
                    if (!entities.Units.IsAlive(target) || entities.Units.IsDestroyRequested(target))
                    {
                        return false;
                    }

                    position = entities.Units.Get(target).Transform.Position;
                    return true;
                case Core.Identity.EntityKind.Scenery:
                    if (!entities.Scenery.IsAlive(target) || entities.Scenery.IsDestroyRequested(target))
                    {
                        return false;
                    }

                    position = entities.Scenery.Get(target).Transform.Position;
                    return true;
                case Core.Identity.EntityKind.Vehicle:
                    if (!entities.Vehicles.IsAlive(target) || entities.Vehicles.IsDestroyRequested(target))
                    {
                        return false;
                    }

                    position = entities.Vehicles.Get(target).Transform.Position;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>True when <paramref name="a"/> and <paramref name="b"/> are within <paramref name="units"/> on each axis.</summary>
        public static bool WithinBox(World world, WorldCoord a, WorldCoord b, int units)
        {
            WorldOffset d = world.Map.Metrics.Offset(a, b);
            long limit = (long)units << WorldCoord.SubUnitBits;
            return System.Math.Abs((long)d.RawX) <= limit && System.Math.Abs((long)d.RawZ) <= limit;
        }
    }
}
