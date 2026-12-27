using System;
using System.Runtime.CompilerServices;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// The nodes of one navigation layer (plan F7.2): per half cell, the classifier's flags and the clearance, the
    /// distance in nodes to the nearest node the medium cannot use, minus one (0 next to a coast, capped at 7;
    /// Chebyshev, wrapped). A node is usable by the layer when its medium is there and its clearance reaches the
    /// layer's hull (<see cref="MinClearance"/>). Kept in step with the terrain block by block (16 × 16 nodes); every
    /// block that really changed gets a new version, so paths and regions know what to redo. 2 bytes per node and an
    /// int per block; no allocation after construction.
    /// </summary>
    public sealed class NavGrid : IStateHashable
    {
        // Distance cap of the transform: clearance 7 = 8 nodes to the nearest unusable node.
        private const int DistanceCap = NavLayerDefinition.MaxClearance + 1;
        private const int ScratchRows = NavMetrics.BlockSize + (2 * DistanceCap);

        private readonly MapGrid _map;
        private readonly INodeClassifier _classifier;
        private readonly NavNodeFlags[] _flags;
        private readonly byte[] _clearance;
        private readonly bool[] _usable;
        private readonly int[] _versions;
        private readonly byte[] _rowDistance = new byte[ScratchRows * NavMetrics.BlockSize];
        private readonly BlockRange _reclassified;
        private readonly BlockRange _clearanceBlocks;

        /// <summary>A grid over <paramref name="map"/>, built at once.</summary>
        /// <exception cref="ArgumentNullException">A null argument.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A clearance above 7.</exception>
        public NavGrid(MapGrid map, INodeClassifier classifier, byte minClearance)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
            if (minClearance > NavLayerDefinition.MaxClearance)
            {
                throw new ArgumentOutOfRangeException(nameof(minClearance), minClearance, "the clearance is capped at 7");
            }

            Metrics = new NavMetrics(map.Metrics);
            MinClearance = minClearance;
            _flags = new NavNodeFlags[Metrics.NodeCount];
            _clearance = new byte[Metrics.NodeCount];
            _usable = new bool[Metrics.NodeCount];
            _versions = new int[Metrics.BlockCount];
            _reclassified = new BlockRange(Metrics);
            _clearanceBlocks = new BlockRange(Metrics);
            Rebuild();
        }

        /// <summary>Geometry of the nodes.</summary>
        public NavMetrics Metrics { get; }

        /// <summary>The layer's hull: the least clearance of a usable node.</summary>
        public byte MinClearance { get; }

        /// <summary>The map the nodes are derived from.</summary>
        public MapGrid Map => _map;

        /// <summary>Flags of every node.</summary>
        public ReadOnlySpan<NavNodeFlags> Nodes => _flags;

        /// <summary>Flags of one node.</summary>
        public NavNodeFlags FlagsOf(int node) => _flags[node];

        /// <summary>True when the medium is at <paramref name="node"/> and its clearance reaches the hull.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsUsable(int node) => _usable[node];

        /// <summary>Usable flag of every node (planners read it directly).</summary>
        internal bool[] UsableNodes => _usable;

        /// <summary>True when the medium is at <paramref name="node"/>, whatever its clearance (shore approach).</summary>
        public bool HasMedium(int node) => (_flags[node] & NavNodeFlags.Usable) != 0;

        /// <summary>Nodes to the nearest node without the medium, minus one, 0 … 7 (0 for a node without the medium).</summary>
        public byte Clearance(int node) => _clearance[node];

        /// <summary>Version of a block: grows every time a refresh changes one of its nodes.</summary>
        public int BlockVersion(int block) => _versions[block];

        /// <summary>Classifies every node and recomputes every clearance; every block gets a new version.</summary>
        public void Rebuild()
        {
            for (int node = 0; node < _flags.Length; node++)
            {
                _flags[node] = _classifier.Classify(_map, Metrics, node);
            }

            for (int block = 0; block < Metrics.BlockCount; block++)
            {
                ComputeClearance(block);
                _versions[block]++;
            }
        }

        /// <summary>
        /// Reclassifies the nodes of <paramref name="blocks"/> and recomputes the clearance around them (one block of margin
        /// covers the 8-node reach of the transform). Adds every block whose nodes really changed to <paramref name="changed"/>
        /// and bumps its version. Returns true when any block changed.
        /// </summary>
        public bool Refresh(BlockRange blocks, BlockRange changed)
        {
            if (blocks == null)
            {
                throw new ArgumentNullException(nameof(blocks));
            }

            _reclassified.Clear();
            _clearanceBlocks.Clear();
            for (int block = blocks.Next(-1); block >= 0; block = blocks.Next(block))
            {
                if (ClassifyBlock(block))
                {
                    _reclassified.Add(block);
                }
            }

            bool any = false;
            _clearanceBlocks.AddGrown(_reclassified);
            for (int block = 0; block < Metrics.BlockCount; block++)
            {
                bool blockChanged = _reclassified.Contains(block);
                if (_clearanceBlocks.Contains(block) && ComputeClearance(block))
                {
                    blockChanged = true;
                }

                if (blockChanged)
                {
                    _versions[block]++;
                    changed?.Add(block);
                    any = true;
                }
            }

            return any;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(MinClearance);
            hasher.Add(_versions);
        }

        private bool ClassifyBlock(int block)
        {
            NavMetrics m = Metrics;
            int origin = m.BlockOrigin(block);
            bool changed = false;
            for (int dz = 0; dz < NavMetrics.BlockSize; dz++)
            {
                int row = origin + (dz << m.NodeShift);
                for (int dx = 0; dx < NavMetrics.BlockSize; dx++)
                {
                    int node = row + dx;
                    NavNodeFlags flags = _classifier.Classify(_map, m, node);
                    if (flags != _flags[node])
                    {
                        _flags[node] = flags;
                        changed = true;
                    }
                }
            }

            return changed;
        }

        // Separable Chebyshev distance transform, capped: first the distance along each row (16 columns, rows of the
        // block ± 8), then the least max(|dz|, row distance) along each column. Returns true when a clearance changed.
        private bool ComputeClearance(int block)
        {
            NavMetrics m = Metrics;
            int origin = m.BlockOrigin(block);
            int x0 = m.X(origin);
            int z0 = m.Z(origin);
            for (int r = 0; r < ScratchRows; r++)
            {
                int z = z0 + r - DistanceCap;
                for (int dx = 0; dx < NavMetrics.BlockSize; dx++)
                {
                    _rowDistance[(r * NavMetrics.BlockSize) + dx] = (byte)RowDistance(x0 + dx, z);
                }
            }

            bool changed = false;
            for (int dz = 0; dz < NavMetrics.BlockSize; dz++)
            {
                for (int dx = 0; dx < NavMetrics.BlockSize; dx++)
                {
                    int node = m.Wrap(x0 + dx, z0 + dz);
                    byte clearance = 0;
                    if ((_flags[node] & NavNodeFlags.Usable) != 0)
                    {
                        int best = DistanceCap;
                        for (int k = -DistanceCap + 1; k < DistanceCap; k++)
                        {
                            int along = _rowDistance[((dz + DistanceCap + k) * NavMetrics.BlockSize) + dx];
                            int d = Math.Max(k < 0 ? -k : k, along);
                            if (d < best)
                            {
                                best = d;
                            }
                        }

                        clearance = (byte)Math.Min(best - 1, NavLayerDefinition.MaxClearance);
                    }

                    if (_clearance[node] != clearance)
                    {
                        _clearance[node] = clearance;
                        changed = true;
                    }

                    _usable[node] = (_flags[node] & NavNodeFlags.Usable) != 0 && clearance >= MinClearance;
                }
            }

            return changed;
        }

        // Nodes along the row to the nearest node without the medium, 0 … DistanceCap.
        private int RowDistance(int x, int z)
        {
            NavMetrics m = Metrics;
            for (int d = 0; d < DistanceCap; d++)
            {
                if ((_flags[m.Wrap(x + d, z)] & NavNodeFlags.Usable) == 0 || (_flags[m.Wrap(x - d, z)] & NavNodeFlags.Usable) == 0)
                {
                    return d;
                }
            }

            return DistanceCap;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_flags.Length);
            for (int i = 0; i < _flags.Length; i++)
            {
                writer.Add((byte)_flags[i]);
            }

            writer.AddArray(_clearance);
            writer.AddArray(_usable);
            writer.AddArray(_versions);
            writer.AddArray(_rowDistance);
            // not saved, fixed at build: Metrics
            // not saved, fixed at build: MinClearance
            _reclassified.WriteState(writer);
            _clearanceBlocks.WriteState(writer);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_flags.Length);
            for (int i = 0; i < _flags.Length; i++)
            {
                _flags[i] = (Populous.Simulation.Navigation.NavNodeFlags)reader.ReadByte();
            }

            reader.ReadArray(_clearance.AsSpan());
            reader.ReadArray(_usable.AsSpan());
            reader.ReadArray(_versions.AsSpan());
            reader.ReadArray(_rowDistance.AsSpan());
            _reclassified.ReadState(reader);
            _clearanceBlocks.ReadState(reader);
        }
    }
}
