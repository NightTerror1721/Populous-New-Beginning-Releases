using System;
using Populous.AI.MapAnalysis;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Influence
{
    /// <summary>
    /// A tribe's influence maps (plan F15.4, design module influence): one int per coarse cell (4 × 4 cells) and layer.
    /// A source adds its amount × 2^(−d / falloff) at distance d cells beyond its plateau (integer table, 1/1024 steps, cut
    /// at 1/128); distances wrap. Built by <see cref="InfluenceModule"/>; read with the queries. No allocation after construction.
    /// </summary>
    public sealed class InfluenceMap : IStateHashable
    {
        /// <summary>Number of layers.</summary>
        public const int LayerCount = 6;

        private const int WeightOne = 1024;
        private const int WeightCut = WeightOne >> 7;

        private readonly int[][] _layers = new int[LayerCount][];
        private readonly int[][] _sources = new int[LayerCount][];
        private readonly byte[][] _plateau = new byte[LayerCount][];
        private readonly int _halfSide;
        private readonly int _span;
        private readonly int[] _distance;
        private readonly int[] _trees;
        private readonly int[] _treeSources;
        private int[] _weights = Array.Empty<int>();
        private int _falloff;
        private bool _hasTrees;
        private int _treesVersion = int.MinValue;
        private int _treesValue;
        private int _treesFalloff;

        /// <summary>Maps of <paramref name="side"/> × <paramref name="side"/> coarse cells.</summary>
        public InfluenceMap(int side)
        {
            Side = Math.Max(1, side);
            for (int i = 0; i < LayerCount; i++)
            {
                _layers[i] = new int[Side * Side];
                _sources[i] = new int[Side * Side];
                _plateau[i] = new byte[Side * Side];
            }

            _trees = new int[Side * Side];
            _treeSources = new int[Side * Side];

            // Distance in cells of every coarse offset a stamp can reach (|dx|, |dz| ≤ Side / 2), computed once.
            _halfSide = Side / 2;
            _span = (2 * _halfSide) + 1;
            _distance = new int[_span * _span];
            for (int dz = -_halfSide; dz <= _halfSide; dz++)
            {
                for (int dx = -_halfSide; dx <= _halfSide; dx++)
                {
                    _distance[((dz + _halfSide) * _span) + dx + _halfSide] = DistanceCells(dx, dz);
                }
            }
        }

        /// <summary>Coarse cells per side.</summary>
        public int Side { get; }

        /// <summary>Tick of the last refresh (long.MinValue: never).</summary>
        public long Tick { get; internal set; } = long.MinValue;

        /// <summary>The value of <paramref name="layer"/> on coarse cell <paramref name="index"/>.</summary>
        public int At(InfluenceLayer layer, int index) => _layers[(int)layer][index];

        /// <summary>Own − enemy strength on coarse cell <paramref name="index"/> (above 0: we hold it).</summary>
        public int ControlAt(int index) => _layers[(int)InfluenceLayer.Own][index] - _layers[(int)InfluenceLayer.Enemy][index];

        /// <summary>Threat + danger on coarse cell <paramref name="index"/>: what makes a place unsafe.</summary>
        public int UnsafeAt(int index) => _layers[(int)InfluenceLayer.Threat][index] + _layers[(int)InfluenceLayer.Danger][index];

        /// <summary>
        /// The coarse cell within <paramref name="radius"/> coarse cells of <paramref name="centre"/> with the least threat + danger
        /// (only cells with walkable land when <paramref name="facts"/> is given; the nearer on a tie); −1 when none.
        /// </summary>
        public int SafestCell(int centre, int radius, MapFacts facts)
        {
            int best = -1;
            long bestScore = long.MaxValue;
            int r = Math.Min(radius, Side / 2);
            int cx = centre % Side;
            int cz = centre / Side;
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int squared = (dx * dx) + (dz * dz);
                    int cell = Wrap(cx + dx, cz + dz);
                    if (squared > r * r || (facts != null && facts.LandNodes[cell] == 0))
                    {
                        continue;
                    }

                    long score = ((long)UnsafeAt(cell) << 8) + squared;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = cell;
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// The coarse cell within <paramref name="radius"/> of <paramref name="centre"/> where known enemy value is highest for
        /// the threat that guards it (value × 1024 / (1 + threat)); −1 when no enemy value is known there.
        /// </summary>
        public int WeakestPoint(int centre, int radius)
        {
            int[] value = _layers[(int)InfluenceLayer.EnemyValue];
            int[] threat = _layers[(int)InfluenceLayer.Threat];
            int best = -1;
            long bestScore = 0;
            int r = Math.Min(radius, Side / 2);
            int cx = centre % Side;
            int cz = centre / Side;
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int cell = Wrap(cx + dx, cz + dz);
                    if ((dx * dx) + (dz * dz) > r * r || value[cell] <= 0)
                    {
                        continue;
                    }

                    long score = (long)value[cell] * 1024 / (1 + (long)threat[cell]);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = cell;
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// The front line: coarse cells where both sides have at least <paramref name="minimum"/> strength; returns how many and
        /// the one where the balance is closest (−1 when none).
        /// </summary>
        public int FrontLine(int minimum, out int cells)
        {
            int[] own = _layers[(int)InfluenceLayer.Own];
            int[] enemy = _layers[(int)InfluenceLayer.Enemy];
            int best = -1;
            long bestGap = long.MaxValue;
            cells = 0;
            for (int i = 0; i < own.Length; i++)
            {
                if (own[i] < minimum || enemy[i] < minimum)
                {
                    continue;
                }

                cells++;
                long gap = Math.Abs((long)own[i] - enemy[i]);
                if (gap < bestGap)
                {
                    bestGap = gap;
                    best = i;
                }
            }

            return best;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Tick);
            for (int layer = 0; layer < LayerCount; layer++)
            {
                int[] values = _layers[layer];
                for (int i = 0; i < values.Length; i++)
                {
                    hasher.Add(values[i]);
                }
            }
        }

        // ── Building ───────────────────────────────────────────────────────────────────────────────────────────────────

        internal void Begin(int falloffCells)
        {
            _hasTrees = false;
            for (int i = 0; i < LayerCount; i++)
            {
                Array.Clear(_sources[i], 0, _sources[i].Length);
                Array.Clear(_plateau[i], 0, _plateau[i].Length);
            }

            int falloff = Math.Max(1, falloffCells);
            if (falloff != _falloff)
            {
                _falloff = falloff;
                BuildWeights(falloff);
            }
        }

        // Adds a source of `amount` on coarse cell `index`, flat over `plateauCells` cells.
        internal void Add(InfluenceLayer layer, int index, int amount, int plateauCells)
        {
            int[] sources = _sources[(int)layer];
            sources[index] = (int)Math.Min(int.MaxValue, (long)sources[index] + Math.Max(0, amount));
            byte[] plateau = _plateau[(int)layer];
            plateau[index] = (byte)Math.Max(plateau[index], Math.Min(255, Math.Max(0, plateauCells)));
        }

        // The wood of trees on the Value layer: wood × valueWood / 100 per coarse cell. Trees change only when the shared
        // map facts do, so their spread is kept and stamped again only when (facts version, valueWood, falloff) changes;
        // spreading is linear, so adding the kept spread equals stamping them with the other sources.
        internal void SetTrees(int factsVersion, int[] wood, int valueWood)
        {
            _hasTrees = true;
            // The weights depend only on the falloff (BuildWeights), so these three fields decide the spread.
            if (factsVersion == _treesVersion && valueWood == _treesValue && _falloff == _treesFalloff)
            {
                return;
            }

            _treesVersion = factsVersion;
            _treesValue = valueWood;
            _treesFalloff = _falloff;
            int count = Math.Min(wood.Length, _treeSources.Length);
            for (int cell = 0; cell < count; cell++)
            {
                long amount = (long)Math.Max(0, wood[cell]) * valueWood / 100;
                _treeSources[cell] = (int)Math.Min(int.MaxValue, amount);
            }

            Array.Clear(_trees, 0, _trees.Length);
            for (int cell = 0; cell < _treeSources.Length; cell++)
            {
                if (_treeSources[cell] > 0)
                {
                    Stamp(_trees, cell, _treeSources[cell], 0);
                }
            }
        }

        internal void Spread()
        {
            for (int layer = 0; layer < LayerCount; layer++)
            {
                int[] values = _layers[layer];
                Array.Clear(values, 0, values.Length);
                int[] sources = _sources[layer];
                byte[] plateau = _plateau[layer];
                for (int cell = 0; cell < sources.Length; cell++)
                {
                    if (sources[cell] > 0)
                    {
                        Stamp(values, cell, sources[cell], plateau[cell]);
                    }
                }

                if (layer == (int)InfluenceLayer.Value && _hasTrees)
                {
                    for (int cell = 0; cell < values.Length; cell++)
                    {
                        values[cell] = (int)Math.Min(int.MaxValue, (long)values[cell] + _trees[cell]);
                    }
                }
            }
        }

        private void Stamp(int[] values, int cell, int amount, int plateauCells)
        {
            int reach = plateauCells + _weights.Length - 1;
            int radius = Math.Min(_halfSide, (reach >> MapFacts.CoarseShift) + 1);
            int limit = _weights.Length + plateauCells;
            int cx = cell % Side;
            int cz = cell / Side;
            for (int dz = -radius; dz <= radius; dz++)
            {
                int row = cz + dz;
                if (row < 0)
                {
                    row += Side;
                }
                else if (row >= Side)
                {
                    row -= Side;
                }

                int rowStart = row * Side;
                int offsets = ((dz + _halfSide) * _span) + _halfSide;
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int distance = _distance[offsets + dx];
                    if (distance >= limit)
                    {
                        continue;
                    }

                    int weight = _weights[Math.Max(0, distance - plateauCells)];
                    int column = cx + dx;
                    if (column < 0)
                    {
                        column += Side;
                    }
                    else if (column >= Side)
                    {
                        column -= Side;
                    }

                    int target = rowStart + column;
                    long sum = values[target] + (((long)amount * weight) >> 10);
                    values[target] = (int)Math.Min(int.MaxValue, sum);
                }
            }
        }

        private static int DistanceCells(int dx, int dz)
        {
            long x = (long)dx << MapFacts.CoarseShift;
            long z = (long)dz << MapFacts.CoarseShift;
            return (int)Populous.Core.Mathematics.IntMath.Sqrt((ulong)((x * x) + (z * z)));
        }

        private void BuildWeights(int falloff)
        {
            int length = 0;
            while (WeightAt(length, falloff) >= WeightCut)
            {
                length++;
            }

            _weights = new int[Math.Max(1, length)];
            for (int d = 0; d < _weights.Length; d++)
            {
                _weights[d] = WeightAt(d, falloff);
            }
        }

        // 1024 × 2^(−d / f), linear between halvings.
        private static int WeightAt(int distance, int falloff)
        {
            int halvings = distance / falloff;
            if (halvings >= 20)
            {
                return 0;
            }

            int rest = distance % falloff;
            int high = WeightOne >> halvings;
            int low = high >> 1;
            return high - ((high - low) * rest / falloff);
        }

        private int Wrap(int x, int z) => (((x % Side) + Side) % Side) + ((((z % Side) + Side) % Side) * Side);

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_layers.Length);
            for (int i = 0; i < _layers.Length; i++)
            {
                writer.AddArray(_layers[i]);
                writer.AddArray(_sources[i]);
                writer.AddArray(_plateau[i]);
            }

            // not saved, fixed at build: _halfSide
            // not saved, fixed at build: _span
            writer.AddArray(_distance);
            writer.AddArray(_trees);
            writer.AddArray(_treeSources);
            writer.AddArray(_weights);
            writer.Add(_falloff);
            writer.Add(_hasTrees);
            writer.Add(_treesVersion);
            writer.Add(_treesValue);
            writer.Add(_treesFalloff);
            // not saved, fixed at build: Side
            writer.Add(Tick);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_layers.Length);
            for (int i = 0; i < _layers.Length; i++)
            {
                reader.ReadArray(_layers[i].AsSpan());
                reader.ReadArray(_sources[i].AsSpan());
                reader.ReadArray(_plateau[i].AsSpan());
            }

            reader.ReadArray(_distance.AsSpan());
            reader.ReadArray(_trees.AsSpan());
            reader.ReadArray(_treeSources.AsSpan());
            reader.ReadArray(ref _weights, 1 << 24);
            _falloff = reader.ReadInt();
            _hasTrees = reader.ReadBool();
            _treesVersion = reader.ReadInt();
            _treesValue = reader.ReadInt();
            _treesFalloff = reader.ReadInt();
            Tick = reader.ReadLong();
        }
    }
}
