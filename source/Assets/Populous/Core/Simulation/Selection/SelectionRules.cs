using System;
using Populous.Data.Definitions;

namespace Populous.Simulation.Selection
{
    /// <summary>The selection rules of a match (from <see cref="GameRules"/>, the box limit maybe overridden by the match options).</summary>
    public readonly struct SelectionRules : IEquatable<SelectionRules>
    {
        /// <summary>Rules.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Groups outside 1 … 16 or a negative box limit.</exception>
        public SelectionRules(int commandGroups, int boxMaxSideUnits)
        {
            if (commandGroups < 1 || commandGroups > CommandGroupMask.MaxGroups)
            {
                throw new ArgumentOutOfRangeException(nameof(commandGroups), commandGroups, "1 … " + CommandGroupMask.MaxGroups);
            }

            if (boxMaxSideUnits < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(boxMaxSideUnits), boxMaxSideUnits, "0 (no limit) or more");
            }

            CommandGroups = commandGroups;
            BoxMaxSideUnits = boxMaxSideUnits;
        }

        /// <summary>Ten groups and the original's 20-cell box (the defaults of <see cref="GameRules"/>).</summary>
        public static SelectionRules Default => new SelectionRules(GameRules.DefaultCommandGroups, GameRules.DefaultSelectionBoxMaxSideUnits);

        /// <summary>Command groups each tribe has (1 … 16).</summary>
        public int CommandGroups { get; }

        /// <summary>Longest side of a selection box in world units; 0 = no limit.</summary>
        public int BoxMaxSideUnits { get; }

        /// <summary>False for <c>default</c> (no groups).</summary>
        public bool IsValid => CommandGroups >= 1;

        /// <summary>True when <paramref name="group"/> is one of this match's groups (1 … <see cref="CommandGroups"/>).</summary>
        public bool IsGroup(int group) => group >= 1 && group <= CommandGroups;

        /// <summary>The rules of <paramref name="rules"/>, with <paramref name="boxLimitOverride"/> replacing the box limit when set.</summary>
        public static SelectionRules From(GameRules rules, int? boxLimitOverride = null)
        {
            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            return new SelectionRules(rules.CommandGroups, boxLimitOverride ?? rules.SelectionBoxMaxSideUnits);
        }

        /// <inheritdoc />
        public bool Equals(SelectionRules other) => CommandGroups == other.CommandGroups && BoxMaxSideUnits == other.BoxMaxSideUnits;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is SelectionRules other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (CommandGroups * 397) ^ BoxMaxSideUnits;
    }
}
