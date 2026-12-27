using System;
using Populous.Data.Levels;
using Populous.Data.Looks;

namespace Populous.Data.Skirmish
{
    /// <summary>
    /// One seat of a skirmish (plan F19.5.1): seat k plays as tribe k (D2) on one of the map's sites, with its look, AI and
    /// per-seat overrides (null = the general value).
    /// </summary>
    public sealed class SkirmishSeat : IEquatable<SkirmishSeat>
    {
        /// <summary>Most teams (P1); 0 = no team.</summary>
        public const int MaxTeams = 4;

        /// <summary>Default AI skill preset (difficulty.json).</summary>
        public const string DefaultSkill = "normal";

        private SkirmishSeat(Builder b)
        {
            Seat = b.Seat;
            Control = b.Control;
            Site = b.Site;
            Look = b.Look == null || b.Look.IsEmpty ? null : b.Look;
            AiCharacter = string.IsNullOrEmpty(b.AiCharacter) ? null : b.AiCharacter;
            AiSkill = string.IsNullOrEmpty(b.AiSkill) ? DefaultSkill : b.AiSkill;
            StartMana = b.StartMana;
            Availability = b.Availability == null || b.Availability.IsEmpty ? null : b.Availability;
            Team = b.Team;
            IncomePercent = b.IncomePercent;
            StartPossessions = b.StartPossessions;
            MaxPopulation = b.MaxPopulation;
            TerrainAdvantage = b.TerrainAdvantage;
        }

        /// <summary>Seat 1-8 = the tribe id it plays as.</summary>
        public int Seat { get; }

        /// <summary>Who plays it.</summary>
        public SeatControl Control { get; }

        /// <summary>Index of the source site (0-based: the level's tribe order, or the generator's start order); ignored when closed.</summary>
        public int Site { get; }

        /// <summary>Colour, shaman, style; null = the tribe's defaults.</summary>
        public TribeLookOverride Look { get; }

        /// <summary>AI character id (characters.json); null = drawn from the match seed.</summary>
        public string AiCharacter { get; }

        /// <summary>AI skill preset id.</summary>
        public string AiSkill { get; }

        /// <summary>Start mana; null = the general one.</summary>
        public int? StartMana { get; }

        /// <summary>Availability changes; null = the general lists.</summary>
        public SeatAvailabilityOverride Availability { get; }

        /// <summary>Team 0-4; 0 = alone.</summary>
        public int Team { get; }

        /// <summary>Mana income percentage (P11).</summary>
        public int IncomePercent { get; }

        /// <summary>Start troops; null = the general one (F19.6 H2).</summary>
        public StartPossessions StartPossessions { get; }

        /// <summary>People cap; null = the general one; 0 = no cap (F19.6 H2).</summary>
        public int? MaxPopulation { get; }

        /// <summary>Terrain advantage of the seat on a procedural map (−2…+2, F19.6).</summary>
        public int TerrainAdvantage { get; }

        /// <summary>True when somebody plays it.</summary>
        public bool IsOpen => Control != SeatControl.Closed;

        /// <inheritdoc />
        public bool Equals(SkirmishSeat other) =>
            other != null && Seat == other.Seat && Control == other.Control && Site == other.Site && Equals(Look, other.Look)
            && string.Equals(AiCharacter, other.AiCharacter, StringComparison.Ordinal) && string.Equals(AiSkill, other.AiSkill, StringComparison.Ordinal)
            && StartMana == other.StartMana && Equals(Availability, other.Availability) && Team == other.Team && IncomePercent == other.IncomePercent
            && Equals(StartPossessions, other.StartPossessions) && MaxPopulation == other.MaxPopulation && TerrainAdvantage == other.TerrainAdvantage;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as SkirmishSeat);

        /// <inheritdoc />
        public override int GetHashCode() => (Seat * 31) + ((int)Control * 7) + Site;

        /// <summary>A mutable seat to build from.</summary>
        public sealed class Builder
        {
            /// <summary>Seat 1-8.</summary>
            public int Seat = 1;

            /// <summary>Control.</summary>
            public SeatControl Control = SeatControl.Computer;

            /// <summary>Site index.</summary>
            public int Site;

            /// <summary>Look.</summary>
            public TribeLookOverride Look;

            /// <summary>AI character.</summary>
            public string AiCharacter;

            /// <summary>AI skill.</summary>
            public string AiSkill;

            /// <summary>Start mana.</summary>
            public int? StartMana;

            /// <summary>Availability changes.</summary>
            public SeatAvailabilityOverride Availability;

            /// <summary>Team.</summary>
            public int Team;

            /// <summary>Income %.</summary>
            public int IncomePercent = 100;

            /// <summary>Start troops.</summary>
            public StartPossessions StartPossessions;

            /// <summary>People cap.</summary>
            public int? MaxPopulation;

            /// <summary>Terrain advantage.</summary>
            public int TerrainAdvantage;

            /// <summary>A builder for <paramref name="seat"/>.</summary>
            public Builder(int seat = 1) => Seat = seat;

            /// <summary>A builder with the values of <paramref name="seat"/>.</summary>
            public static Builder From(SkirmishSeat seat) => new Builder(seat.Seat)
            {
                Control = seat.Control, Site = seat.Site, Look = seat.Look, AiCharacter = seat.AiCharacter, AiSkill = seat.AiSkill,
                StartMana = seat.StartMana, Availability = seat.Availability, Team = seat.Team, IncomePercent = seat.IncomePercent,
                StartPossessions = seat.StartPossessions, MaxPopulation = seat.MaxPopulation, TerrainAdvantage = seat.TerrainAdvantage,
            };

            /// <summary>The checked seat (shape only; cross-seat rules are <see cref="SkirmishSetup.Validate"/>).</summary>
            /// <exception cref="ArgumentOutOfRangeException">A value out of range.</exception>
            public SkirmishSeat Build()
            {
                Check(Seat, 1, SkirmishSetup.MaxSeats, nameof(Seat));
                Check(Site, 0, SkirmishSetup.MaxSeats - 1, nameof(Site));
                Check(Team, 0, MaxTeams, nameof(Team));
                Check(IncomePercent, LevelTribeRules.MinIncomePercent, LevelTribeRules.MaxIncomePercent, nameof(IncomePercent));
                Check(TerrainAdvantage, -2, 2, nameof(TerrainAdvantage));
                if (StartMana < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(StartMana));
                }

                if (MaxPopulation < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(MaxPopulation));
                }

                if (Control != SeatControl.Closed && Control != SeatControl.Human && Control != SeatControl.Computer)
                {
                    throw new ArgumentOutOfRangeException(nameof(Control));
                }

                return new SkirmishSeat(this);
            }

            private static void Check(int value, int min, int max, string name)
            {
                if (value < min || value > max)
                {
                    throw new ArgumentOutOfRangeException(name, value, name + " must be " + min + " … " + max);
                }
            }
        }
    }
}
