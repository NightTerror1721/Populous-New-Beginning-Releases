using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// The consumers' wood searches: one per consumer, shared by all its fetchers. It grows from the entrance in rings of 2 ×
    /// 2-cell blocks, a few per step (<c>fetchBlocksPerStep</c>), skipping 8 × 8 blocks without wood
    /// (<see cref="ForestIndex"/>) and cells the tribe has not explored; it keeps the nearest free source found so far. Freed
    /// with its consumer or after <c>fetchIdleReleaseTurns</c> turns unused. Pooled, hashed.
    /// </summary>
    public sealed class WoodSearches : IStateHashable
    {
        /// <summary>The farthest a search grows (cells).</summary>
        public const int MaxCells = 32;

        private bool[] _live = new bool[8];
        private EntityId[] _consumers = new EntityId[8];
        private TribeId[] _tribes = new TribeId[8];
        private CellCoord[] _origins = new CellCoord[8];
        private int[] _rings = new int[8];
        private EntityId[] _best = new EntityId[8];
        private int[] _idle = new int[8];

        /// <summary>Searches in use.</summary>
        public int LiveCount { get; private set; }

        /// <summary>The search of <paramref name="consumer"/> (made at its entrance when it has none); its index.</summary>
        public int GetOrCreate(EntityId consumer, TribeId tribe, WorldCoord entrance, MapMetrics metrics)
        {
            for (int i = 0; i < _live.Length; i++)
            {
                if (_live[i] && _consumers[i] == consumer)
                {
                    _idle[i] = 0;
                    return i;
                }
            }

            int index = Array.IndexOf(_live, false);
            if (index < 0)
            {
                index = _live.Length;
                Grow(_live.Length * 2);
            }

            _live[index] = true;
            _consumers[index] = consumer;
            _tribes[index] = tribe;
            _origins[index] = metrics.CellOf(entrance);
            _rings[index] = -1;
            _best[index] = EntityId.None;
            _idle[index] = 0;
            LiveCount++;
            return index;
        }

        /// <summary>Cells searched so far around the entrance (the ring radius, −1 before the first step).</summary>
        public int RingOf(int index) => _rings[index];

        /// <summary>True when the search has nothing more to look at.</summary>
        public bool IsExhausted(int index) => _rings[index] >= MaxCells;

        /// <summary>Grows search <paramref name="index"/> by <paramref name="blocks"/> rings of 2 × 2-cell blocks (stops once it has a source).</summary>
        public void Step(int index, World world, ForestIndex forest, IExploration seen, int blocks)
        {
            if (!_live[index])
            {
                return;
            }

            _idle[index] = 0;
            MapMetrics map = world.Map.Metrics;
            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            SpatialIndex cells = world.Entities.SceneryIndex;
            int keep = Wood.KeepOf(world, _tribes[index], false); // the tribe's wood left per tree: those trees are not sources
            for (int step = 0; step < blocks * 2 && _best[index].IsNone && _rings[index] < MaxCells; step++)
            {
                int r = ++_rings[index];
                int length = r == 0 ? 1 : 8 * r;
                int bestTurn = int.MaxValue;
                for (int i = 0; i < length; i++)
                {
                    CellCoord c = IdleSearches.RingCell(map, _origins[index], r, i);
                    if (forest.UnitsAt(c) <= 0 || !seen.IsExplored(_tribes[index], c))
                    {
                        continue;
                    }

                    for (int slot = cells.First(map.CellIndex(c)); slot >= 0; slot = cells.Next(slot))
                    {
                        EntityId id = scenery.IdAt(slot);
                        if (Wood.IsSource(world, id, WoodSourceKinds.Both) && Wood.IsFree(world, id, keep) && i < bestTurn)
                        {
                            _best[index] = id;
                            bestTurn = i;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// The source found, if it is still free. A found source that is no longer free makes the search start over; with
        /// none found yet it keeps growing on the next steps. False when there is nothing to take now.
        /// </summary>
        public bool TryPick(int index, World world, out EntityId source)
        {
            source = _live[index] ? _best[index] : EntityId.None;
            if (source.IsNone)
            {
                return false;
            }

            if (Wood.IsFree(world, source, Wood.KeepOf(world, _tribes[index], false)))
            {
                return true;
            }

            _best[index] = EntityId.None;
            _rings[index] = -1;
            source = EntityId.None;
            return false;
        }

        /// <summary>One turn passes: searches unused for <paramref name="idleTurns"/> turns, or whose consumer is gone, are freed.</summary>
        public void Tick(IWoodConsumers consumers, int idleTurns)
        {
            for (int i = 0; i < _live.Length; i++)
            {
                if (_live[i] && (++_idle[i] > idleTurns || !consumers.TryGetInfo(_consumers[i], out _)))
                {
                    Release(i);
                }
            }
        }

        /// <summary>Starts the search of <paramref name="index"/> again from its centre (after it ran out: wood may grow back).</summary>
        public void Restart(int index)
        {
            if (_live[index])
            {
                _rings[index] = -1;
                _best[index] = EntityId.None;
            }
        }

        /// <summary>Frees search <paramref name="index"/>.</summary>
        public void Release(int index)
        {
            if (_live[index])
            {
                _live[index] = false;
                LiveCount--;
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_live.Length);
            for (int i = 0; i < _live.Length; i++)
            {
                if (!_live[i])
                {
                    continue;
                }

                hasher.Add(i);
                hasher.Add(_consumers[i].Raw);
                hasher.Add(_tribes[i].Raw);
                hasher.Add(_origins[i].X | (_origins[i].Z << 16));
                hasher.Add(_rings[i]);
                hasher.Add(_best[i].Raw);
                hasher.Add(_idle[i]);
            }
        }

        private void Grow(int size)
        {
            Array.Resize(ref _live, size);
            Array.Resize(ref _consumers, size);
            Array.Resize(ref _tribes, size);
            Array.Resize(ref _origins, size);
            Array.Resize(ref _rings, size);
            Array.Resize(ref _best, size);
            Array.Resize(ref _idle, size);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_live);
            writer.AddArray(_consumers);
            writer.AddArray(_tribes);
            writer.AddArray(_origins);
            writer.AddArray(_rings);
            writer.AddArray(_best);
            writer.AddArray(_idle);
            writer.Add(LiveCount);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _live, 1 << 24);
            reader.ReadArray(ref _consumers, 1 << 24);
            reader.ReadArray(ref _tribes, 1 << 24);
            reader.ReadArray(ref _origins, 1 << 24);
            reader.ReadArray(ref _rings, 1 << 24);
            reader.ReadArray(ref _best, 1 << 24);
            reader.ReadArray(ref _idle, 1 << 24);
            LiveCount = reader.ReadInt();
        }
    }
}
