using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// A tribe's dangers right now (plan F15.3, design module <c>threats</c>): at most <see cref="Capacity"/> threats, kept by
    /// <see cref="ThreatsModule"/>. Defence orders its answers by urgency, the strategist reads severity. Hashed with the AI.
    /// </summary>
    public sealed class ThreatList : IStateHashable
    {
        /// <summary>Threats kept at once.</summary>
        public const int Capacity = 16;

        private readonly Threat[] _threats = new Threat[Capacity];

        /// <summary>Threats now.</summary>
        public int Count { get; private set; }

        /// <summary>The threat at <paramref name="index"/> (0 … <see cref="Count"/> − 1).</summary>
        public ref readonly Threat At(int index) => ref _threats[index];

        /// <summary>The highest severity among noticed threats (0 when none).</summary>
        public int WorstSeverity
        {
            get
            {
                int worst = 0;
                for (int i = 0; i < Count; i++)
                {
                    if (_threats[i].Noticed && _threats[i].Severity > worst)
                    {
                        worst = _threats[i].Severity;
                    }
                }

                return worst;
            }
        }

        /// <summary>The index of the most urgent noticed threat, or −1.</summary>
        public int MostUrgent()
        {
            int best = -1;
            for (int i = 0; i < Count; i++)
            {
                if (_threats[i].Noticed && (best < 0 || _threats[i].Urgency > _threats[best].Urgency))
                {
                    best = i;
                }
            }

            return best;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Count);
            for (int i = 0; i < Count; i++)
            {
                _threats[i].AppendTo(ref hasher);
            }
        }

        internal ref Threat Edit(int index) => ref _threats[index];

        internal bool TryAdd(in Threat threat)
        {
            if (Count == Capacity)
            {
                return false;
            }

            _threats[Count++] = threat;
            return true;
        }

        internal void RemoveAt(int index)
        {
            _threats[index] = _threats[--Count];
            _threats[Count] = default;
        }

        internal void Clear()
        {
            for (int i = 0; i < Count; i++)
            {
                _threats[i] = default;
            }

            Count = 0;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_threats.Length);
            for (int i = 0; i < _threats.Length; i++)
            {
                _threats[i].WriteState(writer);
            }

            writer.Add(Count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote (AI layout <paramref name="version"/>).</summary>
        internal void ReadState(StateReader reader, ushort version)
        {
            reader.ExpectCount(_threats.Length);
            for (int i = 0; i < _threats.Length; i++)
            {
                _threats[i].ReadState(reader, version);
            }

            Count = reader.ReadInt();
        }
    }
}
