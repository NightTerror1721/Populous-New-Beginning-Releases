using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Simulation.Entities;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// Trees waiting to grow back (plan F8, D27; the original's invisible dormant tree, scenery 17): {tree definition, cell,
    /// turns left}. Not entities: they block nothing and cost no entity slot. Counted down once per turn by
    /// <c>scenery.wood</c>; kept in creation order (deterministic). Hashed.
    /// </summary>
    public sealed class TreeRegrowths : IStateHashable, ITreeRegrowthsView
    {
        private DefinitionIndex[] _definitions = new DefinitionIndex[16];
        private int[] _cells = new int[16];
        private int[] _turnsLeft = new int[16];
        private int _count;

        /// <summary>Records waiting.</summary>
        public int Count => _count;

        /// <summary>The tree definition of record <paramref name="index"/>.</summary>
        public DefinitionIndex DefinitionAt(int index) => _definitions[index];

        /// <summary>The cell index of record <paramref name="index"/>.</summary>
        public int CellAt(int index) => _cells[index];

        /// <summary>Turns left of record <paramref name="index"/>.</summary>
        public int TurnsLeftAt(int index) => _turnsLeft[index];

        /// <summary>A tree of <paramref name="definition"/> taken down on cell <paramref name="cell"/> grows back in <paramref name="turns"/> turns.</summary>
        public void Add(DefinitionIndex definition, int cell, int turns)
        {
            if (_count == _cells.Length)
            {
                int size = _cells.Length * 2;
                Array.Resize(ref _definitions, size);
                Array.Resize(ref _cells, size);
                Array.Resize(ref _turnsLeft, size);
            }

            _definitions[_count] = definition;
            _cells[_count] = cell;
            _turnsLeft[_count] = Math.Max(1, turns);
            _count++;
        }

        /// <summary>One turn passes for record <paramref name="index"/>; true when it is due.</summary>
        public bool CountDown(int index) => --_turnsLeft[index] <= 0;

        /// <summary>Tries record <paramref name="index"/> again in <paramref name="turns"/> turns.</summary>
        public void Retry(int index, int turns) => _turnsLeft[index] = Math.Max(1, turns);

        /// <summary>Removes record <paramref name="index"/> (the ones after it move up, keeping their order).</summary>
        public void RemoveAt(int index)
        {
            for (int i = index; i < _count - 1; i++)
            {
                _definitions[i] = _definitions[i + 1];
                _cells[i] = _cells[i + 1];
                _turnsLeft[i] = _turnsLeft[i + 1];
            }

            _count--;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_count);
            for (int i = 0; i < _count; i++)
            {
                hasher.Add((uint)_definitions[i].Value);
                hasher.Add(_cells[i]);
                hasher.Add(_turnsLeft[i]);
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_definitions.Length);
            for (int i = 0; i < _definitions.Length; i++)
            {
                writer.Add(_definitions[i]);
            }

            writer.AddArray(_cells);
            writer.AddArray(_turnsLeft);
            writer.Add(_count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            int definitionsCount = reader.ReadCount(1 << 24);
            if (_definitions.Length != definitionsCount)
            {
                _definitions = new DefinitionIndex[definitionsCount];
            }

            for (int i = 0; i < _definitions.Length; i++)
            {
                _definitions[i] = reader.ReadDefinitionIndex();
            }

            reader.ReadArray(ref _cells, 1 << 24);
            reader.ReadArray(ref _turnsLeft, 1 << 24);
            _count = reader.ReadInt();
        }
    }
}
