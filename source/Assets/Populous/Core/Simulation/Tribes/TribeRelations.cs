using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.Levels;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// Who fights whom (plan F11.4, <c>World.Relations</c>): the alliance matrix of the tribes (set by the level and network
    /// games). Two tribes are enemies unless they are the same tribe, allied, or either is neutral. Hashed.
    /// </summary>
    public sealed class TribeRelations : IStateHashable, ITribeRelationsView
    {
        private readonly bool[] _allied = new bool[(TribeId.MaxTribes + 1) * (TribeId.MaxTribes + 1)];

        /// <summary>True when <paramref name="a"/> and <paramref name="b"/> are allies (a tribe is not its own ally).</summary>
        public bool IsAllied(TribeId a, TribeId b) => _allied[Index(a, b)];

        /// <summary>Makes <paramref name="a"/> and <paramref name="b"/> allies or not (both ways).</summary>
        public void SetAllied(TribeId a, TribeId b, bool allied)
        {
            if (a == b)
            {
                return;
            }

            _allied[Index(a, b)] = allied;
            _allied[Index(b, a)] = allied;
        }

        /// <summary>
        /// The start of a match: the alliances of <paramref name="level"/> (skirmish teams, the original headers' masks), both ways
        /// when either tribe names the other. Everybody else is an enemy.
        /// </summary>
        public void Start(LevelDefinition level)
        {
            Array.Clear(_allied, 0, _allied.Length);
            for (int i = 0; i < level.Tribes.Count; i++)
            {
                for (int j = 0; j < level.Tribes.Count; j++)
                {
                    if (level.Tribes[i].IsAlliedWith(level.Tribes[j].Id))
                    {
                        SetAllied(level.Tribes[i].Id, level.Tribes[j].Id, true);
                    }
                }
            }
        }

        /// <summary>True when people of <paramref name="a"/> and <paramref name="b"/> fight each other.</summary>
        public bool AreEnemies(TribeId a, TribeId b) => a != b && !a.IsNeutral && !b.IsNeutral && !IsAllied(a, b);

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < _allied.Length; i++)
            {
                if (_allied[i])
                {
                    hasher.Add(i);
                }
            }
        }

        private static int Index(TribeId a, TribeId b) => (a.Raw * (TribeId.MaxTribes + 1)) + b.Raw;

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_allied);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            if (WorldLayout.Of(reader) >= WorldLayout.Alliances)
            {
                reader.ReadArray(_allied.AsSpan());
                return;
            }

            // Up to 0.1.0 a match never took its level's alliances: those saves hold none, so the level's (Start) stay.
            Span<bool> none = stackalloc bool[(TribeId.MaxTribes + 1) * (TribeId.MaxTribes + 1)];
            reader.ReadArray(none);
        }
    }
}
