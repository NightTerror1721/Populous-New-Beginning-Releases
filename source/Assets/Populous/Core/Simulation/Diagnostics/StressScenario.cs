using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Scripts;

namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// The level of a benchmark match (plan F18.1 P0), built from a <see cref="StressSpec"/> alone, so every run of the
    /// same spec plays the same match. Two allied sides face each other: the first half of the tribes in a west column of
    /// villages, the rest in an east column, a no-man's land between them. Each village is a square of people (half
    /// braves, half warriors, one shaman) with its huts in rows behind it, away from the enemy. The land is gentle value
    /// noise, flat under the villages and huts; a few trees stand outside them.
    /// </summary>
    public sealed class StressScenario
    {
        /// <summary>The world every benchmark level uses (the one of campaign level 25).</summary>
        public const string WorldId = "original/violet-void";

        /// <summary>Ground height of the villages; the noise goes ± <see cref="ReliefAmplitude"/> around it.</summary>
        public const int BaseHeight = 256;

        /// <summary>Largest height difference of the relief from <see cref="BaseHeight"/>.</summary>
        public const int ReliefAmplitude = 40;

        /// <summary>Cells between the lattice points of the relief noise.</summary>
        public const int ReliefCell = 16;

        /// <summary>People per cell the villages aim for (more when the village would not fit).</summary>
        public const int PeoplePerCell = 4;

        /// <summary>Cells between hut rows and columns (a hut and its door fit in 3).</summary>
        public const int HutSpacing = 4;

        /// <summary>One tree per this many people, outside the villages.</summary>
        public const int PeoplePerTree = 10;

        private readonly CellCoord[] _villages;
        private readonly int _halfWidth;

        /// <summary>The level of <paramref name="spec"/>.</summary>
        public StressScenario(StressSpec spec)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            int side = (int)spec.Size;
            int west = (spec.Tribes + 1) / 2;
            int east = spec.Tribes - west;
            int rows = Math.Max(west, east);
            _villages = new CellCoord[spec.Tribes];
            for (int i = 0; i < spec.Tribes; i++)
            {
                bool isWest = i < west;
                int row = isWest ? i : i - west;
                int count = isWest ? west : east;
                _villages[i] = new CellCoord(isWest ? (side * 3) / 8 : (side * 5) / 8, ((2 * row) + 1) * side / (2 * count));
            }

            // Villages are squares of 2h + 1 cells: wide enough for the people at PeoplePerCell, never wider than the room
            // left by the other villages and the no-man's land (a quarter of the side), denser if they must.
            int most = spec.UnitsOf(0);
            int room = Math.Max(1, Math.Min((side / 8) - 2, (side / (2 * rows)) - 2));
            int cells = (most + PeoplePerCell - 1) / PeoplePerCell;
            int span = (int)IntMath.Sqrt((ulong)cells);
            span += span * span < cells ? 1 : 0;
            _halfWidth = Math.Max(1, Math.Min(room, span / 2));
            int width = (2 * _halfWidth) + 1;
            Density = Math.Max(PeoplePerCell, (most + (width * width) - 1) / (width * width));

            // Hut columns run outwards from the village to 2 cells short of the map edge, never wrapping onto the other side.
            int hutRows = Math.Max(1, width / HutSpacing);
            int outwards = ((side * 3) / 8) - _halfWidth - 6;
            int columns = outwards < 0 ? 0 : (outwards / HutSpacing) + 1;
            HutsPerTribe = Math.Min(spec.HutsPerTribe, hutRows * columns);
            Level = Build();
        }

        /// <summary>The spec.</summary>
        public StressSpec Spec { get; }

        /// <summary>The level.</summary>
        public LevelDefinition Level { get; }

        /// <summary>Half the width of a village square, cells (the square is 2 × this + 1 wide).</summary>
        public int VillageHalfWidth => _halfWidth;

        /// <summary>Huts each tribe gets: the spec's, or fewer when its rows would reach the map edge.</summary>
        public int HutsPerTribe { get; }

        /// <summary>Most people standing in one village cell.</summary>
        public int Density { get; }

        /// <summary>The tribe of tribe number <paramref name="index"/> (0-based).</summary>
        public static TribeId TribeAt(int index) => TribeId.FromRaw(index + 1);

        /// <summary>True when tribe number <paramref name="index"/> is on the west side.</summary>
        public bool IsWest(int index) => index < (Spec.Tribes + 1) / 2;

        /// <summary>The centre cell of the village of tribe number <paramref name="index"/>.</summary>
        public CellCoord VillageOf(int index) => _villages[index];

        /// <summary>The tribe number facing tribe number <paramref name="index"/> on the other side (same row, wrapping on a shorter side).</summary>
        public int EnemyOf(int index)
        {
            int west = (Spec.Tribes + 1) / 2;
            int east = Spec.Tribes - west;
            return IsWest(index) ? west + (index % east) : (index - west) % west;
        }

        /// <summary>The centre of cell <paramref name="cell"/>, in world coordinates.</summary>
        public static WorldCoord CentreOf(CellCoord cell) =>
            WorldCoord.FromUnits((cell.X * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2),
                (cell.Z * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2));

        private LevelDefinition Build()
        {
            StressSpec spec = Spec;
            int side = (int)spec.Size;
            bool[] flat = new bool[side * side];
            var placements = new List<LevelPlacement>(spec.Units + (spec.Tribes * HutsPerTribe) + (spec.Units / PeoplePerTree));
            var tribes = new LevelTribe[spec.Tribes];
            uint westMask = 0;
            uint eastMask = 0;
            for (int i = 0; i < spec.Tribes; i++)
            {
                if (IsWest(i))
                {
                    westMask |= 1u << TribeAt(i).Index;
                }
                else
                {
                    eastMask |= 1u << TribeAt(i).Index;
                }
            }

            for (int i = 0; i < spec.Tribes; i++)
            {
                TribeId tribe = TribeAt(i);
                tribes[i] = new LevelTribe(tribe, TribeControl.Computer, CentreOf(_villages[i]), null, IsWest(i) ? westMask : eastMask);
                People(i, tribe, placements, flat, side);
                Huts(i, tribe, placements, flat, side);
            }

            ushort[] heights = Relief(flat, side);
            Trees(placements, flat, side);
            return new LevelDefinition("stress-" + side + "-" + spec.Units + "-" + spec.Tribes, "Stress " + spec.Units + " on " + side,
                "Benchmark match (plan F18.1 P0), seed " + spec.Seed, WorldId, TimeBase.Original, new TerrainHeights(spec.Size, heights),
                tribes, new CameraStart(_villages[0], null), null, placements, null, LevelAvailability.Empty, spec.Rules, null, null,
                new LevelSource(LevelSource.AuthoredKind, string.Empty));
        }

        // The people of a village, cell by cell from its south-west corner, Density at most per cell, spread inside the cell.
        private void People(int index, TribeId tribe, List<LevelPlacement> placements, bool[] flat, int side)
        {
            CellCoord centre = _villages[index];
            int width = (2 * _halfWidth) + 1;
            int count = Spec.UnitsOf(index);
            for (int n = 0; n < count; n++)
            {
                int cell = n / Density;
                int x = centre.X - _halfWidth + (cell % width);
                int z = centre.Z - _halfWidth + (cell / width);
                ulong roll = Mix(Spec.Seed ^ Mix(((ulong)(uint)index << 32) | (uint)n));
                int ux = (Wrap(x, side) * MapMetrics.UnitsPerCell) + 64 + (int)(roll % 384);
                int uz = (Wrap(z, side) * MapMetrics.UnitsPerCell) + 64 + (int)((roll >> 16) % 384);
                string kind = n == 0 ? "shaman" : n % 2 == 0 ? "warrior" : "brave";
                placements.Add(new LevelPlacement(EntityKind.Unit, kind, tribe, WorldCoord.FromUnits(ux, uz),
                    Angle.FromSteps((int)((roll >> 32) & Angle.StepMask)), 0, null, ScriptRef.None));
            }

            MarkFlat(flat, side, centre.X - _halfWidth - 1, centre.Z - _halfWidth - 1, width + 2, width + 2);
        }

        // Huts in rows behind the village (west for the west side), HutSpacing apart, as many rows as the village is tall.
        private void Huts(int index, TribeId tribe, List<LevelPlacement> placements, bool[] flat, int side)
        {
            if (HutsPerTribe == 0)
            {
                return;
            }

            CellCoord centre = _villages[index];
            int rows = Math.Max(1, ((2 * _halfWidth) + 1) / HutSpacing);
            int columns = (HutsPerTribe + rows - 1) / rows;
            int step = IsWest(index) ? -HutSpacing : HutSpacing;
            int firstX = centre.X + (IsWest(index) ? -(_halfWidth + 3) : _halfWidth + 3);
            int firstZ = centre.Z - _halfWidth + 1;
            for (int h = 0; h < HutsPerTribe; h++)
            {
                int x = firstX + ((h / rows) * step);
                int z = firstZ + ((h % rows) * HutSpacing);
                placements.Add(new LevelPlacement(EntityKind.Building, "hut", tribe, CentreOf(new CellCoord(Wrap(x, side), Wrap(z, side))),
                    Angle.FromSteps(IsWest(index) ? 1536 : 512), 0, null, ScriptRef.None));
            }

            int far = firstX + ((columns - 1) * step);
            MarkFlat(flat, side, Math.Min(firstX, far) - 2, firstZ - 2, Math.Abs(far - firstX) + 5, (rows * HutSpacing) + 3);
        }

        // Trees on random cells away from villages and huts.
        private void Trees(List<LevelPlacement> placements, bool[] flat, int side)
        {
            int trees = Spec.Units / PeoplePerTree;
            for (int t = 0, tries = 0; t < trees && tries < trees * 8; tries++)
            {
                ulong roll = Mix(Spec.Seed ^ Mix(0x7EE5UL + (ulong)tries));
                int x = (int)(roll % (ulong)side);
                int z = (int)((roll >> 20) % (ulong)side);
                if (flat[(z * side) + x])
                {
                    continue;
                }

                placements.Add(new LevelPlacement(EntityKind.Scenery, "tree-" + (1 + (int)((roll >> 40) % 6)), TribeId.Neutral,
                    CentreOf(new CellCoord(x, z)), Angle.FromSteps((int)((roll >> 48) & Angle.StepMask)), 0, null, ScriptRef.None));
                t++;
            }
        }

        // Value noise on a ReliefCell lattice, smoothly blended (integer smoothstep), flat at BaseHeight where marked.
        private ushort[] Relief(bool[] flat, int side)
        {
            var heights = new ushort[side * side];
            int lattice = Math.Max(1, side / ReliefCell);
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    if (flat[(z * side) + x] || Near(flat, side, x, z))
                    {
                        heights[(z * side) + x] = BaseHeight;
                        continue;
                    }

                    int gx = x / ReliefCell;
                    int gz = z / ReliefCell;
                    int fx = Smooth((x % ReliefCell) * 256 / ReliefCell);
                    int fz = Smooth((z % ReliefCell) * 256 / ReliefCell);
                    int a = Lattice(gx, gz, lattice);
                    int b = Lattice(gx + 1, gz, lattice);
                    int c = Lattice(gx, gz + 1, lattice);
                    int d = Lattice(gx + 1, gz + 1, lattice);
                    int top = a + (((b - a) * fx) >> 8);
                    int bottom = c + (((d - c) * fx) >> 8);
                    heights[(z * side) + x] = (ushort)(BaseHeight + top + (((bottom - top) * fz) >> 8));
                }
            }

            return heights;
        }

        // A cell next to a flat one stays flat too, so slopes start one cell away from the villages.
        private static bool Near(bool[] flat, int side, int x, int z)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (flat[(Wrap(z + dz, side) * side) + Wrap(x + dx, side)])
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private int Lattice(int gx, int gz, int lattice)
        {
            ulong roll = Mix(Spec.Seed ^ Mix(((ulong)(uint)Wrap(gx, lattice) << 32) | (uint)Wrap(gz, lattice)));
            return (int)(roll % ((2 * ReliefAmplitude) + 1)) - ReliefAmplitude;
        }

        // 3t² − 2t³ on 0 … 256.
        private static int Smooth(int t) => (t * t * (768 - (2 * t))) >> 16;

        private static void MarkFlat(bool[] flat, int side, int x0, int z0, int width, int height)
        {
            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    flat[(Wrap(z0 + z, side) * side) + Wrap(x0 + x, side)] = true;
                }
            }
        }

        private static int Wrap(int value, int side) => ((value % side) + side) % side;

        // SplitMix64's finaliser: a good 64-bit mixer, exact on every platform.
        internal static ulong Mix(ulong value)
        {
            unchecked
            {
                value += 0x9E3779B97F4A7C15UL;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }
        }
    }
}
