using Populous.Core.Serialization;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// Expensive searches allowed per tick (plan F8, D20): wood, food, water, distributor refreshes. Reset by
    /// <see cref="ActivitySystem"/> at the start of each tick; a refused unit tries again on its next turn. Totals since
    /// the match started are kept for <c>sim.stats</c>.
    /// </summary>
    public sealed class SearchBudget : ISearchBudgetView
    {
        private readonly int _perTick;

        /// <summary>A budget of <paramref name="perTick"/> searches per tick (0 or less = none allowed).</summary>
        public SearchBudget(int perTick)
        {
            _perTick = perTick;
        }

        /// <summary>Searches taken this tick.</summary>
        public int Taken { get; private set; }

        /// <summary>Searches refused this tick.</summary>
        public int Refused { get; private set; }

        /// <summary>Searches allowed per tick.</summary>
        public int PerTick => _perTick;

        /// <summary>Searches taken since the match started.</summary>
        public long TotalTaken { get; private set; }

        /// <summary>Searches refused since the match started.</summary>
        public long TotalRefused { get; private set; }

        /// <summary>Takes one search; false when the tick's budget is spent.</summary>
        public bool TryTake()
        {
            if (Taken < _perTick)
            {
                Taken++;
                TotalTaken++;
                return true;
            }

            Refused++;
            TotalRefused++;
            return false;
        }

        /// <summary>Starts a new tick.</summary>
        public void Reset()
        {
            Taken = 0;
            Refused = 0;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _perTick
            writer.Add(Taken);
            writer.Add(Refused);
            writer.Add(TotalTaken);
            writer.Add(TotalRefused);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Taken = reader.ReadInt();
            Refused = reader.ReadInt();
            TotalTaken = reader.ReadLong();
            TotalRefused = reader.ReadLong();
        }
    }
}
