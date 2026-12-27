using System;
using System.Collections.Generic;
using Populous.Data.Levels;

namespace Populous.Data.Skirmish
{
    /// <summary>What one seat changes of the general availability (R3): only the differences (sparse).</summary>
    public sealed class SeatAvailabilityOverride : IEquatable<SeatAvailabilityOverride>
    {
        private readonly string[] _addSpells;
        private readonly string[] _removeSpells;
        private readonly string[] _addBuildings;
        private readonly string[] _removeBuildings;

        /// <summary>An override; null lists = none.</summary>
        /// <exception cref="ArgumentException">An empty or repeated id, or an id both added and removed.</exception>
        public SeatAvailabilityOverride(IReadOnlyList<string> addSpells = null, IReadOnlyList<string> removeSpells = null,
            IReadOnlyList<string> addBuildings = null, IReadOnlyList<string> removeBuildings = null, SpecialSpellChoice? special = null)
        {
            _addSpells = LevelAvailability.SortedUnique(addSpells, nameof(addSpells));
            _removeSpells = LevelAvailability.SortedUnique(removeSpells, nameof(removeSpells));
            _addBuildings = LevelAvailability.SortedUnique(addBuildings, nameof(addBuildings));
            _removeBuildings = LevelAvailability.SortedUnique(removeBuildings, nameof(removeBuildings));
            CheckDisjoint(_addSpells, _removeSpells, "spell");
            CheckDisjoint(_addBuildings, _removeBuildings, "building");
            Special = special;
        }

        /// <summary>Spells added.</summary>
        public IReadOnlyList<string> AddSpells => _addSpells;

        /// <summary>Spells removed.</summary>
        public IReadOnlyList<string> RemoveSpells => _removeSpells;

        /// <summary>Buildings added.</summary>
        public IReadOnlyList<string> AddBuildings => _addBuildings;

        /// <summary>Buildings removed.</summary>
        public IReadOnlyList<string> RemoveBuildings => _removeBuildings;

        /// <summary>The seat's own special spell; null = the general one.</summary>
        public SpecialSpellChoice? Special { get; }

        /// <summary>True when it changes nothing.</summary>
        public bool IsEmpty => _addSpells.Length == 0 && _removeSpells.Length == 0 && _addBuildings.Length == 0 && _removeBuildings.Length == 0
            && !Special.HasValue;

        /// <inheritdoc />
        public bool Equals(SeatAvailabilityOverride other) =>
            other != null && Same(_addSpells, other._addSpells) && Same(_removeSpells, other._removeSpells)
            && Same(_addBuildings, other._addBuildings) && Same(_removeBuildings, other._removeBuildings) && Special == other.Special;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as SeatAvailabilityOverride);

        /// <inheritdoc />
        public override int GetHashCode() => (_addSpells.Length * 31) + _removeSpells.Length + (_addBuildings.Length * 7) + _removeBuildings.Length;

        private static void CheckDisjoint(string[] add, string[] remove, string what)
        {
            for (int i = 0; i < add.Length; i++)
            {
                if (Array.BinarySearch(remove, add[i], StringComparer.Ordinal) >= 0)
                {
                    throw new ArgumentException(what + " " + add[i] + " is both added and removed");
                }
            }
        }

        private static bool Same(string[] a, string[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
