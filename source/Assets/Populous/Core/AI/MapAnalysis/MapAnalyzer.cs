using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.AI.MapAnalysis
{
    /// <summary>
    /// Builds <see cref="MapFacts"/> as a sliced job shared by every AI (plan F15.4): terrain (bands, walkable nodes, land
    /// masses), then the scenery (wood) and the wild people, then the land mass table, the sea groups, the coast points and
    /// the resource clusters; the new snapshot replaces the old one in one step. Each tick reads at most
    /// <c>analysisCellsPerTick</c> cells (or entity slots; 8 times more until the first snapshot is out, so it is ready in the
    /// opening ticks; modules wait for <see cref="MapFacts.Version"/> &gt; 0). A new run starts
    /// when the terrain or the navigation regions change, or every <c>resourceTicks</c> for the resources.
    /// No allocation after the first run unless the map gains land regions.
    /// </summary>
    public sealed partial class MapAnalyzer : IStateHashable
    {
        private const int CoarseCells = 1 << (MapFacts.CoarseShift * 2);
        private const int NodesPerCoarseSide = 2 << MapFacts.CoarseShift;
        private const int BandShift = 7;
        private const int MaxBand = 7;
        private const int FirstRunSlices = 8;

        private static readonly int[] StepX = { 1, 1, 0, -1, -1, -1, 0, 1 };
        private static readonly int[] StepZ = { 0, 1, 1, 1, 0, -1, -1, -1 };

        private readonly MapMetrics _metrics;
        private readonly int _cellsPerTick;
        private readonly int _resourceTicks;
        private readonly int[] _stack;
        private readonly int[] _seen;
        private readonly int[] _tallyMass = new int[8];
        private readonly int[] _tallyCount = new int[8];
        private MapFacts _back;
        private Stage _stage;
        private int _cursor;
        private bool _dirty = true;
        private bool _changedDuringRun;
        private long _started = long.MinValue;
        private int _graphVersion = -1;
        private int _restarts;

        /// <summary>Runs thrown away in a row because the map changed under them before one is published anyway.</summary>
        public const int MaxRestarts = 2;
        private int _regionsVersion;
        private int _stamp;
        private int[] _nodes = new int[16];
        private long[] _sumX = new long[16];
        private long[] _sumZ = new long[16];
        private int[] _anchor = new int[16];
        private int[] _parent = new int[32];
        private bool[] _hasSea = new bool[16];
        private int[] _coastOf = new int[16];

        /// <summary>
        /// An analyzer for a map of <paramref name="metrics"/>; <paramref name="landBridge"/> = the spell that raises a land
        /// bridge (−1: none), for the terrain links; <paramref name="raise"/> = the spell that raises land out of the sea (−1:
        /// none), for the raise steps.
        /// </summary>
        public MapAnalyzer(MapMetrics metrics, int cellsPerTick, int resourceTicks, int chokeWidth = 4, int neckWidth = 3, int landBridge = -1, int raise = -1)
        {
            _metrics = metrics;
            _chokeWidth = Math.Max(1, chokeWidth);
            _neckWidth = Math.Max(1, neckWidth);
            _landBridge = landBridge;
            _raise = raise;
            int nodesPerSide = metrics.CellsPerSide * 2;
            _label = new int[nodesPerSide * nodesPerSide];
            _queue = new int[nodesPerSide * nodesPerSide];
            _cellsPerTick = Math.Max(1, cellsPerTick);
            _resourceTicks = Math.Max(1, resourceTicks);
            Current = new MapFacts(metrics);
            _back = new MapFacts(metrics);
            _stack = new int[Current.CellCount];
            _seen = new int[Current.CellCount];
            int cells = metrics.CellsPerSide * metrics.CellsPerSide; // the links stage's per-cell arrays, sized now (0 B per tick)
            _cellMass = new int[cells];
            _shore = new bool[cells];
            _seaOwner = new int[cells];
            _seaSource = new int[cells];
            _seaQueue = new int[cells];
        }

        private enum Stage
        {
            Idle = 0,
            Terrain = 1,
            Scenery = 2,
            Units = 3,
            Interior = 4,
            Seed = 5,
            Spread = 6,
            Borders = 7,
            Links = 8,
            Finish = 9,
        }

        /// <summary>The latest published snapshot (version 0 until the first run ends).</summary>
        public MapFacts Current { get; private set; }

        /// <summary>Whether a run is in progress.</summary>
        public bool Busy => _stage != Stage.Idle;

        /// <summary>Asks for a new run (the terrain changed).</summary>
        public void MarkTerrainChanged()
        {
            _dirty = true;
            _changedDuringRun |= _stage != Stage.Idle;
        }

        /// <summary>Advances the job by one tick's budget (8 times more until the first snapshot is out).</summary>
        public void Step(IWorldView view)
        {
            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            if (view.Navigation.Graph.Version != _graphVersion)
            {
                _dirty = true;
                _changedDuringRun |= _stage != Stage.Idle;
            }

            if (_stage == Stage.Idle)
            {
                if (!_dirty && view.Tick - _started < _resourceTicks)
                {
                    return;
                }

                Begin(view);
            }

            // The first run (nothing published yet) gets 8 slices a tick: done in the opening ticks without one long tick.
            int budget = _cellsPerTick;
            if (Current.Version == 0)
            {
                budget *= FirstRunSlices;
            }

            Run(view, budget);
        }

        /// <summary>Runs until a snapshot is published (tests, load).</summary>
        public void RunToEnd(IWorldView view)
        {
            if (_stage == Stage.Idle)
            {
                Begin(view);
            }

            Run(view, int.MaxValue);
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Current.Version);
            hasher.Add((int)_stage);
            hasher.Add(_cursor);
            hasher.Add(_linkPhase);
            hasher.Add(_dirty);
            hasher.Add(_started);
            hasher.Add(_restarts);
        }

        private void Begin(IWorldView view)
        {
            _dirty = false;
            _changedDuringRun = false;
            _graphVersion = view.Navigation.Graph.Version;
            _started = view.Tick;
            NavLayer land = MapFacts.LandLayer(view);
            _regionsVersion = land == null ? 0 : land.Regions.Version;
            int regions = land == null ? 0 : land.Regions.RegionCount;
            EnsureRegions(regions);
            Array.Clear(_nodes, 0, regions);
            Array.Clear(_sumX, 0, regions);
            Array.Clear(_sumZ, 0, regions);
            Array.Fill(_anchor, -1, 0, regions);
            Array.Clear(_back.Wood, 0, _back.Wood.Length);
            Array.Clear(_back.Wild, 0, _back.Wild.Length);
            Array.Clear(_back.Sites, 0, _back.Sites.Length);
            _back.LandmassCount = regions;
            _back.RegionsVersion = _regionsVersion;
            _stage = Stage.Terrain;
            _cursor = 0;
        }

        private void Run(IWorldView view, int budget)
        {
            while (budget > 0 && _stage != Stage.Idle)
            {
                switch (_stage)
                {
                    case Stage.Terrain:
                        budget = RunTerrain(view, budget);
                        break;
                    case Stage.Scenery:
                        budget = RunScenery(view, budget);
                        break;
                    case Stage.Units:
                        budget = RunUnits(view, budget);
                        break;
                    case Stage.Interior:
                        budget = RunInterior(view, budget);
                        break;
                    case Stage.Seed:
                        budget = RunSeed(view, budget);
                        break;
                    case Stage.Spread:
                        budget = RunSpread(view, budget);
                        break;
                    case Stage.Borders:
                        budget = RunBorders(view, budget);
                        break;
                    case Stage.Links:
                        budget = RunLinks(view, budget);
                        break;
                    default:
                        Finish(view);
                        budget = 0;
                        break;
                }
            }
        }

        private int RunTerrain(IWorldView view, int budget)
        {
            NavLayer land = MapFacts.LandLayer(view);
            HeightLayer heights = view.Map.Heights;
            int side = _back.Side;
            while (budget > 0 && _cursor < _back.CellCount)
            {
                int index = _cursor++;
                budget -= CoarseCells;
                int cx = (index % side) << MapFacts.CoarseShift;
                int cz = (index / side) << MapFacts.CoarseShift;
                int highest = 0;
                for (int z = 0; z < (1 << MapFacts.CoarseShift); z++)
                {
                    for (int x = 0; x < (1 << MapFacts.CoarseShift); x++)
                    {
                        highest = Math.Max(highest, heights[(cx + x) & _metrics.CellMask, (cz + z) & _metrics.CellMask]);
                    }
                }

                _back.Band[index] = (byte)Math.Min(MaxBand, highest >> BandShift);
                _back.LandmassOfCell[index] = -1;
                _back.LandNodes[index] = 0;
                if (land != null)
                {
                    CountNodes(land, index, cx << 1, cz << 1);
                }
            }

            if (_cursor >= _back.CellCount)
            {
                _stage = Stage.Scenery;
                _cursor = 0;
            }

            return budget;
        }

        // Walkable nodes of the coarse cell; it belongs to the land mass most of them are on (the first one on a tie).
        private void CountNodes(NavLayer land, int index, int nx, int nz)
        {
            NavMetrics nav = land.Grid.Metrics;
            NavRegions regions = land.Regions;
            int usable = 0;
            int kinds = 0;
            for (int z = 0; z < NodesPerCoarseSide; z++)
            {
                for (int x = 0; x < NodesPerCoarseSide; x++)
                {
                    int node = nav.Wrap(nx + x, nz + z);
                    int compact = regions.CompactIndex(regions.RegionOf(node));
                    if (compact < 0 || compact >= _back.LandmassCount)
                    {
                        continue;
                    }

                    usable++;
                    kinds = Tally(compact, kinds);
                    _nodes[compact]++;
                    if (_anchor[compact] < 0)
                    {
                        _anchor[compact] = index;
                    }

                    WorldOffset offset = _metrics.Offset(_back.CoarseCentre(_anchor[compact]), _back.CoarseCentre(index));
                    _sumX[compact] += offset.RawX;
                    _sumZ[compact] += offset.RawZ;
                }
            }

            int best = -1;
            int bestCount = 0;
            for (int i = 0; i < kinds; i++)
            {
                if (_tallyCount[i] > bestCount)
                {
                    bestCount = _tallyCount[i];
                    best = _tallyMass[i];
                }
            }

            _back.LandmassOfCell[index] = best;
            _back.LandNodes[index] = (byte)usable;
        }

        private int Tally(int mass, int kinds)
        {
            for (int i = 0; i < kinds; i++)
            {
                if (_tallyMass[i] == mass)
                {
                    _tallyCount[i]++;
                    return kinds;
                }
            }

            if (kinds == _tallyMass.Length)
            {
                return kinds;
            }

            _tallyMass[kinds] = mass;
            _tallyCount[kinds] = 1;
            return kinds + 1;
        }

        private int RunScenery(IWorldView view, int budget)
        {
            EntityPoolView<SceneryData> scenery = view.Entities.Scenery;
            while (budget > 0 && _cursor < scenery.HighWater)
            {
                int slot = _cursor++;
                budget--;
                if (scenery.IsAliveSlot(slot))
                {
                    ref readonly SceneryData thing = ref scenery.Read(slot);
                    if (thing.Wood > 0)
                    {
                        _back.Wood[_back.CoarseIndex(thing.Transform.Position)] += thing.Wood;
                    }
                }
            }

            if (_cursor >= scenery.HighWater)
            {
                _stage = Stage.Units;
                _cursor = 0;
            }

            return budget;
        }

        private int RunUnits(IWorldView view, int budget)
        {
            EntityPoolView<UnitData> units = view.Entities.Units;
            while (budget > 0 && _cursor < units.HighWater)
            {
                int slot = _cursor++;
                budget--;
                if (units.IsAliveSlot(slot))
                {
                    ref readonly UnitData unit = ref units.Read(slot);
                    if (unit.Owner.IsNeutral && unit.Health > 0 && view.Definitions.Unit(unit.Definition).Role == UnitRole.Wild)
                    {
                        _back.Wild[_back.CoarseIndex(unit.Transform.Position)]++;
                    }
                }
            }

            if (_cursor >= units.HighWater)
            {
                BeginChokes(view);
            }

            return budget;
        }

        private void Finish(IWorldView view)
        {
            NavLayer regionsLayer = MapFacts.LandLayer(view);
            bool regionsMoved = regionsLayer != null && regionsLayer.Regions.Version != _regionsVersion;
            bool moved = _changedDuringRun || regionsMoved || view.Navigation.Graph.Version != _graphVersion;
            if (moved && Current.Version > 0 && _restarts < MaxRestarts)
            {
                // The map changed under the run: its cells mix before and after. Start again rather than publish it, at
                // most MaxRestarts times in a row (a busy map changes every few seconds: it went 5 minutes unpublished).
                _restarts++;
                _dirty = true;
                _stage = Stage.Idle;
                return;
            }

            _restarts = 0;

            CountSites(view);
            BuildClusters();
            AddNecks();
            _back.Version = Current.Version + 1;
            _back.Tick = view.Tick;
            MapFacts published = _back;
            _back = Current;
            Current = published;
            _stage = Stage.Idle;
            if (moved)
            {
                _dirty = true; // published slightly stale: run again
            }
        }

        private void CountSites(IWorldView view)
        {
            Populous.Simulation.Worship.ISiteBindingsView bindings = view.SiteBindings;
            for (int trigger = 0; trigger < bindings.Count; trigger++)
            {
                EntityId site = bindings.SiteOf(trigger);
                if (site.IsNone)
                {
                    continue;
                }

                if (view.Entities.Scenery.TryRead(site, out int slot))
                {
                    _back.Sites[_back.CoarseIndex(view.Entities.Scenery.Read(slot).Transform.Position)]++;
                }
                else if (view.Entities.Buildings.TryRead(site, out slot))
                {
                    _back.Sites[_back.CoarseIndex(view.Entities.Buildings.Read(slot).Transform.Position)]++;
                }
            }
        }

        // Land masses (walkable land regions), how boats join them (union over the land/water edges of the region graph) and
        // the coast points (the graph's shore points, land side first).
        private void BuildLandmasses(IWorldView view)
        {
            int count = _back.LandmassCount;
            _back.EnsureLandmasses(count);
            INavLayersView layers = view.Navigation;
            NavLayer land = MapFacts.LandLayer(view);
            NavLayer water = null;
            int landIndex = -1;
            int waterIndex = -1;
            for (int i = 0; i < layers.Count; i++)
            {
                if (layers[i] == land)
                {
                    landIndex = i;
                }
                else if (water == null && layers[i].Definition.Medium == NavMedium.Water)
                {
                    water = layers[i];
                    waterIndex = i;
                }
            }

            int seas = water == null ? 0 : water.Regions.RegionCount;
            EnsureUnion(count + seas);
            for (int i = 0; i < count + seas; i++)
            {
                _parent[i] = i;
            }

            Array.Clear(_hasSea, 0, count);
            Array.Clear(_coastOf, 0, count);
            RegionGraph graph = layers.Graph;
            int coast = 0;
            if (water != null && land != null)
            {
                for (int edge = 0; edge < graph.EdgeCount; edge++)
                {
                    graph.EdgeEnds(edge, out int layerA, out int regionA, out int layerB, out int regionB);
                    bool landFirst = layerA == landIndex && layerB == waterIndex;
                    if (!landFirst && !(layerA == waterIndex && layerB == landIndex))
                    {
                        continue;
                    }

                    int landRegion = regionA;
                    int seaRegion = regionB;
                    if (!landFirst)
                    {
                        landRegion = regionB;
                        seaRegion = regionA;
                    }

                    int mass = land.Regions.CompactIndex(landRegion);
                    int sea = water.Regions.CompactIndex(seaRegion);
                    if (mass < 0 || mass >= count || sea < 0 || sea >= seas)
                    {
                        continue;
                    }

                    _hasSea[mass] = true;
                    Union(mass, count + sea);
                }

                // Round robin over the edges (point 0 of every edge, then point 1 …) so the cap spreads over every coast.
                bool more = true;
                for (int p = 0; more && coast < MapFacts.MaxCoastPoints; p++)
                {
                    more = false;
                    for (int edge = 0; edge < graph.EdgeCount && coast < MapFacts.MaxCoastPoints; edge++)
                    {
                        if (p >= graph.ShorePointCount(edge))
                        {
                            continue;
                        }

                        graph.EdgeEnds(edge, out int layerA, out int regionA, out int layerB, out int regionB);
                        bool landFirst = layerA == landIndex && layerB == waterIndex;
                        if (!landFirst && !(layerA == waterIndex && layerB == landIndex))
                        {
                            continue;
                        }

                        int mass = land.Regions.CompactIndex(landFirst ? regionA : regionB);
                        if (mass < 0 || mass >= count)
                        {
                            continue;
                        }

                        more = true;
                        graph.ShorePoint(edge, p, out int nodeA, out int nodeB);
                        int landNode = nodeA;
                        int waterNode = nodeB;
                        if (!landFirst)
                        {
                            landNode = nodeB;
                            waterNode = nodeA;
                        }

                        _back.EditCoast(coast++) = new CoastPoint(mass, Find(mass), land.Grid.Metrics.CenterOf(landNode),
                            water.Grid.Metrics.CenterOf(waterNode));
                        _coastOf[mass]++;
                    }
                }
            }

            _back.CoastCount = coast;
            for (int mass = 0; mass < count; mass++)
            {
                WorldCoord centre = default;
                if (_nodes[mass] > 0 && _anchor[mass] >= 0)
                {
                    WorldOffset mean = WorldOffset.FromRaw((int)(_sumX[mass] / _nodes[mass]), (int)(_sumZ[mass] / _nodes[mass]));
                    centre = _metrics.Wrap(_back.CoarseCentre(_anchor[mass]) + mean);
                }

                int group = -1;
                if (_hasSea[mass])
                {
                    group = Find(mass);
                }

                _back.EditLandmass(mass) = new Landmass(_nodes[mass], centre, group, _coastOf[mass], 0);
            }

            for (int cell = 0; cell < _back.CellCount; cell++)
            {
                int mass = _back.LandmassOfCell[cell];
                if (mass >= 0 && _back.Wood[cell] > 0)
                {
                    ref Landmass entry = ref _back.EditLandmass(mass);
                    entry = new Landmass(entry.Nodes, entry.Centre, entry.SeaGroup, entry.CoastPoints, entry.Wood + _back.Wood[cell]);
                }
            }
        }

        // Neighbouring coarse cells (8 ways, wrapped) of one land mass holding the same resource make one cluster.
        private void BuildClusters()
        {
            int clusters = 0;
            clusters = Cluster(ResourceKind.Wood, _back.Wood, clusters);
            clusters = Cluster(ResourceKind.Wildmen, _back.Wild, clusters);
            clusters = Cluster(ResourceKind.Site, _back.Sites, clusters);
            _back.ClusterCount = clusters;
        }

        private int Cluster(ResourceKind kind, int[] amounts, int clusters)
        {
            int side = _back.Side;
            _stamp++;
            for (int start = 0; start < amounts.Length && clusters < MapFacts.MaxClusters; start++)
            {
                if (amounts[start] <= 0 || _seen[start] == _stamp)
                {
                    continue;
                }

                int mass = _back.LandmassOfCell[start];
                WorldCoord anchor = _back.CoarseCentre(start);
                long sumX = 0;
                long sumZ = 0;
                long total = 0;
                int cells = 0;
                int top = 0;
                _stack[top++] = start;
                _seen[start] = _stamp;
                while (top > 0)
                {
                    int cell = _stack[--top];
                    int amount = amounts[cell];
                    WorldOffset offset = _metrics.Offset(anchor, _back.CoarseCentre(cell));
                    sumX += (long)offset.RawX * amount;
                    sumZ += (long)offset.RawZ * amount;
                    total += amount;
                    cells++;
                    int x = cell % side;
                    int z = cell / side;
                    for (int d = 0; d < StepX.Length; d++)
                    {
                        int next = ((x + StepX[d] + side) % side) + (((z + StepZ[d] + side) % side) * side);
                        if (_seen[next] != _stamp && amounts[next] > 0 && _back.LandmassOfCell[next] == mass)
                        {
                            _seen[next] = _stamp;
                            _stack[top++] = next;
                        }
                    }
                }

                WorldOffset mean = WorldOffset.FromRaw((int)(sumX / total), (int)(sumZ / total));
                int clamped = (int)Math.Min(int.MaxValue, total);
                _back.EditCluster(clusters++) = new ResourceCluster(kind, _metrics.Wrap(anchor + mean), clamped, cells, mass);
            }

            return clusters;
        }

        private void EnsureRegions(int regions)
        {
            if (_nodes.Length >= regions)
            {
                return;
            }

            int size = Math.Max(regions, _nodes.Length * 2);
            _nodes = new int[size];
            _sumX = new long[size];
            _sumZ = new long[size];
            _anchor = new int[size];
            _hasSea = new bool[size];
            _coastOf = new int[size];
        }

        private void EnsureUnion(int size)
        {
            if (_parent.Length < size)
            {
                _parent = new int[Math.Max(size, _parent.Length * 2)];
            }
        }

        private int Find(int i)
        {
            while (_parent[i] != i)
            {
                _parent[i] = _parent[_parent[i]];
                i = _parent[i];
            }

            return i;
        }

        private void Union(int a, int b)
        {
            int ra = Find(a);
            int rb = Find(b);
            if (ra != rb)
            {
                _parent[Math.Max(ra, rb)] = Math.Min(ra, rb);
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _chokeWidth
            // not saved, fixed at build: _neckWidth
            // not saved, fixed at build: _landBridge, _raise
            writer.AddArray(_label);
            writer.AddArray(_queue);
            writer.AddArray(_chokeScore);
            writer.AddArray(_componentSize);
            writer.Add(_components);
            writer.Add(_head);
            writer.Add(_tail);
            writer.Add(_chokes);
            // not saved, fixed at build: _metrics
            // not saved, fixed at build: _cellsPerTick
            // not saved, fixed at build: _resourceTicks
            writer.AddArray(_stack);
            writer.AddArray(_seen);
            writer.AddArray(_tallyMass);
            writer.AddArray(_tallyCount);
            _back.WriteState(writer); // the facts being built (double buffer with Current)
            writer.Add((int)_stage);
            writer.Add(_cursor);
            writer.Add(_dirty);
            writer.Add(_changedDuringRun);
            writer.Add(_started);
            writer.Add(_graphVersion);
            writer.Add(_restarts);
            writer.Add(_regionsVersion);
            writer.Add(_stamp);
            writer.AddArray(_nodes);
            writer.AddArray(_sumX);
            writer.AddArray(_sumZ);
            writer.AddArray(_anchor);
            writer.AddArray(_parent);
            writer.AddArray(_hasSea);
            writer.AddArray(_coastOf);
            Current.WriteState(writer);
            writer.Add(_links);
            writer.Add(_plainRange);
            writer.Add(_reachCells);
            writer.Add(_linkPhase);
            writer.AddArray(_cellMass);
            writer.AddArray(_shore);
            writer.AddArray(_nearCell);
            writer.AddArray(_nearGap);
            writer.AddArray(_spotFrom);
            writer.AddArray(_spotTo);
            writer.AddArray(_spotNear);
            writer.AddArray(_spotFar);
            writer.AddArray(_spotGap);
            writer.Add(_spots);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_label.AsSpan());
            reader.ReadArray(_queue.AsSpan());
            reader.ReadArray(_chokeScore.AsSpan());
            reader.ReadArray(ref _componentSize, 1 << 24);
            _components = reader.ReadInt();
            _head = reader.ReadInt();
            _tail = reader.ReadInt();
            _chokes = reader.ReadInt();
            reader.ReadArray(_stack.AsSpan());
            reader.ReadArray(_seen.AsSpan());
            reader.ReadArray(_tallyMass.AsSpan());
            reader.ReadArray(_tallyCount.AsSpan());
            _back.ReadState(reader);
            _stage = (Populous.AI.MapAnalysis.MapAnalyzer.Stage)reader.ReadInt();
            _cursor = reader.ReadInt();
            _dirty = reader.ReadBool();
            _changedDuringRun = reader.ReadBool();
            _started = reader.ReadLong();
            _graphVersion = reader.ReadInt();
            _restarts = reader.ReadInt();
            _regionsVersion = reader.ReadInt();
            _stamp = reader.ReadInt();
            reader.ReadArray(ref _nodes, 1 << 24);
            reader.ReadArray(ref _sumX, 1 << 24);
            reader.ReadArray(ref _sumZ, 1 << 24);
            reader.ReadArray(ref _anchor, 1 << 24);
            reader.ReadArray(ref _parent, 1 << 24);
            reader.ReadArray(ref _hasSea, 1 << 24);
            reader.ReadArray(ref _coastOf, 1 << 24);
            Current.ReadState(reader);
            _links = reader.ReadInt();
            _plainRange = reader.ReadInt();
            _reachCells = reader.ReadInt();
            _linkPhase = reader.ReadInt();
            reader.ReadArray(ref _cellMass, 1 << 24);
            reader.ReadArray(ref _shore, 1 << 24);
            reader.ReadArray(ref _nearCell, 1 << 24);
            reader.ReadArray(ref _nearGap, 1 << 24);
            reader.ReadArray(_spotFrom.AsSpan());
            reader.ReadArray(_spotTo.AsSpan());
            reader.ReadArray(_spotNear.AsSpan());
            reader.ReadArray(_spotFar.AsSpan());
            reader.ReadArray(_spotGap.AsSpan());
            _spots = reader.ReadInt();
        }
    }
}
