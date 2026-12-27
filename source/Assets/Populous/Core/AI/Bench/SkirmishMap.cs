using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Scripts;

namespace Populous.AI.Bench
{
    /// <summary>
    /// Generates headless skirmish maps for the AI self-play bench (plan F15.12): a <see cref="SkirmishShape"/> of land on
    /// sea (height 0), the starts at fixed fractions of the side (opposite corners first), each flat within
    /// <see cref="StartFlatCells"/> and given a shaman, <see cref="BravesPerTribe"/> braves, one hut and a ring of
    /// <see cref="TreesPerTribe"/> trees; more trees on random land; <see cref="WildGroupsPerTribe"/> groups of
    /// <see cref="WildPerGroup"/> wildmen <see cref="WildMinCells"/>–<see cref="WildMaxCells"/> from each start, more on random land. Every tribe is computer-controlled with no alliance;
    /// every building and spell of the base game is available. The same spec always gives the same level.
    /// </summary>
    public sealed class SkirmishMap
    {
        /// <summary>Height of the flat starts and of the lowland.</summary>
        public const int BaseHeight = 256;

        /// <summary>Relief amplitude of the lowland (±).</summary>
        public const int LowAmplitude = 48;

        /// <summary>Height ridges reach above the lowland on Mountains maps.</summary>
        public const int RidgeHeight = 640;

        /// <summary>Lattice cell of the relief and coast noise.</summary>
        public const int NoiseCell = 16;

        /// <summary>Radius in cells kept flat round each start.</summary>
        public const int StartFlatCells = 6;

        /// <summary>Braves each tribe starts with.</summary>
        public const int BravesPerTribe = 8;

        /// <summary>Wildmen groups near each start (the original's maps have wildmen to convert).</summary>
        public const int WildGroupsPerTribe = 3;

        /// <summary>Wildmen in a group.</summary>
        public const int WildPerGroup = 4;

        /// <summary>Nearest a start's wildmen group is, in cells.</summary>
        public const int WildMinCells = 12;

        /// <summary>Farthest a start's wildmen group is, in cells.</summary>
        public const int WildMaxCells = 28;

        /// <summary>Trees in the ring round each start.</summary>
        public const int TreesPerTribe = 16;

        /// <summary>The world the map is drawn with.</summary>
        public const string WorldId = "original/violet-void";

        // Start slots as eighths of the side: opposite corners first, then the other corners, then the edge middles.
        private static readonly int[] SlotX = { 2, 6, 6, 2, 4, 4, 1, 7 };
        private static readonly int[] SlotZ = { 2, 6, 2, 6, 1, 7, 4, 4 };

        private static readonly string[] Buildings =
        {
            "balloon-hut", "boathouse", "firewarrior-training", "hut", "spy-training", "temple", "tower", "warrior-training",
        };

        private static readonly string[] Spells =
        {
            "angel-of-death", "blast", "convert", "earthquake", "erosion", "firestorm", "flatten", "ghost-army", "hypnotism",
            "insect-plague", "invisibility", "land-bridge", "lightning", "shield", "swamp", "volcano", "whirlwind",
        };

        private readonly int _side;
        private readonly CellCoord[] _starts;

        /// <summary>Generates the map of <paramref name="spec"/>.</summary>
        public SkirmishMap(SkirmishMapSpec spec)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            _side = (int)spec.Size;
            _starts = new CellCoord[spec.Tribes];
            for (int i = 0; i < spec.Tribes; i++)
            {
                _starts[i] = new CellCoord(SlotX[i] * _side / 8, SlotZ[i] * _side / 8);
            }

            Level = Build();
        }

        /// <summary>The spec.</summary>
        public SkirmishMapSpec Spec { get; }

        /// <summary>The level.</summary>
        public LevelDefinition Level { get; }

        /// <summary>The start cell of tribe index <paramref name="index"/> (tribe <paramref name="index"/> + 1).</summary>
        public CellCoord StartOf(int index) => _starts[index];

        /// <summary>The height of <paramref name="cell"/>.</summary>
        public int HeightAt(CellCoord cell) => Level.Heights.Values[(cell.Z * _side) + cell.X];

        /// <summary>The centre of <paramref name="cell"/> in world units.</summary>
        public static WorldCoord CentreOf(CellCoord cell) =>
            WorldCoord.FromUnits((cell.X * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2),
                (cell.Z * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2));

        private LevelDefinition Build()
        {
            SkirmishMapSpec spec = Spec;
            ushort[] heights = Heights();
            var placements = new List<LevelPlacement>();
            var tribes = new LevelTribe[spec.Tribes];
            for (int i = 0; i < spec.Tribes; i++)
            {
                var tribe = TribeId.FromRaw(i + 1);
                tribes[i] = new LevelTribe(tribe, TribeControl.Computer, CentreOf(_starts[i]), null, 1u << tribe.Index);
                Start(i, tribe, placements, heights);
            }

            ScatteredTrees(placements, heights);
            Wildmen(placements, heights);
            string name = spec.Shape + " " + _side + " x" + spec.Tribes;
            return new LevelDefinition("skirmish-" + spec.Shape.ToString().ToLowerInvariant() + "-" + _side + "-" + spec.Tribes + "-" + spec.Seed, name,
                "Generated skirmish map (plan F15.12), seed " + spec.Seed, WorldId, TimeBase.Original, new TerrainHeights(spec.Size, heights),
                tribes, new CameraStart(_starts[0], null), null, placements, null, new LevelAvailability(Spells, Buildings), LevelRules.None,
                null, null, new LevelSource(LevelSource.AuthoredKind, string.Empty));
        }

        private ushort[] Heights()
        {
            var heights = new ushort[_side * _side];
            for (int z = 0; z < _side; z++)
            {
                for (int x = 0; x < _side; x++)
                {
                    int near = NearestStartDistance(x, z);
                    int height = 0;
                    if (near <= StartFlatCells)
                    {
                        height = BaseHeight;
                    }
                    else if (IsLand(x, z))
                    {
                        height = BaseHeight + Noise(x, z, 0) * LowAmplitude / 256;
                        if (Spec.Shape == SkirmishShape.Mountains)
                        {
                            height += Ridge(x, z, near);
                        }
                    }

                    heights[(z * _side) + x] = (ushort)Math.Max(0, height);
                }
            }

            return heights;
        }

        // Land by shape: within a noisy radius of the map centre (Continent, Mountains) or of a start (Islands).
        private bool IsLand(int x, int z)
        {
            int wobble = Noise(x, z, 1); // -256 … 256
            if (Spec.Shape == SkirmishShape.Islands)
            {
                int radius = Math.Max(StartFlatCells + 4, _side / 12); // apart on 128+ (starts are side/4 apart at least)
                radius += radius * wobble / 2048;
                return NearestStartDistance(x, z) <= radius;
            }

            int centre = _side / 2;
            int continent = (_side * 7 / 16) + (_side * wobble / 2048);
            return Math.Max(Math.Abs(x - centre), Math.Abs(z - centre)) <= continent;
        }

        // Ridges: the positive part of a second noise, raised to RidgeHeight, faded in over 6 cells beyond the flat start.
        private int Ridge(int x, int z, int near)
        {
            int n = Noise(x, z, 2) - 64;
            if (n <= 0)
            {
                return 0;
            }

            int fade = Math.Min(6, near - StartFlatCells);
            return n * RidgeHeight / 192 * fade / 6;
        }

        // Chebyshev distance in cells to the nearest start (no wrap: starts sit well inside the map).
        private int NearestStartDistance(int x, int z)
        {
            int best = int.MaxValue;
            for (int i = 0; i < _starts.Length; i++)
            {
                int d = Math.Max(Math.Abs(x - _starts[i].X), Math.Abs(z - _starts[i].Z));
                best = Math.Min(best, d);
            }

            return best;
        }

        private void Start(int index, TribeId tribe, List<LevelPlacement> placements, ushort[] heights)
        {
            CellCoord start = _starts[index];
            placements.Add(Unit("shaman", tribe, start, 0, index));
            for (int b = 0; b < BravesPerTribe; b++)
            {
                var cell = new CellCoord(start.X - 2 + (b % 4), start.Z + 1 + (b / 4));
                placements.Add(Unit("brave", tribe, cell, b + 1, index));
            }

            placements.Add(new LevelPlacement(EntityKind.Building, "hut", tribe, CentreOf(new CellCoord(start.X + 3, start.Z - 3)),
                Angle.Zero, 0, null, ScriptRef.None));
            for (int t = 0; t < TreesPerTribe; t++)
            {
                // A ring StartFlatCells + 2 out, one tree per step round its 8 sides' cells.
                int r = StartFlatCells + 2;
                int perimeter = 8 * r;
                int step = t * perimeter / TreesPerTribe;
                if (!Ring(start, r, step, out CellCoord cell))
                {
                    continue; // past the map edge (edge starts on small maps): no wrapped tree on the far side
                }

                if (heights[(cell.Z * _side) + cell.X] > 0)
                {
                    placements.Add(Tree(cell, (ulong)((index * 64) + t)));
                }
            }
        }

        // The cell `step` steps round the square ring of radius `r` about `centre` (counter-clockwise from its south-west
        // corner); false when it falls off the map.
        private bool Ring(CellCoord centre, int r, int step, out CellCoord cell)
        {
            int side = 2 * r;
            int edge = step / side;
            int along = step % side;
            int x;
            int z;
            switch (edge)
            {
                case 0:
                    x = -r + along;
                    z = -r;
                    break;
                case 1:
                    x = r;
                    z = -r + along;
                    break;
                case 2:
                    x = r - along;
                    z = r;
                    break;
                default:
                    x = -r;
                    z = r - along;
                    break;
            }

            x += centre.X;
            z += centre.Z;
            cell = new CellCoord(Wrap(x), Wrap(z));
            return x >= 0 && z >= 0 && x < _side && z < _side;
        }

        private void ScatteredTrees(List<LevelPlacement> placements, ushort[] heights)
        {
            int trees = _side * _side / 256;
            for (int t = 0, tries = 0; t < trees && tries < trees * 8; tries++)
            {
                ulong roll = Mix(Spec.Seed ^ Mix(0x7EE5UL + (ulong)tries));
                int x = (int)(roll % (ulong)_side);
                int z = (int)((roll >> 20) % (ulong)_side);
                if (heights[(z * _side) + x] == 0 || NearestStartDistance(x, z) <= StartFlatCells)
                {
                    continue;
                }

                placements.Add(Tree(new CellCoord(x, z), roll >> 8));
                t++;
            }
        }

        // WildGroupsPerTribe groups round each start at WildMinCells–WildMaxCells, then one group per 2048 cells anywhere on
        // land away from the starts; each WildPerGroup wildmen on a 2×2 patch.
        private void Wildmen(List<LevelPlacement> placements, ushort[] heights)
        {
            int n = 0;
            for (int i = 0; i < _starts.Length; i++)
            {
                for (int g = 0, tries = 0; g < WildGroupsPerTribe && tries < 64; tries++)
                {
                    ulong roll = Mix(Spec.Seed ^ Mix(0x3D11DUL + ((ulong)(uint)i << 16) + (ulong)tries));
                    int r = WildMinCells + (int)(roll % (ulong)(WildMaxCells - WildMinCells + 1));
                    int x = _starts[i].X - r + (int)((roll >> 8) % (ulong)((2 * r) + 1));
                    int z = _starts[i].Z + r;
                    if (((roll >> 40) & 1) == 0)
                    {
                        z = _starts[i].Z - r;
                    }

                    if (((roll >> 41) & 1) != 0)
                    {
                        int swap = x - _starts[i].X;
                        x = _starts[i].X + (z - _starts[i].Z);
                        z = _starts[i].Z + swap;
                    }

                    if (TryGroup(placements, heights, x, z, ref n))
                    {
                        g++;
                    }
                }
            }

            int extra = _side * _side / 2048;
            for (int g = 0, tries = 0; g < extra && tries < extra * 8; tries++)
            {
                ulong roll = Mix(Spec.Seed ^ Mix(0x3D11EUL + (ulong)tries));
                int x = (int)(roll % (ulong)_side);
                int z = (int)((roll >> 20) % (ulong)_side);
                if (NearestStartDistance(x, z) >= WildMinCells && TryGroup(placements, heights, x, z, ref n))
                {
                    g++;
                }
            }
        }

        private bool TryGroup(List<LevelPlacement> placements, ushort[] heights, int x, int z, ref int n)
        {
            if (x < 0 || z < 0 || x + 1 >= _side || z + 1 >= _side)
            {
                return false;
            }

            for (int k = 0; k < 4; k++)
            {
                if (heights[((z + (k / 2)) * _side) + x + (k % 2)] == 0)
                {
                    return false;
                }
            }

            for (int w = 0; w < WildPerGroup; w++)
            {
                placements.Add(Unit("wild", TribeId.Neutral, new CellCoord(x + (w % 2), z + ((w / 2) % 2)), 1000 + n++, 255));
            }

            return true;
        }

        private LevelPlacement Unit(string kind, TribeId tribe, CellCoord cell, int n, int index)
        {
            ulong roll = Mix(Spec.Seed ^ Mix(((ulong)(uint)index << 32) | (uint)n));
            int ux = (Wrap(cell.X) * MapMetrics.UnitsPerCell) + 64 + (int)(roll % 384);
            int uz = (Wrap(cell.Z) * MapMetrics.UnitsPerCell) + 64 + (int)((roll >> 16) % 384);
            return new LevelPlacement(EntityKind.Unit, kind, tribe, WorldCoord.FromUnits(ux, uz),
                Angle.FromSteps((int)((roll >> 32) & Angle.StepMask)), 0, null, ScriptRef.None);
        }

        private LevelPlacement Tree(CellCoord cell, ulong roll)
        {
            ulong mixed = Mix(Spec.Seed ^ roll);
            return new LevelPlacement(EntityKind.Scenery, "tree-" + (1 + (int)(mixed % 6)), TribeId.Neutral, CentreOf(cell),
                Angle.FromSteps((int)((mixed >> 16) & Angle.StepMask)), 0, null, ScriptRef.None);
        }

        // Value noise in -256 … 256 on a NoiseCell lattice (wrapping with the map), layer `layer`, integer smoothstep blend.
        private int Noise(int x, int z, int layer)
        {
            int lattice = Math.Max(1, _side / NoiseCell);
            int gx = x / NoiseCell;
            int gz = z / NoiseCell;
            int fx = Smooth((x % NoiseCell) * 256 / NoiseCell);
            int fz = Smooth((z % NoiseCell) * 256 / NoiseCell);
            int a = Lattice(gx, gz, lattice, layer);
            int b = Lattice(gx + 1, gz, lattice, layer);
            int c = Lattice(gx, gz + 1, lattice, layer);
            int d = Lattice(gx + 1, gz + 1, lattice, layer);
            int top = a + (((b - a) * fx) >> 8);
            int bottom = c + (((d - c) * fx) >> 8);
            return top + (((bottom - top) * fz) >> 8);
        }

        private int Lattice(int gx, int gz, int lattice, int layer)
        {
            ulong key = ((ulong)(uint)(gx % lattice) << 32) | (uint)(gz % lattice);
            ulong roll = Mix(Spec.Seed ^ Mix(key ^ ((ulong)(uint)layer << 56)));
            return (int)(roll % 513) - 256;
        }

        private static int Smooth(int t) => (t * t * (768 - (2 * t))) >> 16;

        private int Wrap(int value) => ((value % _side) + _side) % _side;

        // SplitMix64 finaliser.
        private static ulong Mix(ulong value)
        {
            value ^= value >> 30;
            value *= 0xBF58476D1CE4E5B9UL;
            value ^= value >> 27;
            value *= 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }
}
