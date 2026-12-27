using System;
using Populous.AI.Saving;
using Populous.Core.Serialization;
using Populous.Simulation;
using Populous.Simulation.Pieces;
using Populous.Simulation.Triggers;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// The discoveries the level still offers (plan F15.3, design module <c>capabilities</c>): what a human sees as question
    /// marks. The AI knows which rewards remain but not which worship site gives which; a reward leaves the pool when it is
    /// given. One entry per unspent trigger bound to a site. Derived from the world, so not hashed.
    /// </summary>
    public sealed class RewardPool
    {
        private Entry[] _entries = Array.Empty<Entry>();
        private int _count;

        /// <summary>Rewards still to be found.</summary>
        public int Count => _count;

        /// <summary>The reward at <paramref name="index"/>.</summary>
        public ref readonly Entry At(int index) => ref _entries[index];

        /// <summary>Lists the rewards of the unspent site triggers of <paramref name="view"/>.</summary>
        public void Refresh(IWorldView view)
        {
            ITriggerTableView triggers = view.Triggers;
            PieceContent content = view.Definitions.Content;
            if (_entries.Length < triggers.Count)
            {
                _entries = new Entry[triggers.Count];
            }

            _count = 0;
            for (int i = 0; content != null && i < triggers.Count; i++)
            {
                CompiledTrigger trigger = triggers[i];
                if (trigger.Site.IsNone || triggers.State(i).Spent || !RewardPieces.TryLook(content, trigger.Actions, out RewardLook look))
                {
                    continue;
                }

                _entries[_count++] = new Entry(look.Kind, look.Definition, look.Count, i);
            }
        }

        /// <summary>How many remaining rewards are of <paramref name="kind"/> and <paramref name="definition"/>.</summary>
        public int CountOf(RewardLookKind kind, int definition)
        {
            int count = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_entries[i].Kind == kind && _entries[i].Definition == definition)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>One remaining reward.</summary>
        public readonly struct Entry
        {
            /// <summary>An entry.</summary>
            public Entry(RewardLookKind kind, int definition, int count, int trigger)
            {
                Kind = kind;
                Definition = definition;
                Count = count;
                Trigger = trigger;
            }

            /// <summary>Spell, building, mana or script.</summary>
            public RewardLookKind Kind { get; }

            /// <summary>The spell or building index (or the amount for mana).</summary>
            public int Definition { get; }

            /// <summary>Charges or uses (0 = for good).</summary>
            public int Count { get; }

            /// <summary>The trigger that gives it.</summary>
            public int Trigger { get; }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_entries.Length);
            for (int i = 0; i < _entries.Length; i++)
            {
                writer.Add(_entries[i]);
            }

            writer.Add(_count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            int entriesCount = reader.ReadCount(1 << 24);
            if (_entries.Length != entriesCount)
            {
                _entries = new Entry[entriesCount];
            }

            for (int i = 0; i < _entries.Length; i++)
            {
                _entries[i] = reader.ReadRewardEntry();
            }

            _count = reader.ReadInt();
        }
    }
}
