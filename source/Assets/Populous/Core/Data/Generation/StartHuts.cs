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
    /// Finds the place of the hut each tribe of a generated map starts with, by the game's own placement rules
    /// (<see cref="StartBase"/>). In order, always where the tribe can walk to: the usual place; the nearest one that takes it; on an
    /// island too small for it, the place that lacks the fewest points of dry ground, which are raised from the sea. Cells are
    /// those of the finished level (shifted by the view origin). Deterministic.
    /// </summary>
    internal sealed class StartHuts
    {
        /// <summary>The building.</summary>
        public const string Hut = "hut";

        /// <summary>
        /// The usual place, in cells from the start: the 5 × 5 footprint stays off the reincarnation site's area (areaCells 3 and
        /// their neighbours round the shaman's cell).
        /// </summary>
        public const int UsualX = 6;

        /// <summary>The usual place, in cells from the start.</summary>
        public const int UsualZ = -6;

        /// <summary>
        /// The hut's footprint, the same at every quarter turn as far as the ground goes: a 3 × 3 body and its margin (the
        /// generator has no definitions; a test compares it with game.json).
        /// </summary>
        public static readonly FootprintShape Shape = MakeShape();

        // Height points across the body: 4, from one before the anchor.
        private const int BodyPoints = 4;

        // Most points round the body that are raised with it to join it to the tribe's land.
        private const int MostRound = 3;

        private readonly MapGenContext _context;
        private readonly CellCoord _origin;
        private readonly byte[] _taken;

        /// <summary>The huts of a map.</summary>
        /// <param name="context">The finished map.</param>
        /// <param name="origin">What the level shifts every cell by.</param>
        /// <param name="ground">The level's ground.</param>
        /// <param name="taken">side² marks of the cells no hut may take (<see cref="StartBase.Mark"/>); gets the huts'.</param>
        public StartHuts(MapGenContext context, CellCoord origin, TerrainHeights ground, byte[] taken)
        {
            _context = context;
            _origin = origin;
            _taken = taken;
            Ground = ground;
        }

        /// <summary>The level's ground, with what was raised for the huts so far.</summary>
        public TerrainHeights Ground { get; private set; }

        /// <summary>Adds the hut of <paramref name="tribe"/>, which starts at <paramref name="start"/>.</summary>
        public void Place(int seat, TribeId tribe, CellCoord start, List<LevelPlacement> placements)
        {
            if ((IsOwn(seat, start.X + UsualX, start.Z + UsualZ)
                    && StartBase.TryPlaceAt(tribe, start, UsualX, UsualZ, 0, Ground, Hut, Footprint, _taken, placements))
                || StartBase.PlaceBuilding(tribe, start, Ground, Hut, Footprint, _taken, placements, cell => IsOwn(seat, cell.X, cell.Z))
                || TryPlaceOnRaisedGround(seat, tribe, start, placements))
            {
                return;
            }

            // Nowhere at all: a tribe has its hut whatever the ground.
            int side = Ground.Side;
            var usual = new CellCoord(TorusMath.Wrap(start.X + UsualX, side), TorusMath.Wrap(start.Z + UsualZ, side));
            placements.Add(new LevelPlacement(EntityKind.Building, Hut, tribe, StartBase.Centre(usual), Angle.Zero, 0, null, ScriptRef.None));
        }

        private static FootprintShape Footprint(string building, int quarter) => Shape;

        // The least ground round the body first (none, when the body itself touches the tribe's land), then the fewest raised
        // points, then the nearest place.
        private bool TryPlaceOnRaisedGround(int seat, TribeId tribe, CellCoord start, List<LevelPlacement> placements)
        {
            for (int round = 0; round <= MostRound; round++)
            {
                int across = BodyPoints + (2 * round);
                for (int points = 1; points < across * across; points++)
                {
                    foreach ((int dx, int dz) in StartBase.Rings())
                    {
                        if (TryRaise(seat, start.X + dx - 1 - round, start.Z + dz - 1 - round, across, points, out TerrainHeights raised)
                            && StartBase.TryPlaceAt(tribe, start, dx, dz, StartBase.DoorToStart(dx, dz), raised, Hut, Footprint, _taken, placements))
                        {
                            Ground = raised;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        // Raises the sea points of the square of `across` × `across` points from (firstX, firstZ) to its lowest dry one, when they
        // are `points` and the square touches the tribe's land.
        private bool TryRaise(int seat, int firstX, int firstZ, int across, int points, out TerrainHeights raised)
        {
            raised = null;
            int side = Ground.Side;
            int sea = 0;
            int lowest = StartBase.MaxStep;
            bool isOwn = false;
            for (int i = 0; i < across * across; i++)
            {
                int x = TorusMath.Wrap(firstX + (i % across), side), z = TorusMath.Wrap(firstZ + (i / across), side);
                int height = Ground[x, z];
                if (height == 0)
                {
                    sea++;
                    continue;
                }

                lowest = Math.Min(lowest, height);
                isOwn |= IsOwn(seat, x, z);
            }

            if (sea != points || !isOwn)
            {
                return false;
            }

            ushort[] heights = Ground.Values.ToArray();
            for (int i = 0; i < across * across; i++)
            {
                int at = (TorusMath.Wrap(firstZ + (i / across), side) * side) + TorusMath.Wrap(firstX + (i % across), side);
                heights[at] = heights[at] == 0 ? (ushort)lowest : heights[at];
            }

            raised = new TerrainHeights(Ground.Size, heights);
            return true;
        }

        private bool IsOwn(int seat, int x, int z) => _context.Territory[_context.Index(x - _origin.X, z - _origin.Z)] == seat;

        private static FootprintShape MakeShape()
        {
            const int Side = 5;
            var cells = new FootprintCellFlags[Side * Side];
            for (int i = 0; i < cells.Length; i++)
            {
                int x = i % Side, z = i / Side;
                bool isBody = x > 0 && x < Side - 1 && z > 0 && z < Side - 1;
                cells[i] = isBody ? FootprintCellFlags.Body | FootprintCellFlags.Level : FootprintCellFlags.Clear;
            }

            return new FootprintShape(Side, Side, new CellCoord(Side / 2, Side / 2), default, default, default, null, cells);
        }
    }
}
