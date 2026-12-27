using System;

namespace Populous.Data.Skirmish
{
    /// <summary>
    /// The victory gargoyle of a skirmish (own rule): a gargoyle placed as far from every start as from the others; the tribe
    /// whose people finish worshipping it wins the match (<c>win-match</c>). Immutable.
    /// </summary>
    public sealed class VictoryGargoyle : IEquatable<VictoryGargoyle>
    {
        /// <summary>Worship minutes at the full rate the screen offers (Q3 a: default 10).</summary>
        public static readonly int[] MinuteChoices = { 5, 10, 15, 20, 30 };

        /// <summary>Default worship minutes at the full rate (Q3 a).</summary>
        public const int DefaultMinutes = 10;

        /// <summary>Default people for the full rate (Q3 a).</summary>
        public const int DefaultPeople = 15;

        /// <summary>Fewest people for the full rate.</summary>
        public const int MinPeople = 5;

        /// <summary>Most people for the full rate.</summary>
        public const int MaxPeople = 30;

        /// <summary>Fewest minutes.</summary>
        public const int MinMinutes = 1;

        /// <summary>Most minutes (the worship piece holds at most 100000 checks = 9 h 15 min).</summary>
        public const int MaxMinutes = 60;

        /// <summary>The defaults: 10 minutes, 15 people.</summary>
        public static readonly VictoryGargoyle Default = new VictoryGargoyle(DefaultMinutes, DefaultPeople);

        /// <summary>Clamps both values to their ranges.</summary>
        public VictoryGargoyle(int minutes, int people)
        {
            Minutes = Math.Max(MinMinutes, Math.Min(MaxMinutes, minutes));
            People = Math.Max(MinPeople, Math.Min(MaxPeople, people));
        }

        /// <summary>Worship minutes at the full rate.</summary>
        public int Minutes { get; }

        /// <summary>People for the full rate (the worship piece's peopleForFullRate).</summary>
        public int People { get; }

        /// <summary>The worship piece's needed value: 3 checks a second (every 4th of 12 turns).</summary>
        public int Needed => Minutes * 60 * 3;

        /// <summary>A copy with other minutes.</summary>
        public VictoryGargoyle WithMinutes(int minutes) => new VictoryGargoyle(minutes, People);

        /// <summary>A copy with other people.</summary>
        public VictoryGargoyle WithPeople(int people) => new VictoryGargoyle(Minutes, people);

        /// <inheritdoc />
        public bool Equals(VictoryGargoyle other) => other != null && other.Minutes == Minutes && other.People == People;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as VictoryGargoyle);

        /// <inheritdoc />
        public override int GetHashCode() => (Minutes * 31) + People;
    }
}
