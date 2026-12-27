using System;
using System.Collections.Generic;
using Populous.Data.Levels;

namespace Populous.Data.Skirmish
{
    /// <summary>What every seat can cast and build (R3, R5, R6, R7): sorted unique id lists + the special spell.</summary>
    public sealed class SkirmishAvailability : IEquatable<SkirmishAvailability>
    {
        /// <summary>Spells that charge at the start by default (R6).</summary>
        public static readonly IReadOnlyList<string> DefaultCharging = new[] { "blast", "convert" };

        private readonly LevelAvailability _lists;

        /// <summary>Availability.</summary>
        /// <param name="spells">Spell ids.</param>
        /// <param name="buildings">Building ids.</param>
        /// <param name="chargingAtStart">Spells charging at the start; null = <see cref="DefaultCharging"/>.</param>
        /// <param name="special">The special spell.</param>
        public SkirmishAvailability(IReadOnlyList<string> spells, IReadOnlyList<string> buildings, IReadOnlyList<string> chargingAtStart = null,
            SpecialSpellChoice special = SpecialSpellChoice.None)
        {
            _lists = new LevelAvailability(spells, buildings, chargingAtStart ?? DefaultCharging);
            Special = special;
        }

        /// <summary>Spell ids (sorted).</summary>
        public IReadOnlyList<string> Spells => _lists.Spells;

        /// <summary>Building ids (sorted).</summary>
        public IReadOnlyList<string> Buildings => _lists.Buildings;

        /// <summary>Spells charging at the start (sorted).</summary>
        public IReadOnlyList<string> ChargingAtStart => _lists.ChargingAtStart;

        /// <summary>The special spell.</summary>
        public SpecialSpellChoice Special { get; }

        /// <summary>The level's lists ("level defaults", R5), Blast and Convert charging, no special.</summary>
        public static SkirmishAvailability FromLevel(LevelAvailability level)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            return new SkirmishAvailability(level.Spells, level.Buildings);
        }

        /// <summary>These lists with <paramref name="change"/> applied (null = unchanged).</summary>
        public SkirmishAvailability With(SeatAvailabilityOverride change)
        {
            if (change == null || change.IsEmpty)
            {
                return this;
            }

            return new SkirmishAvailability(Apply(Spells, change.AddSpells, change.RemoveSpells), Apply(Buildings, change.AddBuildings, change.RemoveBuildings),
                ChargingAtStart, change.Special ?? Special);
        }

        /// <inheritdoc />
        public bool Equals(SkirmishAvailability other) => other != null && _lists.Equals(other._lists) && Special == other.Special;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as SkirmishAvailability);

        /// <inheritdoc />
        public override int GetHashCode() => (_lists.GetHashCode() * 31) + (int)Special;

        private static List<string> Apply(IReadOnlyList<string> list, IReadOnlyList<string> add, IReadOnlyList<string> remove)
        {
            var result = new List<string>(list.Count + add.Count);
            for (int i = 0; i < list.Count; i++)
            {
                if (!Contains(remove, list[i]))
                {
                    result.Add(list[i]);
                }
            }

            for (int i = 0; i < add.Count; i++)
            {
                if (!result.Contains(add[i]))
                {
                    result.Add(add[i]);
                }
            }

            return result;
        }

        private static bool Contains(IReadOnlyList<string> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], id, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
