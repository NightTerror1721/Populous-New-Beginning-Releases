using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Vehicles;

namespace Populous.Simulation.Guard
{
    /// <summary>
    /// The shape of a guard ring this turn: a circle, drawn in on the sides where one of the three cells next to the post on
    /// that side cannot be stood on, so that the guards pass between the post and the obstacle.
    /// </summary>
    internal readonly struct GuardRing
    {
        /// <summary>The ring's radius on a blocked side, world units (0xe0: inside the post's own cell).</summary>
        public const int BlockedRadius = 224;

        private const int Quarter = Angle.StepsPerTurn / 4;

        private readonly int _radius;
        private readonly int _north;
        private readonly int _east;
        private readonly int _south;
        private readonly int _west;
        private readonly bool _round;

        private GuardRing(int radius, bool north, bool east, bool south, bool west)
        {
            _radius = radius;
            _north = north ? BlockedRadius : radius;
            _east = east ? BlockedRadius : radius;
            _south = south ? BlockedRadius : radius;
            _west = west ? BlockedRadius : radius;
            _round = !north && !east && !south && !west;
        }

        /// <summary>A ring on open ground.</summary>
        public static GuardRing Open(int radius) => new GuardRing(radius, false, false, false, false);

        /// <summary>The ring of <paramref name="radius"/> round <paramref name="post"/> on the ground as it is.</summary>
        public static GuardRing Around(World world, CellCoord post, int radius)
        {
            bool northWest = Blocked(world, post, -1, 1);
            bool northEast = Blocked(world, post, 1, 1);
            bool southWest = Blocked(world, post, -1, -1);
            bool southEast = Blocked(world, post, 1, -1);
            return new GuardRing(radius, northWest || northEast || Blocked(world, post, 0, 1), northEast || southEast || Blocked(world, post, 1, 0),
                southWest || southEast || Blocked(world, post, 0, -1), northWest || southWest || Blocked(world, post, -1, 0));
        }

        /// <summary>The ring's point at <paramref name="angle"/> (0 = +z, toward +x), from the post.</summary>
        public WorldOffset PointAt(Angle angle)
        {
            if (_round)
            {
                return WorldOffset.FromUnits(Along(angle.Sin(), _radius), Along(angle.Cos(), _radius));
            }

            // From one side's radius to the next one's over the quarter, never farther out than the drawn-in side.
            int quarter = angle.Steps / Quarter;
            int from = Side(quarter);
            int to = Side((quarter + 1) & 3);
            int radius = from + ((to - from) * (angle.Steps % Quarter) / Quarter);
            int x = Along(angle.Sin(), radius);
            int z = Along(angle.Cos(), radius);
            if (from != to)
            {
                int near = Math.Min(from, to);
                bool onX = to < from == ((quarter & 1) == 0); // the axis of the drawn-in side: x for east and west
                if (onX)
                {
                    x = Math.Max(-near, Math.Min(near, x));
                }
                else
                {
                    z = Math.Max(-near, Math.Min(near, z));
                }
            }

            return WorldOffset.FromUnits(x, z);
        }

        private int Side(int quarter)
        {
            switch (quarter)
            {
                case 0:
                    return _north;
                case 1:
                    return _east;
                case 2:
                    return _south;
                default:
                    return _west;
            }
        }

        private static int Along(Fixed32 part, int radius) => (int)(((long)radius * part.Raw) >> Fixed32.FractionBits);

        private static bool Blocked(World world, CellCoord post, int dx, int dz)
        {
            MapMetrics metrics = world.Map.Metrics;
            return !DisembarkPoint.IsStandable(world, metrics.CellCenter(metrics.WrapCell(post.X + dx, post.Z + dz)));
        }
    }
}
