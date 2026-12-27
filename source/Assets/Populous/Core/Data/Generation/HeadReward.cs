using System;

namespace Populous.Data.Generation
{
    /// <summary>
    /// What one stone head gives and asks (plan F19.6 §9.2): its spell, charges per worship, worship time at the full rate,
    /// people for the full rate and uses. <c>default</c> (no spell) = "not set" in <see cref="StoneHeadSpec.Custom"/>.
    /// </summary>
    public readonly struct HeadReward : IEquatable<HeadReward>
    {
        /// <summary>Fewest seconds of worship at the full rate.</summary>
        public const int MinSeconds = 10;

        /// <summary>Most seconds of worship at the full rate.</summary>
        public const int MaxSeconds = 600;

        /// <summary>Most people for the full rate (10 for the strongest spells).</summary>
        public const int MaxPeople = 10;

        /// <summary>Most charges per worship (the <c>spell-charges</c> piece allows 15; the screen caps at the spell's max).</summary>
        public const int MaxCharges = 15;

        /// <summary>Most uses of a head.</summary>
        public const int MaxUses = 8;

        /// <summary>Worship checks per second: 12 game turns a second, a check every 4th turn.</summary>
        public const int ChecksPerSecond = 3;

        /// <summary>A head reward.</summary>
        /// <exception cref="ArgumentException">An empty spell or a value out of range.</exception>
        public HeadReward(string spell, int charges, int worshipSeconds, int people, int uses)
        {
            if (string.IsNullOrEmpty(spell))
            {
                throw new ArgumentException("a head reward needs a spell", nameof(spell));
            }

            Check(charges, 1, MaxCharges, nameof(charges));
            Check(worshipSeconds, MinSeconds, MaxSeconds, nameof(worshipSeconds));
            Check(people, 1, MaxPeople, nameof(people));
            Check(uses, 1, MaxUses, nameof(uses));
            Spell = spell;
            Charges = charges;
            WorshipSeconds = worshipSeconds;
            People = people;
            Uses = uses;
        }

        /// <summary>The spell id given per worship; null = not set.</summary>
        public string Spell { get; }

        /// <summary>Charges given per worship.</summary>
        public int Charges { get; }

        /// <summary>Seconds of worship at the full rate.</summary>
        public int WorshipSeconds { get; }

        /// <summary>People for the full rate (the worship piece's <c>peopleForFullRate</c>).</summary>
        public int People { get; }

        /// <summary>Times the head can be worshipped.</summary>
        public int Uses { get; }

        /// <summary>False for <c>default</c>.</summary>
        public bool IsSet => Spell != null;

        /// <summary>The worship piece's <c>needed</c>: seconds × 3 checks.</summary>
        public int Needed => WorshipSeconds * ChecksPerSecond;

        /// <summary>A copy with another spell (same other values).</summary>
        public HeadReward WithSpell(string spell) => new HeadReward(spell, Charges, WorshipSeconds, People, Uses);

        /// <inheritdoc/>
        public bool Equals(HeadReward other) =>
            string.Equals(Spell, other.Spell, StringComparison.Ordinal) && Charges == other.Charges
            && WorshipSeconds == other.WorshipSeconds && People == other.People && Uses == other.Uses;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is HeadReward other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Spell == null ? 0 : StringComparer.Ordinal.GetHashCode(Spell);
                return (((((((hash * 31) + Charges) * 31) + WorshipSeconds) * 31) + People) * 31) + Uses;
            }
        }

        /// <inheritdoc/>
        public override string ToString() =>
            IsSet ? Spell + " x" + Charges + " " + WorshipSeconds + "s P" + People + " u" + Uses : "(auto)";

        private static void Check(int value, int min, int max, string name)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(name, value, "expected " + min + "-" + max);
            }
        }
    }
}
