using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Where the tribe's last big spells fell (an earthquake after another on the same place): what is left standing there was
    /// missed by the first and would most likely be missed again, and the people are already dying of it.
    /// </summary>
    internal sealed class SpellStrikes
    {
        /// <summary>Strikes remembered (the oldest is forgotten first).</summary>
        public const int Capacity = 4;

        private readonly Strike[] _strikes = new Strike[Capacity];
        private int _next;

        /// <summary>Remembers a spell that fell at <paramref name="at"/> and wrecks <paramref name="radius"/> units round it.</summary>
        public void Add(WorldCoord at, int radius, long until)
        {
            _strikes[_next] = new Strike(at, radius, until);
            _next = (_next + 1) % Capacity;
        }

        /// <summary>Forgets them all.</summary>
        public void Clear()
        {
            System.Array.Clear(_strikes, 0, Capacity);
            _next = 0;
        }

        /// <summary>Whether <paramref name="at"/> lies where one of them fell, not yet forgotten at <paramref name="tick"/>.</summary>
        public bool Covers(MapMetrics metrics, WorldCoord at, long tick)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (tick < _strikes[i].Until && metrics.IsWithinUnits(at, _strikes[i].At, _strikes[i].Radius))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Adds the state (nothing before the first strike).</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (_strikes[i].Until != 0)
                {
                    hasher.Add(_strikes[i].At.RawX);
                    hasher.Add(_strikes[i].At.RawZ);
                    hasher.Add(_strikes[i].Radius);
                    hasher.Add(_strikes[i].Until);
                }
            }
        }

        /// <summary>Writes every field.</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_next);
            for (int i = 0; i < Capacity; i++)
            {
                writer.Add(_strikes[i].At);
                writer.Add(_strikes[i].Radius);
                writer.Add(_strikes[i].Until);
            }
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            _next = reader.ReadInt();
            for (int i = 0; i < Capacity; i++)
            {
                _strikes[i] = new Strike(reader.ReadWorldCoord(), reader.ReadInt(), reader.ReadLong());
            }
        }

        private readonly struct Strike
        {
            public Strike(WorldCoord at, int radius, long until)
            {
                At = at;
                Radius = radius;
                Until = until;
            }

            public WorldCoord At { get; }

            public int Radius { get; }

            public long Until { get; }
        }
    }
}
