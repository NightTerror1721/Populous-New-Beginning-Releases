using System;
using Populous.Simulation;
using Populous.Simulation.Navigation;

namespace Populous.AI.MapAnalysis
{
    // Choke points (design part ChokeFinder), on the land layer's nodes, in four sliced stages:
    // Interior: flood the open areas (walkable nodes whose clearance reaches chokeWidth) into components;
    // Seed: components smaller than a choke square are dropped (their nodes become narrow land);
    // Spread: breadth-first from every open area over the narrow land (each narrow node joins the nearest area);
    // Borders: where two areas meet, the meeting node with the most clearance is the choke between them (one per pair);
    // each coarse cell also takes the component most of its nodes are in.
    public sealed partial class MapAnalyzer
    {
        private const int MaxClearanceUsed = 7;
        private static readonly int[] NeighbourX = { 1, -1, 0, 0 };
        private static readonly int[] NeighbourZ = { 0, 0, 1, -1 };

        private readonly int _chokeWidth;
        private readonly int _neckWidth;
        private readonly int _landBridge;
        private readonly int _raise;
        private readonly int[] _label;
        private readonly int[] _queue;
        private readonly int[] _chokeScore = new int[MapFacts.MaxChokes];
        private int[] _componentSize = new int[64];
        private int _components;
        private int _head;
        private int _tail;
        private int _chokes;

        private int MinComponentNodes => 4 * _chokeWidth * _chokeWidth;

        private void BeginChokes(IWorldView view)
        {
            _cursor = 0;
            _head = 0;
            _tail = 0;
            _components = 0;
            _chokes = 0;
            Array.Fill(_label, -1);
            Array.Fill(_back.ComponentOfCell, -1);
            NavLayer land = MapFacts.LandLayer(view);
            _stage = land == null || land.Grid.Metrics.NodeCount != _label.Length ? Stage.Links : Stage.Interior;
            if (_stage == Stage.Links)
            {
                BeginLinks(view);
            }
        }

        private bool IsInterior(NavGrid grid, int node) =>
            grid.IsUsable(node) && grid.Clearance(node) >= Math.Min(MaxClearanceUsed, _chokeWidth);

        private int RunInterior(IWorldView view, int budget)
        {
            NavLayer land = MapFacts.LandLayer(view);
            NavGrid grid = land.Grid;
            NavMetrics nav = grid.Metrics;
            int nodes = budget >= int.MaxValue / 4 ? int.MaxValue : budget * 4;
            while (nodes > 0)
            {
                nodes--;
                if (_head < _tail)
                {
                    int node = _queue[_head++];
                    int component = _label[node];
                    for (int d = 0; d < NeighbourX.Length; d++)
                    {
                        int next = nav.Wrap(nav.X(node) + NeighbourX[d], nav.Z(node) + NeighbourZ[d]);
                        if (_label[next] < 0 && IsInterior(grid, next))
                        {
                            _label[next] = component;
                            _componentSize[component]++;
                            _queue[_tail++] = next;
                        }
                    }

                    continue;
                }

                if (_cursor >= _label.Length)
                {
                    _stage = Stage.Seed;
                    _cursor = 0;
                    _head = 0;
                    _tail = 0;
                    break;
                }

                int start = _cursor++;
                if (_label[start] >= 0 || !IsInterior(grid, start))
                {
                    continue;
                }

                if (_components == _componentSize.Length)
                {
                    Array.Resize(ref _componentSize, _componentSize.Length * 2);
                }

                _head = 0;
                _tail = 0;
                _label[start] = _components;
                _componentSize[_components] = 1;
                _components++;
                _queue[_tail++] = start;
            }

            return nodes == int.MaxValue ? budget : nodes / 4;
        }

        private int RunSeed(IWorldView view, int budget)
        {
            int nodes = budget >= int.MaxValue / 4 ? int.MaxValue : budget * 4;
            int minimum = MinComponentNodes;
            while (nodes > 0 && _cursor < _label.Length)
            {
                nodes--;
                int node = _cursor++;
                int component = _label[node];
                if (component < 0)
                {
                    continue;
                }

                if (_componentSize[component] < minimum)
                {
                    _label[node] = -1;
                }
                else
                {
                    _queue[_tail++] = node;
                }
            }

            if (_cursor >= _label.Length)
            {
                _back.OpenAreaCount = CountOpenAreas();
                _stage = Stage.Spread;
                _cursor = 0;
            }

            return nodes == int.MaxValue ? budget : nodes / 4;
        }

        private int CountOpenAreas()
        {
            int open = 0;
            int minimum = MinComponentNodes;
            for (int i = 0; i < _components; i++)
            {
                if (_componentSize[i] >= minimum)
                {
                    open++;
                }
            }

            return open;
        }

        private int RunSpread(IWorldView view, int budget)
        {
            NavLayer land = MapFacts.LandLayer(view);
            NavGrid grid = land.Grid;
            NavMetrics nav = grid.Metrics;
            int nodes = budget >= int.MaxValue / 4 ? int.MaxValue : budget * 4;
            while (nodes > 0 && _head < _tail)
            {
                nodes--;
                int node = _queue[_head++];
                int component = _label[node];
                for (int d = 0; d < NeighbourX.Length; d++)
                {
                    int next = nav.Wrap(nav.X(node) + NeighbourX[d], nav.Z(node) + NeighbourZ[d]);
                    if (_label[next] < 0 && grid.IsUsable(next))
                    {
                        _label[next] = component;
                        _queue[_tail++] = next;
                    }
                }
            }

            if (_head >= _tail)
            {
                _stage = Stage.Borders;
                _cursor = 0;
            }

            return nodes == int.MaxValue ? budget : nodes / 4;
        }

        private int RunBorders(IWorldView view, int budget)
        {
            NavLayer land = MapFacts.LandLayer(view);
            NavGrid grid = land.Grid;
            NavMetrics nav = grid.Metrics;
            NavRegions regions = land.Regions;
            int nodes = budget >= int.MaxValue / 4 ? int.MaxValue : budget * 4;
            while (nodes > 0 && _cursor < _label.Length)
            {
                nodes--;
                int node = _cursor++;
                int x = nav.X(node);
                int z = nav.Z(node);
                if ((x & (NodesPerCoarseSide - 1)) == 0 && (z & (NodesPerCoarseSide - 1)) == 0)
                {
                    nodes -= NodesPerCoarseSide * NodesPerCoarseSide;
                    TallyComponent(nav, x, z);
                }

                int label = _label[node];
                if (label < 0)
                {
                    continue;
                }

                for (int d = 0; d < 2; d++)
                {
                    int next = nav.Wrap(x + NeighbourX[d * 2], z + NeighbourZ[d * 2]);
                    int other = _label[next];
                    if (other < 0 || other == label)
                    {
                        continue;
                    }

                    int score = Math.Min(grid.Clearance(node), grid.Clearance(next));
                    RecordChoke(Math.Min(label, other), Math.Max(label, other), score, node, nav, regions);
                    nodes -= 4;
                }
            }

            if (_cursor >= _label.Length)
            {
                _back.ComponentCount = _components;
                _back.ChokeCount = _chokes;
                BeginLinks(view);
            }

            return nodes == int.MaxValue ? budget : Math.Max(0, nodes / 4);
        }

        private void RecordChoke(int a, int b, int score, int node, NavMetrics nav, NavRegions regions)
        {
            for (int i = 0; i < _chokes; i++)
            {
                ref readonly Choke known = ref _back.ChokeAt(i);
                if (known.ComponentA == a && known.ComponentB == b)
                {
                    if (score > _chokeScore[i])
                    {
                        _chokeScore[i] = score;
                        _back.EditChoke(i) = new Choke(known.Landmass, a, b, nav.CenterOf(node), score + 1);
                    }

                    return;
                }
            }

            if (_chokes == MapFacts.MaxChokes)
            {
                return;
            }

            _chokeScore[_chokes] = score;
            int landmass = regions.CompactIndex(regions.RegionOf(node));
            _back.EditChoke(_chokes++) = new Choke(landmass, a, b, nav.CenterOf(node), score + 1);
        }

        // The coarse cell whose first node is (x, z) takes the component most of its nodes are in.
        private void TallyComponent(NavMetrics nav, int x, int z)
        {
            int kinds = 0;
            for (int dz = 0; dz < NodesPerCoarseSide; dz++)
            {
                for (int dx = 0; dx < NodesPerCoarseSide; dx++)
                {
                    int label = _label[nav.Wrap(x + dx, z + dz)];
                    if (label >= 0)
                    {
                        kinds = Tally(label, kinds);
                    }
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

            int side = _back.Side;
            int cell = (x / NodesPerCoarseSide) + ((z / NodesPerCoarseSide) * side);
            if (cell < _back.CellCount)
            {
                _back.ComponentOfCell[cell] = best;
            }
        }
    }
}
