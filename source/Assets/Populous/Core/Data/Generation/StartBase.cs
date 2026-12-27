using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Scripts;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Lays out a tribe's start possessions round its start cell (plan F19.6 §9.3, shared by procedural and level maps): the
    /// shaman on the start; buildings first, biggest footprint first, on Chebyshev rings 5-16 cells out, by the game's own
    /// placement rules (PlacementRules): body cells on land with no open sea next to them, each within
    /// <see cref="MaxStep"/> (slopeLimit), off other placements and with no other footprint in their 3 × 3; margin cells off
    /// other footprints; coastal buildings need a sea-level cell on water; nothing on the reincarnation area; the door turned
    /// to the start. Then the units on the <see cref="StartFormation"/> cells left free, in its kind order. Complete
    /// buildings (not plans). A body avoids trees and scenery; the trees left on a margin are moved off afterwards (<see cref="StartClearing"/>).
    /// </summary>
    public static class StartBase
    {
        /// <summary>Nearest ring a building's anchor may take.</summary>
        public const int FirstRing = 5;

        /// <summary>Farthest ring.</summary>
        public const int LastRing = 16;

        /// <summary>Most height difference over one body cell's corners (game.json placement slopeLimit).</summary>
        public const int MaxStep = 160;

        // Cell marks in the shared "taken" array.
        private const byte Object = 1;
        private const byte Footprint = 2;

        /// <summary>Reincarnation area radius in cells (game.json reincarnation.areaCells), marked with each cell's neighbours.</summary>
        public const int SiteAreaCells = 3;

        /// <summary>The footprint of a building at a quarter turn, or null when unknown (then a 5 × 5 body).</summary>
        public delegate FootprintShape FootprintOf(string building, int quarter);

        /// <summary>A resolver over <paramref name="definitions"/> (null = every building a 5 × 5 body).</summary>
        public static FootprintOf Footprints(GameDefinitions definitions)
        {
            if (definitions == null)
            {
                return (building, quarter) => null;
            }

            return (building, quarter) =>
                definitions.TryGetBuilding(building, out BuildingDefinition b) && definitions.TryGetFootprint(b.Footprint, out FootprintDefinition f)
                    ? FootprintRotation.ShapeAt(f, quarter)
                    : null;
        }

        /// <summary>Cells a building's footprint takes at heading 0 (the plateau growth of procedural maps, §9.3).</summary>
        public static int Cells(FootprintOf footprints, string building)
        {
            FootprintShape shape = footprints?.Invoke(building, 0);
            return shape == null ? 25 : shape.Width * shape.Depth;
        }

        /// <summary>
        /// Places the shaman, <paramref name="buildings"/> and <paramref name="units"/> of <paramref name="tribe"/> round
        /// <paramref name="start"/>; returns how many buildings found no room. <paramref name="taken"/> (side², shared by all seats)
        /// marks cells already used and gets this tribe's cells.
        /// </summary>
        public static int Place(TribeId tribe, CellCoord start, TerrainHeights heights, IReadOnlyList<(string Kind, int Count)> units,
            IReadOnlyList<(string Kind, int Count)> buildings, FootprintOf footprints, byte[] taken, StageRandom draw,
            List<LevelPlacement> placements)
        {
            int side = heights.Side;
            placements.Add(Unit("shaman", tribe, start, draw));
            Mark(taken, side, start);

            // Biggest footprint first, kind order breaking ties (a stable insertion sort: a handful of kinds).
            var order = new List<(string Kind, int Count, int Cells)>();
            for (int i = 0; buildings != null && i < buildings.Count; i++)
            {
                if (buildings[i].Count > 0)
                {
                    var item = (buildings[i].Kind, buildings[i].Count, Cells(footprints, buildings[i].Kind));
                    int at = order.Count;
                    while (at > 0 && order[at - 1].Cells < item.Item3)
                    {
                        at--;
                    }

                    order.Insert(at, item);
                }
            }

            int missing = 0;
            foreach ((string kind, int count, int _) in order)
            {
                for (int n = 0; n < count; n++)
                {
                    if (!PlaceBuilding(tribe, start, heights, kind, footprints, taken, placements))
                    {
                        missing++;
                    }
                }
            }

            int people = 0;
            for (int i = 0; units != null && i < units.Count; i++)
            {
                people += Math.Max(0, units[i].Count);
            }

            List<CellCoord> cells = StartFormation.Cells(start, side, people, draw,
                cell => IsLand(heights, cell) && taken[(cell.Z * side) + cell.X] == 0);
            int next = 0;
            for (int k = 0; k < StartFormation.KindOrder.Count; k++)
            {
                string kind = StartFormation.KindOrder[k];
                for (int i = 0; units != null && i < units.Count; i++)
                {
                    if (!string.Equals(units[i].Kind, kind, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    for (int n = 0; n < units[i].Count; n++)
                    {
                        CellCoord cell = cells.Count > 0 ? cells[next % cells.Count] : start;
                        placements.Add(Unit(kind, tribe, cell, draw));
                        next++;
                    }
                }
            }

            for (int i = 0; i < next && i < cells.Count; i++)
            {
                Mark(taken, side, cells[i]);
            }

            return missing;
        }

        /// <summary>
        /// Marks the cell of every placement in <paramref name="placements"/> as taken (side² cells); a building takes its whole
        /// footprint (<paramref name="footprints"/>, 5 × 5 when unknown).
        /// </summary>
        public static byte[] Taken(IReadOnlyList<LevelPlacement> placements, int side, FootprintOf footprints)
        {
            var taken = new byte[side * side];
            for (int i = 0; placements != null && i < placements.Count; i++)
            {
                LevelPlacement placement = placements[i];
                WorldCoord p = placement.Position;
                var cell = new CellCoord(p.UnitsX / MapMetrics.UnitsPerCell, p.UnitsZ / MapMetrics.UnitsPerCell);
                if (placement.Kind == EntityKind.Building)
                {
                    int quarter = ((placement.Heading.Steps + (Angle.QuarterTurn / 2)) / Angle.QuarterTurn) & 3;
                    Claim(footprints?.Invoke(placement.DefinitionId, quarter), cell, side, taken);
                    continue;
                }

                Mark(taken, side, cell);
            }

            return taken;
        }

        /// <summary>True when a building's footprint lies on the cell (<see cref="Taken"/>).</summary>
        internal static bool IsFootprint(byte[] taken, int side, CellCoord c) => taken[(c.Z * side) + c.X] == Footprint;

        /// <summary>
        /// Puts a <paramref name="kind"/> (<paramref name="dx"/>, <paramref name="dz"/>) cells from <paramref name="start"/>, turned
        /// <paramref name="quarter"/> quarters, when it fits there.
        /// </summary>
        internal static bool TryPlaceAt(TribeId tribe, CellCoord start, int dx, int dz, int quarter, TerrainHeights heights, string kind,
            FootprintOf footprints, byte[] taken, List<LevelPlacement> placements)
        {
            int side = heights.Side;
            FootprintShape shape = footprints?.Invoke(kind, quarter);
            var anchor = new CellCoord(Wrap(start.X + dx, side), Wrap(start.Z + dz, side));
            if (!Fits(shape, anchor, dx, dz, heights, taken))
            {
                return false;
            }

            Claim(shape, anchor, side, taken);
            placements.Add(new LevelPlacement(EntityKind.Building, kind, tribe, Centre(anchor),
                Angle.FromSteps(quarter * Angle.QuarterTurn), 0, null, ScriptRef.None));
            return true;
        }

        /// <summary>
        /// Puts a <paramref name="kind"/> on the first anchor of the rings round <paramref name="start"/> where it fits;
        /// <paramref name="allowed"/> may refuse anchors (null = any).
        /// </summary>
        internal static bool PlaceBuilding(TribeId tribe, CellCoord start, TerrainHeights heights, string kind, FootprintOf footprints,
            byte[] taken, List<LevelPlacement> placements, Func<CellCoord, bool> allowed = null)
        {
            foreach ((int dx, int dz) in Rings())
            {
                if ((allowed == null || allowed(new CellCoord(Wrap(start.X + dx, heights.Side), Wrap(start.Z + dz, heights.Side))))
                    && TryPlaceAt(tribe, start, dx, dz, DoorToStart(dx, dz), heights, kind, footprints, taken, placements))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The offsets from the start an anchor may take, ring by ring, each clockwise from its north-west corner:
        /// deterministic, and every side gets its turn.
        /// </summary>
        internal static IEnumerable<(int X, int Z)> Rings()
        {
            for (int r = FirstRing; r <= LastRing; r++)
            {
                for (int step = 0; step < 8 * r; step++)
                {
                    yield return RingCell(r, step);
                }
            }
        }

        // The door (heading 0: towards −z; each quarter turns (x, z) → (z, −x)) towards the start from offset (dx, dz).
        internal static int DoorToStart(int dx, int dz)
        {
            if (Math.Abs(dz) >= Math.Abs(dx))
            {
                return dz > 0 ? 0 : 2;
            }

            return dx > 0 ? 1 : 3;
        }

        private static (int, int) RingCell(int r, int step)
        {
            int side = 2 * r;
            int leg = step / side, along = step % side;
            switch (leg)
            {
                case 0: return (-r + along, -r);
                case 1: return (r, -r + along);
                case 2: return (r - along, r);
                default: return (-r, r - along);
            }
        }

        private static bool Fits(FootprintShape shape, CellCoord anchor, int dx, int dz, TerrainHeights heights, byte[] taken)
        {
            int side = heights.Side;
            int width = shape?.Width ?? 5, depth = shape?.Depth ?? 5;
            int ax = shape?.Anchor.X ?? 2, az = shape?.Anchor.Z ?? 2;
            bool needsWater = false, water = false;
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    FootprintCellFlags flags = shape == null ? FootprintCellFlags.Body | FootprintCellFlags.Level : shape[x, z];
                    if (flags == FootprintCellFlags.None)
                    {
                        continue; // outside the shape
                    }

                    int ox = x - ax, oz = z - az;
                    if (OnSiteArea(dx + ox, dz + oz))
                    {
                        return false;
                    }

                    var cell = new CellCoord(Wrap(anchor.X + ox, side), Wrap(anchor.Z + oz, side));
                    if ((flags & FootprintCellFlags.SeaLevel) != 0)
                    {
                        needsWater = true;
                        water |= heights[cell.X, cell.Z] == 0;
                    }

                    if ((flags & FootprintCellFlags.Body) == 0)
                    {
                        if (taken[(cell.Z * side) + cell.X] == Footprint)
                        {
                            return false; // a margin may not lie on another building
                        }

                        continue;
                    }

                    if (taken[(cell.Z * side) + cell.X] != 0 || !IsLand(heights, cell) || Step(heights, cell) > MaxStep
                        || NearFootprint(taken, side, cell))
                    {
                        return false;
                    }

                    if ((flags & (FootprintCellFlags.Coast | FootprintCellFlags.SeaLevel)) == 0 && NearOpenSea(heights, cell))
                    {
                        return false;
                    }
                }
            }

            return !needsWater || water;
        }

        // A cell of the 3 × 3 round a body cell is not land for PlacementRules: it or a neighbour at its far corner is open
        // sea, i.e. every height point up to one cell round it is 0 (TerrainAnalysis: slope 0, ShoreShape).
        private static bool NearOpenSea(TerrainHeights heights, CellCoord c)
        {
            for (int z = -1; z <= 2; z++)
            {
                for (int x = -1; x <= 2; x++)
                {
                    if (IsOpenSea(heights, c.X + x, c.Z + z))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsOpenSea(TerrainHeights heights, int cellX, int cellZ)
        {
            int side = heights.Side;
            for (int z = -1; z <= 1; z++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    if (heights[Wrap(cellX + x, side), Wrap(cellZ + z, side)] > 0)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        // Another building's cells in the 3 × 3 round a body cell (as PlacementRules).
        private static bool NearFootprint(byte[] taken, int side, CellCoord c)
        {
            for (int z = -1; z <= 1; z++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    if (taken[(Wrap(c.Z + z, side) * side) + Wrap(c.X + x, side)] == Footprint)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // The footprint's cells (body and margin).
        private static void Claim(FootprintShape shape, CellCoord anchor, int side, byte[] taken)
        {
            int width = shape?.Width ?? 5, depth = shape?.Depth ?? 5;
            int ax = shape?.Anchor.X ?? 2, az = shape?.Anchor.Z ?? 2;
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (shape == null || shape[x, z] != FootprintCellFlags.None)
                    {
                        taken[(Wrap(anchor.Z + z - az, side) * side) + Wrap(anchor.X + x - ax, side)] = Footprint;
                    }
                }
            }
        }

        private static int Step(TerrainHeights h, CellCoord c)
        {
            int low = int.MaxValue, high = int.MinValue;
            Corners(h, c, ref low, ref high);
            return high - low;
        }

        private static void Corners(TerrainHeights h, CellCoord c, ref int low, ref int high)
        {
            int side = h.Side;
            int x1 = Wrap(c.X + 1, side), z1 = Wrap(c.Z + 1, side);
            int a = h[c.X, c.Z], b = h[x1, c.Z], d = h[c.X, z1], e = h[x1, z1];
            low = Math.Min(low, Math.Min(Math.Min(a, b), Math.Min(d, e)));
            high = Math.Max(high, Math.Max(Math.Max(a, b), Math.Max(d, e)));
        }

        /// <summary>True when offset (dx, dz) from the start is on the reincarnation area or next to it.</summary>
        public static bool OnSiteArea(int dx, int dz)
        {
            int limit = (SiteAreaCells * SiteAreaCells) + SiteAreaCells;
            for (int nz = -1; nz <= 1; nz++)
            {
                for (int nx = -1; nx <= 1; nx++)
                {
                    int x = dx + nx, z = dz + nz;
                    if ((x * x) + (z * z) <= limit)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>All four corner heights above the sea.</summary>
        public static bool IsLand(TerrainHeights h, CellCoord c)
        {
            int side = h.Side;
            int x1 = Wrap(c.X + 1, side), z1 = Wrap(c.Z + 1, side);
            return h[c.X, c.Z] > 0 && h[x1, c.Z] > 0 && h[c.X, z1] > 0 && h[x1, z1] > 0;
        }

        /// <summary>Marks one cell of <paramref name="taken"/> as used by an object.</summary>
        internal static void Mark(byte[] taken, int side, CellCoord c)
        {
            int i = (Wrap(c.Z, side) * side) + Wrap(c.X, side);
            if (taken[i] == 0)
            {
                taken[i] = Object;
            }
        }

        private static int Wrap(int v, int side) => ((v % side) + side) % side;

        /// <summary>The centre of a cell.</summary>
        internal static WorldCoord Centre(CellCoord c) =>
            WorldCoord.FromUnits((c.X * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2), (c.Z * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2));

        private static LevelPlacement Unit(string kind, TribeId tribe, CellCoord cell, StageRandom draw) =>
            new LevelPlacement(EntityKind.Unit, kind, tribe, Centre(cell), Angle.FromSteps(draw.NextInt(Angle.StepsPerTurn)), 0, null, ScriptRef.None);
    }
}
