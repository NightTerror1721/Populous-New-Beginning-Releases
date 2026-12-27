using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Selection
{
    /// <summary>
    /// A selection box on the ground: a rectangle aligned with a heading, from the corner where the drag started along the
    /// heading's right axis <c>(cos h, −sin h)</c> and forward axis <c>(sin h, cos h)</c>, the simulation's own convention (a
    /// heading moves <c>x += sin</c>, <c>z += cos</c>). The sides are signed (a drag can go either way) and in world units.
    /// Integer only, so every machine and every replay select the same units.
    /// </summary>
    /// <remarks>
    /// Containment is tested from the box's centre with the shortest wrapped offset, so a box may cross the map's edge.
    /// That needs the half-diagonal under half the world, which <see cref="FromDrag"/> keeps by clamping each side to
    /// half the world whatever the rule says.
    /// </remarks>
    public readonly struct GroundBox
    {
        private const int TrigShift = Fixed32.FractionBits;
        private const int RawPerUnit = WorldCoord.SubUnitsPerUnit;

        private readonly WorldCoord _centre;

        private GroundBox(WorldCoord corner, Angle heading, int sideRight, int sideForward)
        {
            Corner = corner;
            Heading = heading;
            SideRight = sideRight;
            SideForward = sideForward;
            long cos = heading.Cos().Raw;
            long sin = heading.Sin().Raw;
            long right = (long)sideRight * RawPerUnit;
            long forward = (long)sideForward * RawPerUnit;
            _centre = corner + WorldOffset.FromRaw(
                (int)(((right * cos) + (forward * sin)) >> (TrigShift + 1)),
                (int)(((forward * cos) - (right * sin)) >> (TrigShift + 1)));
        }

        /// <summary>Where the drag started (wrapped).</summary>
        public WorldCoord Corner { get; }

        /// <summary>The heading the box is aligned with (the camera's when the box was drawn).</summary>
        public Angle Heading { get; }

        /// <summary>Signed length along the right axis, world units.</summary>
        public int SideRight { get; }

        /// <summary>Signed length along the forward axis, world units.</summary>
        public int SideForward { get; }

        /// <summary>
        /// The box of a drag from <paramref name="corner"/> by <paramref name="diagonal"/> (to the current ground point),
        /// aligned with <paramref name="heading"/>: the diagonal is projected on the heading's axes and each side clamped to
        /// ±<paramref name="maxSideUnits"/> (0 = no limit) and to half the world.
        /// </summary>
        public static GroundBox FromDrag(WorldCoord corner, WorldOffset diagonal, Angle heading, int maxSideUnits, in MapMetrics metrics)
        {
            long cos = heading.Cos().Raw;
            long sin = heading.Sin().Raw;
            long right = ((diagonal.RawX * cos) - (diagonal.RawZ * sin)) >> TrigShift;
            long forward = ((diagonal.RawX * sin) + (diagonal.RawZ * cos)) >> TrigShift;
            int limit = metrics.WorldUnits / 2;
            if (maxSideUnits > 0 && maxSideUnits < limit)
            {
                limit = maxSideUnits;
            }

            return new GroundBox(metrics.Wrap(corner), heading, Clamp(right / RawPerUnit, limit), Clamp(forward / RawPerUnit, limit));
        }

        /// <summary>True when <paramref name="position"/> lies inside the box, edges included (wrapped around the map).</summary>
        public bool Contains(WorldCoord position, in MapMetrics metrics)
        {
            WorldOffset offset = metrics.Offset(_centre, position);
            long cos = Heading.Cos().Raw;
            long sin = Heading.Sin().Raw;
            long along = ((offset.RawX * cos) - (offset.RawZ * sin)) >> TrigShift;
            long across = ((offset.RawX * sin) + (offset.RawZ * cos)) >> TrigShift;
            return 2 * Abs(along) <= Abs(SideRight) * (long)RawPerUnit && 2 * Abs(across) <= Abs(SideForward) * (long)RawPerUnit;
        }

        /// <summary>
        /// The cells of the box's bounding square, with one unit of margin for rounding (may cross the wrapped edge; at most
        /// the whole map). Every unit the box contains stands in one of them.
        /// </summary>
        public CellRegion BoundingCells(in MapMetrics metrics)
        {
            long cos = Heading.Cos().Raw;
            long sin = Heading.Sin().Raw;
            long right = (long)SideRight * RawPerUnit;
            long forward = (long)SideForward * RawPerUnit;
            long rightX = (right * cos) >> TrigShift;
            long rightZ = -((right * sin) >> TrigShift);
            long forwardX = (forward * sin) >> TrigShift;
            long forwardZ = (forward * cos) >> TrigShift;
            long minX = Min(0, rightX, forwardX, rightX + forwardX) - RawPerUnit;
            long maxX = Max(0, rightX, forwardX, rightX + forwardX) + RawPerUnit;
            long minZ = Min(0, rightZ, forwardZ, rightZ + forwardZ) - RawPerUnit;
            long maxZ = Max(0, rightZ, forwardZ, rightZ + forwardZ) + RawPerUnit;
            const int shift = MapMetrics.SubUnitsPerCellShift;
            long cellX = (Corner.RawX + minX) >> shift;
            long cellZ = (Corner.RawZ + minZ) >> shift;
            long width = ((Corner.RawX + maxX) >> shift) - cellX + 1;
            long height = ((Corner.RawZ + maxZ) >> shift) - cellZ + 1;
            return new CellRegion(new CellCoord((int)cellX, (int)cellZ), (int)width, (int)height, metrics);
        }

        /// <summary>"corner … sides R×F at heading" (allocates; debug only).</summary>
        public override string ToString() => Corner + " " + SideRight + "x" + SideForward + " at " + Heading;

        private static int Clamp(long value, int limit) => value > limit ? limit : value < -limit ? -limit : (int)value;

        private static long Abs(long value) => value < 0 ? -value : value;

        private static long Min(long a, long b, long c, long d)
        {
            long ab = a < b ? a : b;
            long cd = c < d ? c : d;
            return ab < cd ? ab : cd;
        }

        private static long Max(long a, long b, long c, long d)
        {
            long ab = a > b ? a : b;
            long cd = c > d ? c : d;
            return ab > cd ? ab : cd;
        }
    }
}
