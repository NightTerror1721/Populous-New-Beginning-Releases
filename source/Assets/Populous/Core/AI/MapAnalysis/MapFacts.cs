using System;
using Populous.AI.Saving;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Navigation;

namespace Populous.AI.MapAnalysis
{
    /// <summary>
    /// What the map analysis knows (plan F15.4, design module mapanalysis), one snapshot per <see cref="Version"/>, shared by
    /// every AI of the match. The map is read in coarse cells of 4 × 4 cells (one value each): altitude band, land mass,
    /// walkable share, wood, wild people and worship sites. On top: the land masses (walkable land regions) and how boats
    /// join them, the coast landing points and the resource clusters. Filled by <see cref="MapAnalyzer"/>; read only for
    /// everyone else. Plans made on an older version check it and replan.
    /// </summary>
    public sealed class MapFacts
    {
        /// <summary>Cells per side of a coarse cell is 2^CoarseShift.</summary>
        public const int CoarseShift = 2;

        /// <summary>Coast points kept at most.</summary>
        public const int MaxCoastPoints = 1024;

        /// <summary>Resource clusters kept at most.</summary>
        public const int MaxClusters = 256;

        /// <summary>Choke points kept at most.</summary>
        public const int MaxChokes = 256;

        /// <summary>Terrain links kept at most.</summary>
        public const int MaxLinks = 128;

        private readonly MapMetrics _metrics;
        private Landmass[] _landmasses = new Landmass[16];
        private readonly CoastPoint[] _coast = new CoastPoint[MaxCoastPoints];
        private readonly ResourceCluster[] _clusters = new ResourceCluster[MaxClusters];
        private readonly Choke[] _chokes = new Choke[MaxChokes];
        private readonly TerrainLink[] _links = new TerrainLink[MaxLinks];

        /// <summary>Empty facts for a map of <paramref name="metrics"/>.</summary>
        public MapFacts(MapMetrics metrics)
        {
            _metrics = metrics;
            Side = Math.Max(1, metrics.CellsPerSide >> CoarseShift);
            int cells = Side * Side;
            Band = new byte[cells];
            LandmassOfCell = new int[cells];
            LandNodes = new byte[cells];
            Wood = new int[cells];
            Wild = new int[cells];
            Sites = new int[cells];
            ComponentOfCell = new int[cells];
            Array.Fill(LandmassOfCell, -1);
            Array.Fill(ComponentOfCell, -1);
        }

        /// <summary>Grows by one every time a new analysis is published (0 = none yet).</summary>
        public int Version { get; internal set; }

        /// <summary>Tick the snapshot was published.</summary>
        public long Tick { get; internal set; }

        /// <summary>Coarse cells per side.</summary>
        public int Side { get; }

        /// <summary>Coarse cells.</summary>
        public int CellCount => Side * Side;

        /// <summary>Land layer regions version the land masses were taken from.</summary>
        public int RegionsVersion { get; internal set; }

        /// <summary>Number of land masses.</summary>
        public int LandmassCount { get; internal set; }

        /// <summary>Number of coast points.</summary>
        public int CoastCount { get; internal set; }

        /// <summary>Number of resource clusters.</summary>
        public int ClusterCount { get; internal set; }

        /// <summary>
        /// Open-area ids are 0 … ComponentCount − 1 (land wider than a choke; chokes join them). Areas too small to count were
        /// dropped, so some ids are unused: <see cref="OpenAreaCount"/> is how many are real.
        /// </summary>
        public int ComponentCount { get; internal set; }

        /// <summary>Open areas big enough to count.</summary>
        public int OpenAreaCount { get; internal set; }

        /// <summary>Number of choke points.</summary>
        public int ChokeCount { get; internal set; }

        /// <summary>Number of terrain links.</summary>
        public int LinkCount { get; internal set; }

        /// <summary>Highest altitude band in each coarse cell (height &gt;&gt; 7: the bands that extend spell range).</summary>
        internal byte[] Band { get; }

        /// <summary>Land mass of each coarse cell (its first walkable node), −1 for none.</summary>
        internal int[] LandmassOfCell { get; }

        /// <summary>Walkable nodes of each coarse cell (0 … 64).</summary>
        internal byte[] LandNodes { get; }

        /// <summary>Wood on each coarse cell.</summary>
        internal int[] Wood { get; }

        /// <summary>Wild people on each coarse cell.</summary>
        internal int[] Wild { get; }

        /// <summary>Worship sites on each coarse cell.</summary>
        internal int[] Sites { get; }

        /// <summary>Open area of each coarse cell (most of its walkable nodes), −1 for none.</summary>
        internal int[] ComponentOfCell { get; }

        /// <summary>Choke <paramref name="index"/>.</summary>
        public ref readonly Choke ChokeAt(int index) => ref _chokes[index];

        /// <summary>Terrain link <paramref name="index"/>.</summary>
        public ref readonly TerrainLink LinkAt(int index) => ref _links[index];

        /// <summary>The open area of <paramref name="position"/>'s coarse cell (−1: none).</summary>
        public int ComponentAt(WorldCoord position) => ComponentOfCell[CoarseIndex(position)];

        /// <summary>Land mass <paramref name="index"/>.</summary>
        public ref readonly Landmass LandmassAt(int index) => ref _landmasses[index];

        /// <summary>Coast point <paramref name="index"/>.</summary>
        public ref readonly CoastPoint CoastAt(int index) => ref _coast[index];

        /// <summary>Resource cluster <paramref name="index"/>.</summary>
        public ref readonly ResourceCluster ClusterAt(int index) => ref _clusters[index];

        /// <summary>The coarse cell of <paramref name="position"/>.</summary>
        public int CoarseIndex(WorldCoord position)
        {
            CellCoord cell = _metrics.CellOf(position);
            return (cell.X >> CoarseShift) + ((cell.Z >> CoarseShift) * Side);
        }

        /// <summary>The centre of coarse cell <paramref name="index"/>.</summary>
        public WorldCoord CoarseCentre(int index)
        {
            int half = (MapMetrics.UnitsPerCell << CoarseShift) >> 1;
            return WorldCoord.FromUnits(((index % Side) << CoarseShift) * MapMetrics.UnitsPerCell + half,
                ((index / Side) << CoarseShift) * MapMetrics.UnitsPerCell + half);
        }

        /// <summary>Highest altitude band around <paramref name="position"/> (its coarse cell).</summary>
        public int BandAt(WorldCoord position) => Band[CoarseIndex(position)];

        /// <summary>Wood on the coarse cell of <paramref name="position"/>.</summary>
        public int WoodAt(WorldCoord position) => Wood[CoarseIndex(position)];

        /// <summary>
        /// The land mass of <paramref name="position"/> (−1: none): the live land region of its node, or of the walkable node
        /// nearest it within 4 nodes; when the regions changed since this snapshot, the coarse cell's land mass.
        /// </summary>
        public int LandmassOf(IWorldView view, WorldCoord position)
        {
            NavLayer land = LandLayer(view);
            if (land == null || land.Regions.Version != RegionsVersion)
            {
                return LandmassOfCell[CoarseIndex(position)];
            }

            NavMetrics nav = land.Grid.Metrics;
            int node = nav.NodeOf(position);
            int region = land.Regions.RegionOf(node);
            if (region == 0)
            {
                int near = land.NearestUsable(node, 4);
                region = near < 0 ? 0 : land.Regions.RegionOf(near);
            }

            int compact = land.Regions.CompactIndex(region);
            return compact >= 0 && compact < LandmassCount ? compact : -1;
        }

        // True when the live land regions (newer than this snapshot) put both points in one region.
        private bool SameLiveRegion(IWorldView view, WorldCoord from, WorldCoord to)
        {
            NavLayer land = LandLayer(view);
            if (land == null || land.Regions.Version == RegionsVersion)
            {
                return false;
            }

            int a = LiveRegion(land, from);
            return a != 0 && a == LiveRegion(land, to);
        }

        private static int LiveRegion(NavLayer land, WorldCoord position)
        {
            int node = land.Grid.Metrics.NodeOf(position);
            int region = land.Regions.RegionOf(node);
            if (region == 0)
            {
                int near = land.NearestUsable(node, 4);
                region = near < 0 ? 0 : land.Regions.RegionOf(near);
            }

            return region;
        }

        /// <summary>Whether a group can go from <paramref name="from"/> to <paramref name="to"/> by <paramref name="domain"/>.</summary>
        public bool Reachable(IWorldView view, WorldCoord from, WorldCoord to, MoveDomain domain)
        {
            if (domain == MoveDomain.Air)
            {
                return true;
            }

            // The snapshot lags the live regions (a bridge just stood): same live region = reachable on foot now.
            if (SameLiveRegion(view, from, to))
            {
                return true;
            }

            int a = LandmassOf(view, from);
            int b = LandmassOf(view, to);
            if (a < 0 || b < 0)
            {
                return false;
            }

            if (a == b)
            {
                return true;
            }

            int seaA = _landmasses[a].SeaGroup;
            return domain == MoveDomain.Boat && seaA >= 0 && seaA == _landmasses[b].SeaGroup;
        }

        /// <summary>
        /// The cluster of <paramref name="kind"/> nearest <paramref name="position"/> (on <paramref name="landmass"/> unless −1),
        /// weighted by amount: distance² / amount; −1 when none.
        /// </summary>
        public int NearestCluster(ResourceKind kind, WorldCoord position, int landmass)
        {
            int best = -1;
            long bestScore = long.MaxValue;
            for (int i = 0; i < ClusterCount; i++)
            {
                ref readonly ResourceCluster cluster = ref _clusters[i];
                if (cluster.Kind != kind || (landmass >= 0 && cluster.Landmass != landmass) || cluster.Amount <= 0)
                {
                    continue;
                }

                long score = _metrics.DistanceSquaredRaw(position, cluster.Centre) / cluster.Amount;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Cells round a point where its water is looked for (a boathouse's water side).</summary>
        public const int SeaSearchCells = 4;

        /// <summary>
        /// True when some water within <see cref="SeaSearchCells"/> of <paramref name="at"/> is a sea that touches more than
        /// one land region, so a boat launched there can reach other land (a boathouse on an inland lake is useless). True when
        /// the map has no water layer to tell. Which water regions do is worked out once per region version in one pass over
        /// the region graph (<see cref="_seaOpen"/>), not per call.
        /// </summary>
        public bool OpensToSea(IWorldView view, WorldCoord at)
        {
            INavLayersView layers = view.Navigation;
            int waterIndex = -1;
            int landIndex = -1;
            for (int i = 0; i < layers.Count; i++)
            {
                Populous.Data.Definitions.NavMedium medium = layers[i].Definition.Medium;
                if (medium == Populous.Data.Definitions.NavMedium.Water && waterIndex < 0)
                {
                    waterIndex = i;
                }
                else if (medium == Populous.Data.Definitions.NavMedium.Land && landIndex < 0)
                {
                    landIndex = i;
                }
            }

            if (waterIndex < 0 || landIndex < 0)
            {
                return true;
            }

            NavLayer water = layers[waterIndex];
            RefreshSeas(layers, waterIndex, landIndex);
            MapMetrics metrics = view.Map.Metrics;
            CellCoord centre = metrics.CellOf(at);
            for (int dz = -SeaSearchCells; dz <= SeaSearchCells; dz++)
            {
                for (int dx = -SeaSearchCells; dx <= SeaSearchCells; dx++)
                {
                    int sea = water.Regions.CompactIndex(
                        water.Regions.RegionOf(water.Grid.Metrics.NodeOf(metrics.CellCenter(metrics.WrapCell(centre.X + dx, centre.Z + dz)))));
                    if (sea >= 0 && sea < _seaOpen.Length && _seaOpen[sea] == SeaOpen)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private const int SeaOpen = -1;

        // Per water region (compact index): 0 = no land seen, a land region + 1 = one land seen, SeaOpen = two or more.
        private int[] _seaOpen = System.Array.Empty<int>();
        private int _seaWaterVersion = -1;
        private int _seaLandVersion = -1;
        private int _seaEdges = -1;

        private void RefreshSeas(INavLayersView layers, int waterIndex, int landIndex)
        {
            NavRegions water = layers[waterIndex].Regions;
            NavRegions land = layers[landIndex].Regions;
            RegionGraph graph = layers.Graph;
            if (water.Version == _seaWaterVersion && land.Version == _seaLandVersion && graph.EdgeCount == _seaEdges)
            {
                return;
            }

            _seaWaterVersion = water.Version;
            _seaLandVersion = land.Version;
            _seaEdges = graph.EdgeCount;
            if (_seaOpen.Length < water.RegionCount)
            {
                _seaOpen = new int[water.RegionCount];
            }

            System.Array.Clear(_seaOpen, 0, _seaOpen.Length);
            for (int edge = 0; edge < graph.EdgeCount; edge++)
            {
                graph.EdgeEnds(edge, out int layerA, out int regionA, out int layerB, out int regionB);
                int sea;
                int landRegion;
                if (layerA == waterIndex && layerB == landIndex)
                {
                    sea = water.CompactIndex(regionA);
                    landRegion = regionB;
                }
                else if (layerB == waterIndex && layerA == landIndex)
                {
                    sea = water.CompactIndex(regionB);
                    landRegion = regionA;
                }
                else
                {
                    continue;
                }

                if (sea < 0 || sea >= _seaOpen.Length || _seaOpen[sea] == SeaOpen)
                {
                    continue;
                }

                if (_seaOpen[sea] == 0)
                {
                    _seaOpen[sea] = landRegion + 1;
                }
                else if (_seaOpen[sea] != landRegion + 1)
                {
                    _seaOpen[sea] = SeaOpen;
                }
            }
        }

        internal static NavLayer LandLayer(IWorldView view) => LayerOf(view, Populous.Data.Definitions.NavMedium.Land);

        internal static NavLayer WaterLayer(IWorldView view) => LayerOf(view, Populous.Data.Definitions.NavMedium.Water);

        // The first layer of medium, or null.
        private static NavLayer LayerOf(IWorldView view, Populous.Data.Definitions.NavMedium medium)
        {
            INavLayersView layers = view.Navigation;
            for (int i = 0; i < layers.Count; i++)
            {
                if (layers[i].Definition.Medium == medium)
                {
                    return layers[i];
                }
            }

            return null;
        }

        internal void EnsureLandmasses(int count)
        {
            if (_landmasses.Length < count)
            {
                int size = Math.Max(count, _landmasses.Length * 2);
                Array.Resize(ref _landmasses, size);
            }
        }

        internal ref Landmass EditLandmass(int index) => ref _landmasses[index];

        internal ref CoastPoint EditCoast(int index) => ref _coast[index];

        internal ref ResourceCluster EditCluster(int index) => ref _clusters[index];

        internal ref Choke EditChoke(int index) => ref _chokes[index];

        internal ref TerrainLink EditLink(int index) => ref _links[index];

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _metrics
            writer.Add(_landmasses.Length);
            for (int i = 0; i < _landmasses.Length; i++)
            {
                writer.Add(_landmasses[i]);
            }

            writer.Add(_coast.Length);
            for (int i = 0; i < _coast.Length; i++)
            {
                writer.Add(_coast[i]);
            }

            writer.Add(_clusters.Length);
            for (int i = 0; i < _clusters.Length; i++)
            {
                writer.Add(_clusters[i]);
            }

            writer.Add(_chokes.Length);
            for (int i = 0; i < _chokes.Length; i++)
            {
                writer.Add(_chokes[i]);
            }

            writer.Add(_links.Length);
            for (int i = 0; i < _links.Length; i++)
            {
                writer.Add(_links[i]);
            }

            writer.Add(Version);
            writer.Add(Tick);
            // not saved, fixed at build: Side
            writer.Add(RegionsVersion);
            writer.Add(LandmassCount);
            writer.Add(CoastCount);
            writer.Add(ClusterCount);
            writer.Add(ComponentCount);
            writer.Add(OpenAreaCount);
            writer.Add(ChokeCount);
            writer.Add(LinkCount);
            writer.AddArray(Band);
            writer.AddArray(LandmassOfCell);
            writer.AddArray(LandNodes);
            writer.AddArray(Wood);
            writer.AddArray(Wild);
            writer.AddArray(Sites);
            writer.AddArray(ComponentOfCell);
            writer.AddArray(_seaOpen);
            writer.Add(_seaWaterVersion);
            writer.Add(_seaLandVersion);
            writer.Add(_seaEdges);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            int landmassesCount = reader.ReadCount(1 << 24);
            if (_landmasses.Length != landmassesCount)
            {
                _landmasses = new Landmass[landmassesCount];
            }

            for (int i = 0; i < _landmasses.Length; i++)
            {
                _landmasses[i] = reader.ReadLandmass();
            }

            reader.ExpectCount(_coast.Length);
            for (int i = 0; i < _coast.Length; i++)
            {
                _coast[i] = reader.ReadCoastPoint();
            }

            reader.ExpectCount(_clusters.Length);
            for (int i = 0; i < _clusters.Length; i++)
            {
                _clusters[i] = reader.ReadResourceCluster();
            }

            reader.ExpectCount(_chokes.Length);
            for (int i = 0; i < _chokes.Length; i++)
            {
                _chokes[i] = reader.ReadChoke();
            }

            reader.ExpectCount(_links.Length);
            for (int i = 0; i < _links.Length; i++)
            {
                _links[i] = reader.ReadTerrainLink();
            }

            Version = reader.ReadInt();
            Tick = reader.ReadLong();
            RegionsVersion = reader.ReadInt();
            LandmassCount = reader.ReadInt();
            CoastCount = reader.ReadInt();
            ClusterCount = reader.ReadInt();
            ComponentCount = reader.ReadInt();
            OpenAreaCount = reader.ReadInt();
            ChokeCount = reader.ReadInt();
            LinkCount = reader.ReadInt();
            reader.ReadArray(Band.AsSpan());
            reader.ReadArray(LandmassOfCell.AsSpan());
            reader.ReadArray(LandNodes.AsSpan());
            reader.ReadArray(Wood.AsSpan());
            reader.ReadArray(Wild.AsSpan());
            reader.ReadArray(Sites.AsSpan());
            reader.ReadArray(ComponentOfCell.AsSpan());
            reader.ReadArray(ref _seaOpen, 1 << 24);
            _seaWaterVersion = reader.ReadInt();
            _seaLandVersion = reader.ReadInt();
            _seaEdges = reader.ReadInt();
        }
    }
}
