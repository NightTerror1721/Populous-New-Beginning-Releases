using System;

namespace Populous.Simulation.Selection
{
    /// <summary>
    /// The command groups a unit belongs to (plan F6, D2): bit <c>k</c> = group <c>k + 1</c>. Groups are numbered from 1
    /// for the player (keys 1 … 9 and 0 are groups 1 … 10); up to <see cref="MaxGroups"/>.
    /// </summary>
    public readonly struct CommandGroupMask : IEquatable<CommandGroupMask>
    {
        /// <summary>Most groups a mask holds (the 16 bits of <see cref="Bits"/>).</summary>
        public const int MaxGroups = 16;

        private CommandGroupMask(ushort bits)
        {
            Bits = bits;
        }

        /// <summary>No group.</summary>
        public static CommandGroupMask None => default;

        /// <summary>The raw bits (hashing and the console).</summary>
        public ushort Bits { get; }

        /// <summary>True when the unit is in no group.</summary>
        public bool IsEmpty => Bits == 0;

        /// <summary>A mask from its raw bits.</summary>
        public static CommandGroupMask FromBits(ushort bits) => new CommandGroupMask(bits);

        /// <summary>True when the mask holds <paramref name="group"/> (1 … 16); false for any other number.</summary>
        public bool Contains(int group) => IsValidGroup(group) && (Bits & BitOf(group)) != 0;

        /// <summary>The mask plus <paramref name="group"/>; unchanged for a number outside 1 … 16.</summary>
        public CommandGroupMask With(int group) => IsValidGroup(group) ? new CommandGroupMask((ushort)(Bits | BitOf(group))) : this;

        /// <summary>The mask without <paramref name="group"/>; unchanged for a number outside 1 … 16.</summary>
        public CommandGroupMask Without(int group) => IsValidGroup(group) ? new CommandGroupMask((ushort)(Bits & ~BitOf(group))) : this;

        /// <summary>True for 1 … <see cref="MaxGroups"/>.</summary>
        public static bool IsValidGroup(int group) => group >= 1 && group <= MaxGroups;

        /// <inheritdoc />
        public bool Equals(CommandGroupMask other) => Bits == other.Bits;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is CommandGroupMask other && Bits == other.Bits;

        /// <inheritdoc />
        public override int GetHashCode() => Bits;

        /// <summary>Equality.</summary>
        public static bool operator ==(CommandGroupMask a, CommandGroupMask b) => a.Bits == b.Bits;

        /// <summary>Inequality.</summary>
        public static bool operator !=(CommandGroupMask a, CommandGroupMask b) => a.Bits != b.Bits;

        /// <summary>The groups as "1,3,10" ("none" when empty; allocates, debug only).</summary>
        public override string ToString()
        {
            if (Bits == 0)
            {
                return "none";
            }

            string text = string.Empty;
            for (int group = 1; group <= MaxGroups; group++)
            {
                if (Contains(group))
                {
                    text += (text.Length == 0 ? string.Empty : ",") + group;
                }
            }

            return text;
        }

        private static int BitOf(int group) => 1 << (group - 1);
    }
}
