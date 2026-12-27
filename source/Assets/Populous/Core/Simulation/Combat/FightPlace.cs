using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Buildings;
using Populous.Simulation.Movement;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// Keeps a fight's centre on open ground. A centre on a building's body moves to that building's door. When the fight
    /// forms, and every <c>reangleEveryTurns</c> after, a centre that does not fit moves to the first cell centre that does,
    /// searching rings 0 … <see cref="SearchRings"/> round it, each ring from the fight's own heading. A point fits when its
    /// cell is plain land with no building and no no-access flag, no other fight stands on it, and the four points
    /// <see cref="ClearanceUnits"/> round it at the fight's heading + quarter turns can be walked on and are off buildings. No
    /// allocation.
    /// </summary>
    public static class FightPlace
    {
        /// <summary>Rings searched round the centre's cell.</summary>
        public const int SearchRings = 8;

        /// <summary>The clearance round a centre, world units.</summary>
        public const int ClearanceUnits = 180;

        // The cells of rings 0 … SearchRings, as data/MWSEARCH.DAT holds them (read 2026-12-01): ring r = the cells with ⌊√(dx²
        // + dz²)⌋ = r, each ring by heading from +z (0, r) turning toward +x. Built here from that rule, compared exactly (no
        // rounding) so it matches the file point for point.
        private static readonly short[] RingX;
        private static readonly short[] RingZ;
        private static readonly int[] RingStart;

        static FightPlace()
        {
            int side = (2 * SearchRings) + 1;
            var keys = new int[side * side];
            var xs = new short[side * side];
            var zs = new short[side * side];
            int n = 0;
            for (int dz = -SearchRings; dz <= SearchRings; dz++)
            {
                for (int dx = -SearchRings; dx <= SearchRings; dx++)
                {
                    int ring = (int)IntMath.Sqrt((ulong)((dx * dx) + (dz * dz)));
                    if (ring > SearchRings)
                    {
                        continue;
                    }

                    keys[n] = ring;
                    xs[n] = (short)dx;
                    zs[n] = (short)dz;
                    n++;
                }
            }

            var order = new int[n];
            for (int i = 0; i < n; i++)
            {
                order[i] = i;
            }

            Array.Sort(order, (a, b) => Compare(keys[a], xs[a], zs[a], keys[b], xs[b], zs[b]));
            var sortKeys = new long[n];
            for (int i = 0; i < n; i++)
            {
                sortKeys[i] = (long)keys[order[i]] << 32;
            }

            RingX = new short[n];
            RingZ = new short[n];
            RingStart = new int[SearchRings + 2];
            for (int i = 0; i < n; i++)
            {
                RingX[i] = xs[order[i]];
                RingZ[i] = zs[order[i]];
            }

            int at = 0;
            for (int r = 0; r <= SearchRings + 1; r++)
            {
                while (at < n && (sortKeys[at] >> 32) < r)
                {
                    at++;
                }

                RingStart[r] = at;
            }
        }

        /// <summary>Cells in search ring <paramref name="ring"/> (0 … <see cref="SearchRings"/>).</summary>
        public static int RingCount(int ring) => RingStart[ring + 1] - RingStart[ring];

        /// <summary>Cell <paramref name="index"/> of search ring <paramref name="ring"/>, as an offset in cells.</summary>
        public static CellCoord RingCell(int ring, int index) => new CellCoord(RingX[RingStart[ring] + index], RingZ[RingStart[ring] + index]);

        // Ring first, then heading from +z toward +x, exactly: the half-plane x > 0 (or x = 0, z > 0) first, then the cross product.
        private static int Compare(long ringA, int ax, int az, long ringB, int bx, int bz)
        {
            if (ringA != ringB)
            {
                return ringA < ringB ? -1 : 1;
            }

            int halfA = ax > 0 || (ax == 0 && az > 0) ? 0 : 1;
            int halfB = bx > 0 || (bx == 0 && bz > 0) ? 0 : 1;
            if (halfA != halfB)
            {
                return halfA - halfB;
            }

            int cross = (az * bx) - (ax * bz);
            return cross > 0 ? -1 : cross < 0 ? 1 : 0;
        }

        /// <summary>
        /// Moves <paramref name="fight"/>'s centre off a building (always) and, when <paramref name="search"/>, onto a point that
        /// fits.
        /// </summary>
        public static void Relocate(World world, int fight, bool search)
        {
            ref Fight f = ref world.Fights.Get(fight);
            MapMetrics metrics = world.Map.Metrics;
            CellCoord cell = metrics.CellOf(f.Centre);
            if (world.Footprints.TryGetBuilding(cell, out int slot) && world.Entities.Buildings.IsAliveSlot(slot))
            {
                f.Centre = BuildingPoints.Door(world.Definitions, metrics, in world.Entities.Buildings.AtSlot(slot));
            }

            if (!search || Fits(world, fight, f.Centre))
            {
                return;
            }

            CellCoord home = metrics.CellOf(f.Centre);
            for (int r = 0; r <= SearchRings; r++)
            {
                int first = RingStart[r];
                int count = RingStart[r + 1] - first;
                int start = (int)(((long)(f.Angle & Angle.StepMask) * count) >> 11);
                for (int k = 0; k < count; k++)
                {
                    int i = first + ((start + k) % count);
                    WorldCoord p = metrics.CellCenter(new CellCoord(home.X + RingX[i], home.Z + RingZ[i]));
                    if (Fits(world, fight, p))
                    {
                        world.Fights.Get(fight).Centre = p;
                        return;
                    }
                }
            }
        }

        // plain land, no building, no other fight on the cell, and the four clearance points walkable and off any building.
        private static bool Fits(World world, int fight, WorldCoord p)
        {
            MapMetrics metrics = world.Map.Metrics;
            CellCoord cell = metrics.CellOf(p);
            ref readonly CellTerrain terrain = ref world.Map.Cells[cell];
            if ((terrain.Flags & CellTerrainFlags.NoAccess) != 0
                || ShoreShapes.ClassOf(terrain.Shore) != TerrainClass.Land
                || OnBuilding(world, cell))
            {
                return false;
            }

            FightStore store = world.Fights;
            for (int other = 0; other < store.Capacity; other++)
            {
                if (other != fight && store.IsActive(other) && metrics.CellOf(store.Get(other).Centre) == cell)
                {
                    return false;
                }
            }

            ref Fight f = ref store.Get(fight);
            EntityId walker = f.Count > 0 ? store.Slot(fight, 0).Unit : EntityId.None;
            IMoverPool pool = null;
            int mover = 0;
            bool walks = !walker.IsNone && world.Movers.TryGet(walker, out pool, out mover);
            Definitions.MovementStats stats = default;
            if (walks)
            {
                stats = pool.Stats(mover);
            }

            var rules = new MoveRules(world.Navigation, new TerrainSampler(world.Map));
            for (int i = 0; i < 4; i++)
            {
                Angle heading = Angle.FromSteps(f.Angle + (i * Angle.QuarterTurn));
                WorldCoord q = metrics.Wrap(p + WorldOffset.FromHeading(heading, Fixed32.FromInt(ClearanceUnits)));
                if (OnBuilding(world, metrics.CellOf(q)) || (walks && rules.Check(stats.Domain, stats.LayerIndex, false, q, q) != MoveBlock.None))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool OnBuilding(World world, CellCoord cell) =>
            (world.Map.Cells[cell].Flags & CellTerrainFlags.Structure) != 0
            || (world.Footprints.TryGetBuilding(cell, out int slot) && world.Entities.Buildings.IsAliveSlot(slot));
    }
}
