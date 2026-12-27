using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// The wood distributors of orders: one per gather-wood order, made at the order point when its first carrier needs a
    /// consumer, freed with the order record. A refresh lists the tribe's consumers within <c>consumerRadiusUnits</c> that need
    /// wood, sorted by distance × priority, keeps the first <c>maxTargets</c>, each with a quota of carriers = its need in
    /// units. A carrier takes the first target under its quota, else the one with the fewest carriers. Pooled, hashed, no
    /// allocation after growth.
    /// </summary>
    public sealed class WoodDistributions : IStateHashable
    {
        /// <summary>Most targets of one distributor (the original's MAX_NUM_WOOD_DISTRIB_ITEMS).</summary>
        public const int MaxTargets = 16;

        private const int Scratch = 64;

        private bool[] _live = new bool[8];
        private TribeId[] _tribes = new TribeId[8];
        private WorldCoord[] _points = new WorldCoord[8];
        private bool[] _stale = new bool[8];
        private long[] _refreshedTurn = new long[8];
        private int[] _counts = new int[8];
        private EntityId[] _targets = new EntityId[8 * MaxTargets];
        private int[] _quotas = new int[8 * MaxTargets];
        private int[] _carriers = new int[8 * MaxTargets];
        private long[] _sortKeys = new long[8 * MaxTargets];
        private readonly WoodConsumerInfo[] _found = new WoodConsumerInfo[Scratch];
        private readonly long[] _foundKeys = new long[Scratch];

        /// <summary>Distributors in use.</summary>
        public int LiveCount { get; private set; }

        /// <summary>A distributor for <paramref name="tribe"/> at <paramref name="around"/> (stale until refreshed); its index.</summary>
        public int Create(TribeId tribe, WorldCoord around)
        {
            int index = Array.IndexOf(_live, false);
            if (index < 0)
            {
                index = _live.Length;
                Grow(_live.Length * 2);
            }

            _live[index] = true;
            _tribes[index] = tribe;
            _points[index] = around;
            _stale[index] = true;
            _refreshedTurn[index] = long.MinValue;
            _counts[index] = 0;
            LiveCount++;
            return index;
        }

        /// <summary>True when distributor <paramref name="index"/> is in use.</summary>
        public bool IsLive(int index) => index >= 0 && index < _live.Length && _live[index];

        /// <summary>Marks <paramref name="index"/> for a refresh at its next take.</summary>
        public void MarkStale(int index)
        {
            if (IsLive(index))
            {
                _stale[index] = true;
            }
        }

        /// <summary>Targets of <paramref name="index"/>.</summary>
        public int TargetCount(int index) => IsLive(index) ? _counts[index] : 0;

        /// <summary>Target <paramref name="i"/> of <paramref name="index"/>.</summary>
        public EntityId TargetAt(int index, int i) => _targets[(index * MaxTargets) + i];

        /// <summary>Carriers of target <paramref name="i"/> of <paramref name="index"/>.</summary>
        public int CarriersAt(int index, int i) => _carriers[(index * MaxTargets) + i];

        /// <summary>
        /// Lists the consumers again (when stale or every <c>refreshEveryTurns</c>); carriers already assigned stay counted
        /// on targets that remain.
        /// </summary>
        public void Refresh(int index, IWoodConsumers consumers, WoodRules rules, MapMetrics metrics, long turn)
        {
            if (!IsLive(index))
            {
                return;
            }

            int found = consumers.Find(_tribes[index], _points[index], rules.ConsumerRadiusUnits, new Span<WoodConsumerInfo>(_found));
            for (int i = 0; i < found; i++)
            {
                WorldOffset d = metrics.Offset(_points[index], _found[i].Entrance);
                long distance = (long)IntMath.Sqrt((ulong)(((long)d.RawX * d.RawX) + ((long)d.RawZ * d.RawZ)));
                _foundKeys[i] = distance * Math.Max(1, _found[i].Priority);
            }

            // Insertion sort by key, then id (stable, deterministic).
            for (int i = 1; i < found; i++)
            {
                WoodConsumerInfo info = _found[i];
                long key = _foundKeys[i];
                int j = i - 1;
                while (j >= 0 && (_foundKeys[j] > key || (_foundKeys[j] == key && _found[j].Id.Raw > info.Id.Raw)))
                {
                    _found[j + 1] = _found[j];
                    _foundKeys[j + 1] = _foundKeys[j];
                    j--;
                }

                _found[j + 1] = info;
                _foundKeys[j + 1] = key;
            }

            int keep = Math.Min(found, Math.Min(MaxTargets, Math.Max(1, rules.MaxTargets)));
            int baseAt = index * MaxTargets;
            for (int i = 0; i < keep; i++)
            {
                int carriers = 0;
                for (int k = 0; k < _counts[index]; k++)
                {
                    if (_targets[baseAt + k] == _found[i].Id)
                    {
                        carriers = _carriers[baseAt + k];
                        break;
                    }
                }

                _sortKeys[baseAt + i] = carriers;
            }

            for (int i = 0; i < keep; i++)
            {
                _carriers[baseAt + i] = (int)_sortKeys[baseAt + i];
                _targets[baseAt + i] = _found[i].Id;
                _quotas[baseAt + i] = Math.Max(1, _found[i].Need);
            }

            _counts[index] = keep;
            _stale[index] = false;
            _refreshedTurn[index] = turn;
        }

        /// <summary>A consumer for one more carrier (refreshing first when needed); none when the distributor has no target.</summary>
        public EntityId Take(int index, IWoodConsumers consumers, WoodRules rules, MapMetrics metrics, long turn)
        {
            if (!IsLive(index))
            {
                return EntityId.None;
            }

            if (_stale[index] || turn - _refreshedTurn[index] >= rules.RefreshEveryTurns)
            {
                Refresh(index, consumers, rules, metrics, turn);
            }

            int baseAt = index * MaxTargets;
            int pick = -1;
            for (int i = 0; i < _counts[index]; i++)
            {
                if (_carriers[baseAt + i] < _quotas[baseAt + i])
                {
                    pick = i;
                    break;
                }
            }

            if (pick < 0)
            {
                for (int i = 0; i < _counts[index]; i++)
                {
                    if (pick < 0 || _carriers[baseAt + i] < _carriers[baseAt + pick])
                    {
                        pick = i;
                    }
                }
            }

            if (pick < 0)
            {
                return EntityId.None;
            }

            _carriers[baseAt + pick]++;
            return _targets[baseAt + pick];
        }

        /// <summary>A carrier of <paramref name="target"/> leaves it (delivered or gave up).</summary>
        public void Leave(int index, EntityId target)
        {
            if (!IsLive(index))
            {
                return;
            }

            int baseAt = index * MaxTargets;
            for (int i = 0; i < _counts[index]; i++)
            {
                if (_targets[baseAt + i] == target)
                {
                    _carriers[baseAt + i] = Math.Max(0, _carriers[baseAt + i] - 1);
                    return;
                }
            }
        }

        /// <summary>Frees distributor <paramref name="index"/> (its order record was freed).</summary>
        public void Release(int index)
        {
            if (IsLive(index))
            {
                _live[index] = false;
                _counts[index] = 0;
                LiveCount--;
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_live.Length);
            for (int index = 0; index < _live.Length; index++)
            {
                if (!_live[index])
                {
                    continue;
                }

                hasher.Add(index);
                hasher.Add(_tribes[index].Raw | (_stale[index] ? 1 << 16 : 0));
                hasher.Add(_points[index].RawX);
                hasher.Add(_points[index].RawZ);
                hasher.Add(_refreshedTurn[index]);
                hasher.Add(_counts[index]);
                for (int i = 0; i < _counts[index]; i++)
                {
                    int at = (index * MaxTargets) + i;
                    hasher.Add(_targets[at].Raw);
                    hasher.Add(_quotas[at] | (_carriers[at] << 16));
                }
            }
        }

        private void Grow(int size)
        {
            Array.Resize(ref _live, size);
            Array.Resize(ref _tribes, size);
            Array.Resize(ref _points, size);
            Array.Resize(ref _stale, size);
            Array.Resize(ref _refreshedTurn, size);
            Array.Resize(ref _counts, size);
            Array.Resize(ref _targets, size * MaxTargets);
            Array.Resize(ref _quotas, size * MaxTargets);
            Array.Resize(ref _carriers, size * MaxTargets);
            Array.Resize(ref _sortKeys, size * MaxTargets);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_live);
            writer.AddArray(_tribes);
            writer.Add(_points.Length);
            for (int i = 0; i < _points.Length; i++)
            {
                writer.Add(_points[i]);
            }

            writer.AddArray(_stale);
            writer.AddArray(_refreshedTurn);
            writer.AddArray(_counts);
            writer.AddArray(_targets);
            writer.AddArray(_quotas);
            writer.AddArray(_carriers);
            writer.AddArray(_sortKeys);
            writer.Add(_found.Length);
            for (int i = 0; i < _found.Length; i++)
            {
                writer.Add(_found[i]);
            }

            writer.AddArray(_foundKeys);
            writer.Add(LiveCount);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _live, 1 << 24);
            reader.ReadArray(ref _tribes, 1 << 24);
            int pointsCount = reader.ReadCount(1 << 24);
            if (_points.Length != pointsCount)
            {
                _points = new WorldCoord[pointsCount];
            }

            for (int i = 0; i < _points.Length; i++)
            {
                _points[i] = reader.ReadWorldCoord();
            }

            reader.ReadArray(ref _stale, 1 << 24);
            reader.ReadArray(ref _refreshedTurn, 1 << 24);
            reader.ReadArray(ref _counts, 1 << 24);
            reader.ReadArray(ref _targets, 1 << 24);
            reader.ReadArray(ref _quotas, 1 << 24);
            reader.ReadArray(ref _carriers, 1 << 24);
            reader.ReadArray(ref _sortKeys, 1 << 24);
            reader.ExpectCount(_found.Length);
            for (int i = 0; i < _found.Length; i++)
            {
                _found[i] = reader.ReadWoodConsumerInfo();
            }

            reader.ReadArray(_foundKeys.AsSpan());
            LiveCount = reader.ReadInt();
        }
    }
}
