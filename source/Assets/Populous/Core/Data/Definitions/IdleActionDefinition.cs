using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// One idle action a waiting person of a role may do (plan F8, D30): how many turns it lasts, how likely it is among
    /// the role's actions, and whether the person must be alone in its waiting cell. The view picks the clip
    /// (<c>people.json</c> <c>poseClips</c>, idle-action).
    /// </summary>
    public sealed class IdleActionDefinition : IEquatable<IdleActionDefinition>
    {
        /// <summary>An idle action.</summary>
        /// <exception cref="ArgumentException">Turns or weight below 1.</exception>
        public IdleActionDefinition(UnitRole role, int turns, bool aloneInCell = false, int weight = 1)
        {
            if (turns < 1 || weight < 1)
            {
                throw new ArgumentException("idle action: turns and weight must be 1 or more");
            }

            Role = role;
            Turns = turns;
            AloneInCell = aloneInCell;
            Weight = weight;
        }

        /// <summary>Who does it.</summary>
        public UnitRole Role { get; }

        /// <summary>How long (turns).</summary>
        public int Turns { get; }

        /// <summary>Only when nobody else waits in the cell.</summary>
        public bool AloneInCell { get; }

        /// <summary>Relative chance among the role's actions that may run (one action: no extra draw).</summary>
        public int Weight { get; }

        /// <inheritdoc />
        public bool Equals(IdleActionDefinition other) =>
            other != null && Role == other.Role && Turns == other.Turns && AloneInCell == other.AloneInCell && Weight == other.Weight;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as IdleActionDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => ((int)Role * 397) ^ Turns;
    }
}
