using System;
using System.Collections.Generic;

namespace Populous.Data.Generation
{
    /// <summary>
    /// The state shared by the generator's stages and the map type's algorithm (plan F19.6 §3.3): spec, type, side,
    /// symmetry, noise kit, starts and the per-cell buffers. Cells are indexed z·side + x.
    /// </summary>
    public sealed class MapGenContext
    {
        private readonly List<GenPoint> _starts = new List<GenPoint>();

        internal MapGenContext(ProceduralMapSpec spec, MapTypeDefinition type, SymmetryFrame symmetry, int latticeB, ulong seed)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            Type = type ?? throw new ArgumentNullException(nameof(type));
            Symmetry = symmetry ?? throw new ArgumentNullException(nameof(symmetry));
            Seed = seed;
            Side = (int)spec.Size;
            Cells = Side * Side;
            Tribes = spec.Tribes;
            LatticeB = latticeB;
            Noise = new NoiseKit(Side, symmetry);
            Relief = 29491 + (int)(((long)spec.Relief << 16) / 80);       // 0.45 + relief/80
            Mountains = 16384 + (int)(((long)spec.Mountains << 16) / 55); // 0.25 + mountains/55
            Octaves = 4; // the types' own detail; roughness acts through SharedLayers.Heights
            Height = new int[Cells];
            Land = new byte[Cells];
            Water = new byte[Cells];
            Oasis = new byte[Cells];
            CoastDistance = new int[Cells];
            Potential = new int[Cells];
            Steep = new byte[Cells];
            Territory = new int[Cells];
            WalkSteps = new int[Cells];
            Occupied = new byte[Cells];
        }

        /// <summary>The spec.</summary>
        public ProceduralMapSpec Spec { get; }

        /// <summary>The map type.</summary>
        public MapTypeDefinition Type { get; }

        /// <summary>The symmetry of this attempt.</summary>
        public SymmetryFrame Symmetry { get; }

        /// <summary>The seed of this attempt (spec seed + attempt).</summary>
        public ulong Seed { get; }

        /// <summary>Map side in cells.</summary>
        public int Side { get; }

        /// <summary>Side².</summary>
        public int Cells { get; }

        /// <summary>Players (k).</summary>
        public int Tribes { get; }

        /// <summary>The b of the start lattice.</summary>
        public int LatticeB { get; }

        /// <summary>The noise toolbox.</summary>
        public NoiseKit Noise { get; }

        /// <summary>Relief factor A = 0.45 + relief/80, Q16.</summary>
        public int Relief { get; }

        /// <summary>Mountain factor M = 0.25 + mountains/55, Q16.</summary>
        public int Mountains { get; }

        /// <summary>fBm octaves of the hills: 2 + round(roughness/25).</summary>
        public int Octaves { get; }

        /// <summary>The map centre on both axes, Q16.</summary>
        public int Centre => Symmetry.Centre;

        /// <summary>The starts (Q16 positions; empty before the site search of terrain types).</summary>
        public IReadOnlyList<GenPoint> Starts => _starts;

        /// <summary>Team per start (strait rows; 0 otherwise).</summary>
        public int[] StartTeams { get; internal set; } = Array.Empty<int>();

        /// <summary>The land % of this map (spec or type default).</summary>
        public int LandPercent { get; internal set; }

        /// <summary>Maximum height step between neighbours: 200 / 384 / 640 (gentle / normal / steep).</summary>
        public int SlopeLimit { get; internal set; }

        /// <summary>True when the starts are searched on the terrain (terrain family, free symmetry), §3.4.</summary>
        public bool TerrainFirst { get; internal set; }

        /// <summary>Start plateau radius per start, cells (SR·√w clamped 3-14).</summary>
        public int[] PlateauRadius { get; internal set; } = Array.Empty<int>();

        /// <summary>The land potential threshold of the last pass (cells above it are land).</summary>
        public int PotentialThreshold { get; internal set; }

        /// <summary>Terrain weight per seat (Q16, 1.0 = even), plan F19.6 §3.7.</summary>
        public int[] SeatWeight { get; internal set; } = Array.Empty<int>();

        /// <summary>Height per cell (game units, 0 = sea).</summary>
        public int[] Height { get; }

        /// <summary>1 for land.</summary>
        public byte[] Land { get; }

        /// <summary>1 for inland water carved by the type.</summary>
        public byte[] Water { get; }

        /// <summary>1 for oases (dunes' forests grow round them).</summary>
        public byte[] Oasis { get; }

        /// <summary>4-neighbour distance to the nearest sea cell (0 on sea).</summary>
        public int[] CoastDistance { get; }

        /// <summary>Land potential per cell, Q16.</summary>
        public int[] Potential { get; }

        /// <summary>0 buildable (≤ 160), 1 walkable (≤ 384), 2 cliff.</summary>
        public byte[] Steep { get; }

        /// <summary>Start index owning each walkable cell (first arrival of the multi-source walk), −1 for none.</summary>
        public int[] Territory { get; }

        /// <summary>Walking steps from the owning start (8 neighbours, |Δh| ≤ 384), −1 for none.</summary>
        public int[] WalkSteps { get; }

        /// <summary>Walking steps to the nearest rival per start (−1 = no rival reachable on foot).</summary>
        public int[] RivalSteps { get; internal set; } = Array.Empty<int>();

        /// <summary>Wild groups placed near each start (w² groups for a weighted seat).</summary>
        public int[] WildNearGroups { get; internal set; } = Array.Empty<int>();

        /// <summary>Cells round the victory centre kept free of objects (<see cref="ProceduralMapSpec.VictoryCentre"/>).</summary>
        public const int VictoryClearCells = 3;

        /// <summary>True for a cell kept free for the victory gargoyle (plan F19.6 §9.4): within 3 cells of the map centre.</summary>
        public bool IsVictoryReserved(int index)
        {
            if (!Spec.VictoryCentre)
            {
                return false;
            }

            int c = Symmetry.Centre >> 16;
            return TorusMath.WrapDelta(index % Side, c, Side) <= VictoryClearCells && TorusMath.WrapDelta(index / Side, c, Side) <= VictoryClearCells;
        }

        /// <summary>1 where an object stands (no second tree, wild group or head on it).</summary>
        public byte[] Occupied { get; }

        /// <summary>The entities placed by the entity stages, in placement order.</summary>
        public List<MapObject> Objects { get; } = new List<MapObject>();

        /// <summary>The stone heads (their site is an index into <see cref="Objects"/>).</summary>
        public List<StoneHead> Heads { get; } = new List<StoneHead>();

        /// <summary>The stream <paramref name="name"/> of the map type (seed + "type/name").</summary>
        public StageRandom Rng(string name) => new StageRandom(Seed, Type.Id + "/" + name);

        /// <summary>The stream of stage <paramref name="stage"/>.</summary>
        public StageRandom StageRng(string stage) => new StageRandom(Seed, stage);

        /// <summary>Index of cell (x, z), wrapped.</summary>
        public int Index(int x, int z) => (TorusMath.Wrap(z, Side) * Side) + TorusMath.Wrap(x, Side);

        /// <summary>Index of the cell nearest to a Q16 point.</summary>
        public int Index(GenPoint p) => Index(p.CellX, p.CellZ);

        /// <summary>
        /// Scattered features (point + radius) made symmetric: free maps keep <paramref name="items"/>; otherwise the
        /// first ⌈n/k⌉ are copied to every player with the same radius.
        /// </summary>
        public List<ScatterPoint> Scatter(List<ScatterPoint> items)
        {
            if (Symmetry.Copies == 1)
            {
                return items;
            }

            int keep = (items.Count + Symmetry.Copies - 1) / Symmetry.Copies;
            var result = new List<ScatterPoint>(keep * Symmetry.Copies);
            for (int i = 0; i < keep; i++)
            {
                for (int c = 0; c < Symmetry.Copies; c++)
                {
                    result.Add(new ScatterPoint(Symmetry.Copy(items[i].Point.X, items[i].Point.Z, c), items[i].Radius));
                }
            }

            return result;
        }

        /// <summary>Copy <paramref name="index"/> of the Q16 point (x, z) under the map's symmetry.</summary>
        public GenPoint Copy(int x, int z, int index) => Symmetry.Copy(x, z, index);

        /// <summary>The rotation of start <paramref name="index"/>'s copy, in angle steps (0 unless rotating).</summary>
        public int RotationOf(int index) => Symmetry.RotationSteps(index);

        internal void SetStarts(IReadOnlyList<GenPoint> starts)
        {
            _starts.Clear();
            for (int i = 0; i < starts.Count; i++)
            {
                _starts.Add(starts[i].Wrapped(Side));
            }
        }
    }
}
