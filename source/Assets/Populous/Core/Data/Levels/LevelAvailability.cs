using System;
using System.Collections.Generic;

namespace Populous.Data.Levels
{
    /// <summary>What every tribe can cast and build at the start of a level, as definition ids (sorted, unique).</summary>
    public sealed class LevelAvailability : IEquatable<LevelAvailability>
    {
        private readonly string[] _spells;
        private readonly string[] _buildings;
        private readonly string[] _chargingAtStart;

        /// <summary>Availability lists (any order; stored sorted, ordinal).</summary>
        /// <param name="spells">Spell ids.</param>
        /// <param name="buildings">Building ids.</param>
        /// <param name="chargingAtStart">Spells that charge from the first turn; null = every available spell (plan F19.5.2).</param>
        /// <exception cref="ArgumentException">An empty or repeated id.</exception>
        public LevelAvailability(IReadOnlyList<string> spells, IReadOnlyList<string> buildings, IReadOnlyList<string> chargingAtStart = null)
        {
            _spells = SortedUnique(spells, nameof(spells));
            _buildings = SortedUnique(buildings, nameof(buildings));
            _chargingAtStart = chargingAtStart == null ? null : SortedUnique(chargingAtStart, nameof(chargingAtStart));
        }

        /// <summary>Nothing available.</summary>
        public static LevelAvailability Empty { get; } = new LevelAvailability(null, null);

        /// <summary>Spell definition ids.</summary>
        public IReadOnlyList<string> Spells => _spells;

        /// <summary>Building definition ids.</summary>
        public IReadOnlyList<string> Buildings => _buildings;

        /// <summary>
        /// Spells whose charging is on at the start; the rest start with charging off (the player switches it on). Null =
        /// every available spell charges (the default of every level before F19.5); empty = none.
        /// </summary>
        public IReadOnlyList<string> ChargingAtStart => _chargingAtStart;

        /// <summary>True when <paramref name="spell"/> charges from the first turn.</summary>
        public bool ChargesAtStart(string spell) =>
            _chargingAtStart == null || Array.BinarySearch(_chargingAtStart, spell, StringComparer.Ordinal) >= 0;

        /// <inheritdoc />
        public bool Equals(LevelAvailability other) =>
            other != null && SameItems(_spells, other._spells) && SameItems(_buildings, other._buildings)
            && (_chargingAtStart == null ? other._chargingAtStart == null : other._chargingAtStart != null && SameItems(_chargingAtStart, other._chargingAtStart));

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as LevelAvailability);

        /// <inheritdoc />
        public override int GetHashCode() => (_spells.Length * 31) + _buildings.Length;

        internal static string[] SortedUnique(IReadOnlyList<string> ids, string name)
        {
            if (ids == null || ids.Count == 0)
            {
                return Array.Empty<string>();
            }

            var copy = new string[ids.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                if (string.IsNullOrEmpty(ids[i]))
                {
                    throw new ArgumentException("empty definition id", name);
                }

                copy[i] = ids[i];
            }

            Array.Sort(copy, StringComparer.Ordinal);
            for (int i = 1; i < copy.Length; i++)
            {
                if (string.Equals(copy[i - 1], copy[i], StringComparison.Ordinal))
                {
                    throw new ArgumentException("definition id " + copy[i] + " is listed twice", name);
                }
            }

            return copy;
        }

        private static bool SameItems(string[] a, string[] b)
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
