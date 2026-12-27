using System;
using System.Collections.Generic;
using Populous.Core.Collections;
using Populous.Core.Hashing;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Regions of every layer as nodes of one graph (plan F7.3, D6). A land region and a water region that touch are
    /// joined by an edge that keeps up to N shore points spread along their shared coast; one virtual air region is
    /// linked to every region (a flyer takes off where it is and lands at the usable land node nearest the goal).
    /// <see cref="FindTrip"/> says at once whether a goal can be reached with the allowed layers and returns the legs:
    /// fewest layer changes first, then the shortest straight distance between the points. F7 answers; F12 executes trips.
    /// Rebuilt when any layer's regions change. The shore nodes of every land/water pair are kept per node and found again
    /// only in the blocks that changed since the last rebuild (plan F18.1 P3), so a rebuild walks the coast, not the map.
    /// <see cref="FindTrip"/> allocates nothing.
    /// </summary>
    public sealed class RegionGraph : IStateHashable
    {
        // Priority = layer changes × 2^24 + octile distance (10 per node).
        private const int ChangeCost = 1 << 24;
        private const int LandingRing = 64;

        private static readonly int[] StepX = { 1, 0, -1, 0 };
        private static readonly int[] StepZ = { 0, 1, 0, -1 };

        private readonly NavLayers _layers;
        private readonly int _maxShorePoints;
        private readonly int[] _layerOffset;
        private readonly Dictionary<long, int> _edgeOf = new Dictionary<long, int>();
        private readonly List<int> _edgeA = new List<int>();
        private readonly List<int> _edgeB = new List<int>();
        private readonly List<int> _edgePairs = new List<int>();
        private readonly List<int> _edgeKept = new List<int>();
        private readonly IntMinHeap _heap = new IntMinHeap(256);
        private readonly int[] _pairLand;
        private readonly int[] _pairWater;
        private readonly byte[][] _shoreMask;
        private readonly int[][] _shoreNodes;
        private readonly BlockRange _dirty;
        private int[] _scan = Array.Empty<int>();
        private int _scanCount;
        private int[] _points = Array.Empty<int>();
        private int[] _seen = Array.Empty<int>();
        private int[] _fill = Array.Empty<int>();
        private int[] _graphLayer = Array.Empty<int>();
        private int[] _graphRegion = Array.Empty<int>();
        private int[] _adjStart = Array.Empty<int>();
        private int[] _adjEdge = Array.Empty<int>();
        private int[] _cost = Array.Empty<int>();
        private int[] _pos = Array.Empty<int>();
        private int[] _leave = Array.Empty<int>();
        private int[] _prev = Array.Empty<int>();
        private int[] _stamp = Array.Empty<int>();
        private int[] _target = Array.Empty<int>();
        private int _search;
        private int _regionCount;

        /// <summary>The graph of <paramref name="layers"/>, built at once.</summary>
        public RegionGraph(NavLayers layers, int maxShorePointsPerEdge = NavigationRules.DefaultShorePointsPerEdge)
        {
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            if (maxShorePointsPerEdge < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxShorePointsPerEdge));
            }

            _maxShorePoints = maxShorePointsPerEdge;
            _layerOffset = new int[layers.Count];
            int pairs = 0;
            for (int l = 0; l < layers.Count; l++)
            {
                for (int w = 0; w < layers.Count; w++)
                {
                    pairs += IntMath.Bit(IsShorePair(l, w));
                }
            }

            _pairLand = new int[pairs];
            _pairWater = new int[pairs];
            _shoreMask = new byte[pairs][];
            _shoreNodes = new int[pairs][];
            NavMetrics m = layers.Metrics;
            for (int l = 0, p = 0; l < layers.Count; l++)
            {
                for (int w = 0; w < layers.Count; w++)
                {
                    if (IsShorePair(l, w))
                    {
                        _pairLand[p] = l;
                        _pairWater[p] = w;
                        _shoreMask[p] = new byte[m.NodeCount];
                        _shoreNodes[p] = new int[m.BlockCount];
                        p++;
                    }
                }
            }

            _dirty = new BlockRange(m);
            Rebuild();
        }

        /// <summary>Grows on every rebuild.</summary>
        public int Version { get; private set; }

        /// <summary>Edges between land and water regions.</summary>
        public int EdgeCount => _edgeA.Count;

        /// <summary>Shore points kept on edge <paramref name="edge"/>.</summary>
        public int ShorePointCount(int edge) => _edgeKept[edge];

        /// <summary>
        /// Shore point <paramref name="index"/> of <paramref name="edge"/>: the land-side node and the water-side node, in
        /// the order of the edge's two regions.
        /// </summary>
        public void ShorePoint(int edge, int index, out int nodeA, out int nodeB)
        {
            int at = ((edge * _maxShorePoints) + index) * 2;
            nodeA = _points[at];
            nodeB = _points[at + 1];
        }

        /// <summary>The layers and regions joined by <paramref name="edge"/>.</summary>
        public void EdgeEnds(int edge, out int layerA, out int regionA, out int layerB, out int regionB)
        {
            layerA = _graphLayer[_edgeA[edge]];
            regionA = _graphRegion[_edgeA[edge]];
            layerB = _graphLayer[_edgeB[edge]];
            regionB = _graphRegion[_edgeB[edge]];
        }

        /// <summary>Builds the graph from the layers' current grids and regions.</summary>
        public void Rebuild()
        {
            _dirty.AddAll();
            RebuildChanged();
        }

        /// <summary>
        /// Notes that the grids of <paramref name="blocks"/> changed: their shore nodes (and those of their neighbours, across
        /// the border) are found again by the next rebuild. Every grid change must be noted, whether or not a rebuild follows.
        /// </summary>
        public void MarkChanged(BlockRange blocks)
        {
            if (blocks == null)
            {
                throw new ArgumentNullException(nameof(blocks));
            }

            _dirty.AddGrown(blocks);
        }

        /// <summary>Builds the graph from the layers' current regions, finding shore nodes again only where <see cref="MarkChanged"/> said.</summary>
        public void RebuildChanged()
        {
            UpdateShores();
            int total = 0;
            for (int l = 0; l < _layers.Count; l++)
            {
                _layerOffset[l] = total;
                total += _layers[l].Regions.RegionCount;
            }

            _regionCount = total;
            int nodes = total + 2; // + air + finish
            EnsureNodes(nodes);
            for (int l = 0; l < _layers.Count; l++)
            {
                NavRegions regions = _layers[l].Regions;
                for (int i = 0; i < regions.RegionCount; i++)
                {
                    _graphLayer[_layerOffset[l] + i] = l;
                    _graphRegion[_layerOffset[l] + i] = regions.RegionAt(i);
                }
            }

            _graphLayer[total] = TripLeg.AirLayer;
            _graphRegion[total] = 0;
            _edgeOf.Clear();
            _edgeA.Clear();
            _edgeB.Clear();
            _edgePairs.Clear();
            _edgeKept.Clear();

            // Pass 1 counts the shore pairs of every edge, pass 2 keeps up to N of them spread evenly.
            ScanShores();
            int edges = _edgeA.Count;
            if (_points.Length < edges * _maxShorePoints * 2)
            {
                _points = new int[Math.Max(edges * _maxShorePoints * 2, _points.Length * 2)];
            }

            for (int e = 0; e < edges; e++)
            {
                _edgeKept.Add(0);
            }

            if (_seen.Length < edges)
            {
                _seen = new int[Math.Max(edges, _seen.Length * 2)];
            }

            Array.Clear(_seen, 0, edges);
            KeepShorePoints();

            // Adjacency (both directions) in edge order.
            Array.Clear(_adjStart, 0, _adjStart.Length);
            if (_adjEdge.Length < edges * 2)
            {
                _adjEdge = new int[Math.Max(edges * 2, 16)];
            }

            for (int e = 0; e < edges; e++)
            {
                _adjStart[_edgeA[e] + 1]++;
                _adjStart[_edgeB[e] + 1]++;
            }

            for (int i = 1; i < _adjStart.Length; i++)
            {
                _adjStart[i] += _adjStart[i - 1];
            }

            if (_fill.Length < nodes)
            {
                _fill = new int[_graphLayer.Length];
            }

            Array.Clear(_fill, 0, nodes);
            for (int e = 0; e < edges; e++)
            {
                _adjEdge[_adjStart[_edgeA[e]] + _fill[_edgeA[e]]++] = e;
                _adjEdge[_adjStart[_edgeB[e]] + _fill[_edgeB[e]]++] = e;
            }

            Version++;
        }

        /// <summary>
        /// Finds a trip from <paramref name="from"/> on layer <paramref name="fromLayer"/> to <paramref name="to"/> using only the
        /// <paramref name="allowed"/> layers (and the air if allowed): fewest layer changes, then the shortest straight
        /// distance; ties by region order. Writes the legs and returns their count; 0 when unreachable; minus the count
        /// needed when <paramref name="legs"/> is too short.
        /// </summary>
        public int FindTrip(int fromLayer, WorldCoord from, WorldCoord to, NavLayerMask allowed, Span<TripLeg> legs)
        {
            if (fromLayer < 0 || fromLayer >= _layers.Count || !allowed.Allows(fromLayer))
            {
                return 0;
            }

            NavMetrics m = _layers[0].Grid.Metrics;
            int startNode = m.NodeOf(from);
            int goalNode = m.NodeOf(to);
            int startRegion = RegionFor(fromLayer, startNode);
            if (startRegion == 0)
            {
                return 0;
            }

            int air = _regionCount;
            int finish = _regionCount + 1;
            _search++;
            for (int l = 0; l < _layers.Count; l++)
            {
                if (allowed.Allows(l))
                {
                    int region = RegionFor(l, goalNode);
                    if (region != 0)
                    {
                        _target[Index(l, region)] = _search;
                    }
                }
            }

            int landing = allowed.AllowsAir ? LandingNode(goalNode) : -1;
            _heap.Clear();
            int start = Index(fromLayer, startRegion);
            Visit(start, 0, startNode, startNode, -1);
            _heap.Push(0, start);
            while (_heap.Count > 0)
            {
                int g = _heap.Pop(out int cost);
                if (cost != _cost[g])
                {
                    continue;
                }

                if (g == finish)
                {
                    return WriteLegs(from, to, finish, landing, legs);
                }

                int pos = _pos[g];
                if (g == air)
                {
                    Relax(finish, cost + ChangeCost + m.OctileDistance(pos, landing), landing, landing, g);
                    continue;
                }

                if (_target[g] == _search)
                {
                    Relax(finish, cost + m.OctileDistance(pos, goalNode), goalNode, goalNode, g);
                }

                if (allowed.AllowsAir && landing >= 0)
                {
                    Relax(air, cost + ChangeCost, pos, pos, g);
                }

                for (int i = _adjStart[g]; i < _adjStart[g + 1]; i++)
                {
                    int e = _adjEdge[i];
                    bool fromA = _edgeA[e] == g;
                    int other = fromA ? _edgeB[e] : _edgeA[e];
                    if (!allowed.Allows(_graphLayer[other]))
                    {
                        continue;
                    }

                    int bestHere = -1;
                    int bestThere = -1;
                    int bestDistance = int.MaxValue;
                    for (int k = 0; k < _edgeKept[e]; k++)
                    {
                        ShorePoint(e, k, out int a, out int b);
                        int here = fromA ? a : b;
                        int distance = m.OctileDistance(pos, here);
                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            bestHere = here;
                            bestThere = fromA ? b : a;
                        }
                    }

                    if (bestHere >= 0)
                    {
                        Relax(other, cost + ChangeCost + bestDistance, bestThere, bestHere, g);
                    }
                }
            }

            return 0;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Version);
            hasher.Add(_edgeA.Count);
        }

        private int Index(int layer, int region) => _layerOffset[layer] + _layers[layer].Regions.CompactIndex(region);

        private int RegionFor(int layer, int node)
        {
            NavRegions regions = _layers[layer].Regions;
            return _layers[layer].Definition.Medium == NavMedium.Water ? regions.AttachedRegion(node) : regions.RegionOf(node);
        }

        // The usable node of the first land layer nearest the goal (the goal itself when usable); the goal on a map without land layers.
        private int LandingNode(int goalNode)
        {
            for (int l = 0; l < _layers.Count; l++)
            {
                NavLayer layer = _layers[l];
                if (layer.Definition.Medium != NavMedium.Land)
                {
                    continue;
                }

                if (layer.Grid.IsUsable(goalNode))
                {
                    return goalNode;
                }

                int best = layer.NearestUsable(goalNode, LandingRing);
                return best >= 0 ? best : goalNode;
            }

            return goalNode;
        }

        private void Visit(int g, int cost, int pos, int leave, int prev)
        {
            _stamp[g] = _search;
            _cost[g] = cost;
            _pos[g] = pos;
            _leave[g] = leave;
            _prev[g] = prev;
        }

        private void Relax(int g, int cost, int pos, int leave, int prev)
        {
            if (_stamp[g] == _search && _cost[g] <= cost)
            {
                return;
            }

            Visit(g, cost, pos, leave, prev);
            _heap.Push(cost, g);
        }

        private int WriteLegs(WorldCoord from, WorldCoord to, int finish, int landing, Span<TripLeg> legs)
        {
            int count = 0;
            for (int g = _prev[finish]; g >= 0; g = _prev[g])
            {
                count++;
            }

            if (count > legs.Length)
            {
                return -count;
            }

            NavMetrics m = _layers[0].Grid.Metrics;
            int i = count - 1;
            int next = finish;
            for (int g = _prev[finish]; g >= 0; g = _prev[g])
            {
                // A leg leaves at the node recorded on the next graph node (its side of the shore), or at the goal.
                WorldCoord exit = next == finish ? (g == _regionCount ? m.CenterOf(landing) : to) : m.CenterOf(_leave[next]);
                WorldCoord entry = _prev[g] < 0 ? from : m.CenterOf(_pos[g]);
                legs[i--] = new TripLeg(_graphLayer[g], _graphRegion[g], entry, exit);
                next = g;
            }

            return count;
        }

        private void EnsureNodes(int nodes)
        {
            if (_graphLayer.Length >= nodes)
            {
                return;
            }

            int size = Math.Max(nodes, _graphLayer.Length * 2);
            _graphLayer = new int[size];
            _graphRegion = new int[size];
            _adjStart = new int[size + 1];
            _cost = new int[size];
            _pos = new int[size];
            _leave = new int[size];
            _prev = new int[size];
            _stamp = new int[size];
            _target = new int[size];
            _search = 0;
        }

        private bool IsShorePair(int land, int water) =>
            _layers[land].Definition.Medium == NavMedium.Land && _layers[water].Definition.Medium == NavMedium.Water;

        // Shore mask of every node of the dirty blocks: bit d when the node is usable land and its neighbour d has water.
        private void UpdateShores()
        {
            if (_dirty.Count == 0)
            {
                return;
            }

            NavMetrics m = _layers.Metrics;
            for (int p = 0; p < _pairLand.Length; p++)
            {
                NavGrid land = _layers[_pairLand[p]].Grid;
                NavGrid water = _layers[_pairWater[p]].Grid;
                byte[] mask = _shoreMask[p];
                for (int block = _dirty.Next(-1); block >= 0; block = _dirty.Next(block))
                {
                    int origin = m.BlockOrigin(block);
                    int x0 = m.X(origin);
                    int z0 = m.Z(origin);
                    int count = 0;
                    for (int dz = 0; dz < NavMetrics.BlockSize; dz++)
                    {
                        for (int dx = 0; dx < NavMetrics.BlockSize; dx++)
                        {
                            int x = x0 + dx;
                            int z = z0 + dz;
                            int node = m.Wrap(x, z);
                            int bits = 0;
                            if (land.IsUsable(node))
                            {
                                for (int d = 0; d < 4; d++)
                                {
                                    bits |= IntMath.Bit(water.HasMedium(m.Wrap(x + StepX[d], z + StepZ[d]))) << d;
                                }
                            }

                            mask[node] = (byte)bits;
                            count += IntMath.Bit(bits != 0);
                        }
                    }

                    _shoreNodes[p][block] = count;
                }
            }

            _dirty.Clear();
        }

        // Pass 1, in node order then direction (the order of the shore points): the edge of every shore pair, counted.
        private void ScanShores()
        {
            _scanCount = 0;
            NavMetrics m = _layers.Metrics;
            for (int p = 0; p < _pairLand.Length; p++)
            {
                int l = _pairLand[p];
                int w = _pairWater[p];
                NavRegions landRegions = _layers[l].Regions;
                NavRegions waterRegions = _layers[w].Regions;
                byte[] mask = _shoreMask[p];
                int[] shoreNodes = _shoreNodes[p];
                for (int z = 0; z < m.NodesPerSide; z++)
                {
                    int blockRow = (z >> NavMetrics.BlockSizeShift) << m.BlockShift;
                    for (int bx = 0; bx < m.BlocksPerSide; bx++)
                    {
                        if (shoreNodes[blockRow + bx] == 0)
                        {
                            continue;
                        }

                        int first = (bx << NavMetrics.BlockSizeShift) + (z << m.NodeShift);
                        for (int node = first; node < first + NavMetrics.BlockSize; node++)
                        {
                            int bits = mask[node];
                            if (bits == 0)
                            {
                                continue;
                            }

                            int x = m.X(node);
                            for (int d = 0; d < 4; d++)
                            {
                                if ((bits & (1 << d)) == 0)
                                {
                                    continue;
                                }

                                int next = m.Wrap(x + StepX[d], z + StepZ[d]);
                                int waterRegion = waterRegions.AttachedRegion(next);
                                if (waterRegion == 0)
                                {
                                    continue;
                                }

                                int a = Index(l, landRegions.RegionOf(node));
                                int b = Index(w, waterRegion);
                                long key = ((long)a << 32) | (uint)b;
                                int edge;
                                if (_edgeOf.TryGetValue(key, out edge))
                                {
                                    _edgePairs[edge]++;
                                }
                                else
                                {
                                    edge = _edgeA.Count;
                                    _edgeOf.Add(key, edge);
                                    _edgeA.Add(a);
                                    _edgeB.Add(b);
                                    _edgePairs.Add(1);
                                }

                                AddScan(edge, node, next);
                            }
                        }
                    }
                }
            }
        }

        // Pass 2: up to N points of every edge, spread evenly over its pairs.
        private void KeepShorePoints()
        {
            for (int i = 0; i < _scanCount; i += 3)
            {
                int e = _scan[i];
                int k = _seen[e]++;
                long pairs = _edgePairs[e];
                bool take = pairs <= _maxShorePoints || k == 0 || (k * (long)_maxShorePoints / pairs) != ((k - 1) * (long)_maxShorePoints / pairs);
                if (take && _edgeKept[e] < _maxShorePoints)
                {
                    int at = ((e * _maxShorePoints) + _edgeKept[e]) * 2;
                    _points[at] = _scan[i + 1];
                    _points[at + 1] = _scan[i + 2];
                    _edgeKept[e]++;
                }
            }
        }

        private void AddScan(int edge, int node, int next)
        {
            if (_scanCount + 3 > _scan.Length)
            {
                Array.Resize(ref _scan, Math.Max(_scan.Length * 2, 3 * 1024));
            }

            _scan[_scanCount] = edge;
            _scan[_scanCount + 1] = node;
            _scan[_scanCount + 2] = next;
            _scanCount += 3;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _maxShorePoints
            writer.AddArray(_layerOffset);
            writer.AddArray(_pairLand);
            writer.AddArray(_pairWater);
            writer.AddArray(_graphLayer);
            writer.AddArray(_graphRegion);
            writer.AddArray(_adjStart);
            writer.AddArray(_adjEdge);
            writer.Add(_search);
            writer.Add(_regionCount);
            writer.Add(Version);
            writer.Add(_edgeOf.Count);
            foreach (KeyValuePair<long, int> edge in _edgeOf)
            {
                writer.Add(edge.Key);
                writer.Add(edge.Value);
            }

            WriteList(writer, _edgeA);
            WriteList(writer, _edgeB);
            WriteList(writer, _edgePairs);
            WriteList(writer, _edgeKept);
            writer.AddArray(_points); // the kept shore points ShorePoint reads (filled by RebuildChanged, not scratch)
            writer.Add(_shoreMask.Length);
            for (int i = 0; i < _shoreMask.Length; i++)
            {
                writer.Add(_shoreMask[i] != null);
                if (_shoreMask[i] != null)
                {
                    writer.AddBytes(_shoreMask[i]);
                    writer.AddArray(_shoreNodes[i]);
                }
            }

            _dirty.WriteState(writer);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_layerOffset.AsSpan());
            reader.ReadArray(_pairLand.AsSpan());
            reader.ReadArray(_pairWater.AsSpan());
            reader.ReadArray(ref _graphLayer, 1 << 24);
            reader.ReadArray(ref _graphRegion, 1 << 24);
            reader.ReadArray(ref _adjStart, 1 << 24);
            reader.ReadArray(ref _adjEdge, 1 << 24);
            _search = reader.ReadInt();
            _regionCount = reader.ReadInt();
            Version = reader.ReadInt();
            _edgeOf.Clear();
            int edges = reader.ReadCount(1 << 24);
            for (int i = 0; i < edges; i++)
            {
                long key = reader.ReadLong();
                _edgeOf.Add(key, reader.ReadInt());
            }

            ReadList(reader, _edgeA);
            ReadList(reader, _edgeB);
            ReadList(reader, _edgePairs);
            ReadList(reader, _edgeKept);
            // Older saves have no shore points: World.ReadState rebuilds the graph once the rest is read.
            if (Populous.Simulation.Saving.WorldLayout.Of(reader) >= Populous.Simulation.Saving.WorldLayout.ShorePoints)
            {
                reader.ReadArray(ref _points, 1 << 26);
                if (_points.Length < _edgeA.Count * _maxShorePoints * 2)
                {
                    throw new StateFormatException("shore points of " + _points.Length + " values for " + _edgeA.Count + " edges");
                }
            }

            reader.ExpectCount(_shoreMask.Length);
            for (int i = 0; i < _shoreMask.Length; i++)
            {
                if (reader.ReadBool() != (_shoreMask[i] != null))
                {
                    throw new StateFormatException("the save's shore layers are not this match's");
                }

                if (_shoreMask[i] != null)
                {
                    ReadOnlySpan<byte> mask = reader.ReadBytes(_shoreMask[i].Length);
                    if (mask.Length != _shoreMask[i].Length)
                    {
                        throw new StateFormatException("shore mask of " + mask.Length + " nodes");
                    }

                    mask.CopyTo(_shoreMask[i]);
                    reader.ReadArray(_shoreNodes[i].AsSpan());
                }
            }

            _dirty.ReadState(reader);
        }

        private static void WriteList(StateWriter writer, List<int> list)
        {
            writer.Add(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                writer.Add(list[i]);
            }
        }

        private static void ReadList(StateReader reader, List<int> list)
        {
            list.Clear();
            int count = reader.ReadCount(1 << 24);
            for (int i = 0; i < count; i++)
            {
                list.Add(reader.ReadInt());
            }
        }
    }
}
