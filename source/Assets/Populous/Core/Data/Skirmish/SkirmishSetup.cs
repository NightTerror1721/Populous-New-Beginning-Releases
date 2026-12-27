using System;
using System.Collections.Generic;
using Populous.Data.Levels;
using Populous.Data.Looks;

namespace Populous.Data.Skirmish
{
    /// <summary>
    /// Everything chosen on the skirmish screen (plan F19.5.1, R1-R7): the map source, one seat per site, the shared
    /// availability and the match rules. Immutable; turned into an ordinary level by the builder (D1), checked by
    /// <see cref="Validate"/> (D6).
    /// </summary>
    public sealed class SkirmishSetup : IEquatable<SkirmishSetup>
    {
        /// <summary>Fewest open seats.</summary>
        public const int MinSeats = 2;

        /// <summary>Most seats.</summary>
        public const int MaxSeats = 8;

        /// <summary>Most start mana (Q8).</summary>
        public const int MaxStartMana = 500_000;

        /// <summary>Start mana step (Q8).</summary>
        public const int ManaStep = 5_000;

        /// <summary>The hut, without which a tribe cannot grow (warning <see cref="SkirmishIssueKind.NoHut"/>).</summary>
        public const string HutId = "hut";

        private readonly SkirmishSeat[] _seats;

        private SkirmishSetup(Builder b, SkirmishSeat[] seats)
        {
            Map = b.Map;
            _seats = seats;
            Availability = b.Availability;
            StartMana = b.StartMana;
            Rules = b.Rules;
            ShamanLives = b.ShamanLives;
            MaxPopulation = b.MaxPopulation;
            MaxBuildings = b.MaxBuildings;
            AlliancesFixed = b.AlliancesFixed;
            StartPossessions = b.StartPossessions ?? StartPossessions.Map;
            SpeedPercent = b.SpeedPercent;
            VictoryGargoyle = b.VictoryGargoyle;
        }

        /// <summary>The map.</summary>
        public SkirmishMapSource Map { get; }

        /// <summary>One seat per site of the map, seat 1 first.</summary>
        public IReadOnlyList<SkirmishSeat> Seats => _seats;

        /// <summary>Shared availability.</summary>
        public SkirmishAvailability Availability { get; }

        /// <summary>Start mana of every seat; null = the game's.</summary>
        public int? StartMana { get; }

        /// <summary>Level options (fog of war, no reincarnation delay…).</summary>
        public LevelRules Rules { get; }

        /// <summary>Shaman lives; null = infinite; 1-20.</summary>
        public int? ShamanLives { get; }

        /// <summary>People cap per tribe; null = none, not even the game's own.</summary>
        public int? MaxPopulation { get; }

        /// <summary>Buildings cap per tribe; null = none.</summary>
        public int? MaxBuildings { get; }

        /// <summary>True when alliances cannot change in the match (P1).</summary>
        public bool AlliancesFixed { get; }

        /// <summary>Start troops of every seat.</summary>
        public StartPossessions StartPossessions { get; }

        /// <summary>The victory gargoyle (plan F19.6 §9.4); null = none (default).</summary>
        public VictoryGargoyle VictoryGargoyle { get; }

        /// <summary>
        /// Start speed in % of normal: 100 = the options' start speed (gameplay.gameSpeed), 200 / 300 / 400 = ×2 / ×3 / ×4 (the
        /// preset wins only when it changes it). A tick-rate multiplier, not a simulation rule.
        /// </summary>
        public int SpeedPercent { get; }

        /// <summary>The session multiplier the preset asks for (1–4, nearest), or null to keep the options' start speed.</summary>
        public int? StartSpeedMultiplier => SpeedMultiplierOf(SpeedPercent);

        /// <summary>The multiplier of <paramref name="percent"/>: null at 100 % or less (the options decide), else 2–4.</summary>
        public static int? SpeedMultiplierOf(int percent)
        {
            if (percent <= 100)
            {
                return null;
            }

            int nearest = (percent + 50) / 100;
            return Math.Max(2, Math.Min(4, nearest));
        }

        /// <summary>
        /// Problems of the setup, errors and warnings (<see cref="SkirmishIssue.IsWarning"/>), in a stable order.
        /// </summary>
        /// <param name="defaultLooks">Default look of each tribe, index 0 = tribe 1 (for seats without a colour or shaman of their own).</param>
        /// <param name="siteCount">Sites of the map.</param>
        /// <param name="isSpell">True for a known spell id; null = not checked.</param>
        /// <param name="isBuilding">True for a known building id; null = not checked.</param>
        public IReadOnlyList<SkirmishIssue> Validate(IReadOnlyList<TribeLook> defaultLooks, int siteCount, Func<string, bool> isSpell = null,
            Func<string, bool> isBuilding = null)
        {
            var issues = new List<SkirmishIssue>();
            if (_seats.Length != siteCount)
            {
                issues.Add(new SkirmishIssue(SkirmishIssueKind.SeatCount, 0));
            }

            int open = 0, humans = 0, firstTeam = -1;
            bool rival = false; // two open seats that are not on one team
            for (int i = 0; i < _seats.Length; i++)
            {
                SkirmishSeat seat = _seats[i];
                if (!seat.IsOpen)
                {
                    continue;
                }

                open++;
                humans += seat.Control == SeatControl.Human ? 1 : 0;
                if (firstTeam < 0)
                {
                    firstTeam = seat.Team;
                }
                else
                {
                    rival |= seat.Team == 0 || firstTeam == 0 || seat.Team != firstTeam;
                }

                if (seat.Site >= siteCount)
                {
                    issues.Add(new SkirmishIssue(SkirmishIssueKind.SiteOutOfRange, seat.Seat));
                }

                TribeLook look = LookOf(seat, defaultLooks);
                for (int j = 0; j < i; j++)
                {
                    SkirmishSeat other = _seats[j];
                    if (!other.IsOpen)
                    {
                        continue;
                    }

                    TribeLook otherLook = LookOf(other, defaultLooks);
                    if (look.ColourId != null && string.Equals(look.ColourId, otherLook.ColourId, StringComparison.Ordinal))
                    {
                        issues.Add(new SkirmishIssue(SkirmishIssueKind.ColourTwice, seat.Seat));
                    }

                    if (look.ShamanDesign != 0 && look.ShamanDesign == otherLook.ShamanDesign)
                    {
                        issues.Add(new SkirmishIssue(SkirmishIssueKind.ShamanTwice, seat.Seat));
                    }

                    if (seat.Site == other.Site)
                    {
                        issues.Add(new SkirmishIssue(SkirmishIssueKind.SiteTwice, seat.Seat));
                    }
                }

                if (seat.StartMana.HasValue && !ManaOk(seat.StartMana.Value))
                {
                    issues.Add(new SkirmishIssue(SkirmishIssueKind.ManaOutOfRange, seat.Seat));
                }

                SkirmishAvailability lists = Availability.With(seat.Availability);
                if (!Contains(lists.Buildings, HutId))
                {
                    issues.Add(new SkirmishIssue(SkirmishIssueKind.NoHut, seat.Seat));
                }

                StartPossessions possessions = seat.StartPossessions ?? StartPossessions;
                int cap = seat.MaxPopulation ?? MaxPopulation ?? 0;
                if (!possessions.MapDefault && cap > 0 && possessions.UnitTotal + 1 > cap)
                {
                    issues.Add(new SkirmishIssue(SkirmishIssueKind.StartOverPopulation, seat.Seat));
                }

                if (seat.Availability != null)
                {
                    CheckIds(issues, seat.Availability.AddSpells, isSpell, SkirmishIssueKind.UnknownSpell, seat.Seat);
                    CheckIds(issues, seat.Availability.AddBuildings, isBuilding, SkirmishIssueKind.UnknownBuilding, seat.Seat);
                }
            }

            if (open < MinSeats)
            {
                issues.Add(new SkirmishIssue(SkirmishIssueKind.TooFewSeats, 0));
            }
            else if (!rival)
            {
                issues.Add(new SkirmishIssue(SkirmishIssueKind.NoRival, 0));
            }

            if (humans > 1)
            {
                issues.Add(new SkirmishIssue(SkirmishIssueKind.MoreThanOneHuman, 0));
            }
            else if (humans == 0)
            {
                issues.Add(new SkirmishIssue(SkirmishIssueKind.NoHuman, 0));
            }

            if (StartMana.HasValue && !ManaOk(StartMana.Value))
            {
                issues.Add(new SkirmishIssue(SkirmishIssueKind.ManaOutOfRange, 0));
            }

            CheckIds(issues, Availability.Spells, isSpell, SkirmishIssueKind.UnknownSpell, 0);
            CheckIds(issues, Availability.ChargingAtStart, isSpell, SkirmishIssueKind.UnknownSpell, 0);
            CheckIds(issues, Availability.Buildings, isBuilding, SkirmishIssueKind.UnknownBuilding, 0);
            return issues;
        }

        /// <summary>
        /// <see cref="SkirmishIssueKind.StartBaseDoesNotFit"/> warnings of a build of this setup (<see cref="SkirmishLevelBuilder.Build"/>).
        /// </summary>
        public static void AddFitIssues(SkirmishBuild build, IList<SkirmishIssue> issues, int seats)
        {
            for (int seat = 1; build != null && seat <= seats; seat++)
            {
                int missing = build.MissingBuildings(seat);
                if (missing > 0)
                {
                    issues.Add(new SkirmishIssue(SkirmishIssueKind.StartBaseDoesNotFit, seat,
                        missing.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                }
            }

            if (build != null && build.GargoyleMissing)
            {
                issues.Add(new SkirmishIssue(SkirmishIssueKind.GargoyleNoSite, 0, null));
            }
        }

        /// <summary>True when <paramref name="issues"/> holds an error (not only warnings).</summary>
        public static bool HasErrors(IReadOnlyList<SkirmishIssue> issues)
        {
            for (int i = 0; i < issues.Count; i++)
            {
                if (!issues[i].IsWarning)
                {
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc />
        public bool Equals(SkirmishSetup other)
        {
            if (other == null || !Map.Equals(other.Map) || _seats.Length != other._seats.Length || !Availability.Equals(other.Availability)
                || StartMana != other.StartMana || Rules != other.Rules || ShamanLives != other.ShamanLives || MaxPopulation != other.MaxPopulation
                || MaxBuildings != other.MaxBuildings || AlliancesFixed != other.AlliancesFixed || !StartPossessions.Equals(other.StartPossessions)
                || SpeedPercent != other.SpeedPercent || !Equals(VictoryGargoyle, other.VictoryGargoyle))
            {
                return false;
            }

            for (int i = 0; i < _seats.Length; i++)
            {
                if (!_seats[i].Equals(other._seats[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as SkirmishSetup);

        /// <inheritdoc />
        public override int GetHashCode() => (Map.GetHashCode() * 31) + _seats.Length;

        private static bool ManaOk(int mana) => mana >= 0 && mana <= MaxStartMana && mana % ManaStep == 0;

        private static TribeLook LookOf(SkirmishSeat seat, IReadOnlyList<TribeLook> defaults)
        {
            TribeLook basis = defaults != null && seat.Seat - 1 < defaults.Count ? defaults[seat.Seat - 1] : default;
            return seat.Look == null ? basis : seat.Look.ApplyTo(basis);
        }

        private static void CheckIds(List<SkirmishIssue> issues, IReadOnlyList<string> ids, Func<string, bool> known, SkirmishIssueKind kind, int seat)
        {
            for (int i = 0; known != null && ids != null && i < ids.Count; i++)
            {
                if (!known(ids[i]))
                {
                    issues.Add(new SkirmishIssue(kind, seat, ids[i]));
                }
            }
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

        /// <summary>A mutable setup to build from.</summary>
        public sealed class Builder
        {
            /// <summary>Map source.</summary>
            public SkirmishMapSource Map;

            /// <summary>Seats, seat 1 first.</summary>
            public IReadOnlyList<SkirmishSeat> Seats;

            /// <summary>Shared availability.</summary>
            public SkirmishAvailability Availability;

            /// <summary>Start mana; null = the game's.</summary>
            public int? StartMana;

            /// <summary>Level options.</summary>
            public LevelRules Rules;

            /// <summary>Shaman lives; null = infinite.</summary>
            public int? ShamanLives;

            /// <summary>People cap.</summary>
            public int? MaxPopulation;

            /// <summary>Buildings cap.</summary>
            public int? MaxBuildings;

            /// <summary>Alliances fixed.</summary>
            public bool AlliancesFixed;

            /// <summary>Start troops.</summary>
            public StartPossessions StartPossessions;

            /// <summary>Speed %.</summary>
            public int SpeedPercent = 100;

            /// <summary>Victory gargoyle; null = none.</summary>
            public VictoryGargoyle VictoryGargoyle;

            /// <summary>A builder with the values of <paramref name="setup"/>.</summary>
            public static Builder From(SkirmishSetup setup) => new Builder
            {
                Map = setup.Map, Seats = setup.Seats, Availability = setup.Availability, StartMana = setup.StartMana, Rules = setup.Rules,
                ShamanLives = setup.ShamanLives, MaxPopulation = setup.MaxPopulation, MaxBuildings = setup.MaxBuildings,
                AlliancesFixed = setup.AlliancesFixed, StartPossessions = setup.StartPossessions, SpeedPercent = setup.SpeedPercent,
                VictoryGargoyle = setup.VictoryGargoyle,
            };

            /// <summary>The checked setup (shape only; see <see cref="Validate"/> for the rules a start needs).</summary>
            /// <exception cref="ArgumentException">No map, no availability, seats out of order or a value out of range.</exception>
            public SkirmishSetup Build()
            {
                if (Map == null)
                {
                    throw new ArgumentException("a setup needs a map", nameof(Map));
                }

                if (Availability == null)
                {
                    throw new ArgumentException("a setup needs availability", nameof(Availability));
                }

                int count = Seats?.Count ?? 0;
                if (count < MinSeats || count > MaxSeats)
                {
                    throw new ArgumentException("a setup needs " + MinSeats + "-" + MaxSeats + " seats, not " + count, nameof(Seats));
                }

                var seats = new SkirmishSeat[count];
                for (int i = 0; i < count; i++)
                {
                    seats[i] = Seats[i] ?? throw new ArgumentException("seat " + (i + 1) + " is null", nameof(Seats));
                    if (seats[i].Seat != i + 1)
                    {
                        throw new ArgumentException("seat " + (i + 1) + " says it is seat " + seats[i].Seat, nameof(Seats));
                    }
                }

                if (ShamanLives < 1 || ShamanLives > LevelTribeRules.MaxShamanLives)
                {
                    throw new ArgumentOutOfRangeException(nameof(ShamanLives));
                }

                if (MaxPopulation < 1 || MaxBuildings < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(MaxPopulation));
                }

                if (SpeedPercent < 50 || SpeedPercent > 400)
                {
                    throw new ArgumentOutOfRangeException(nameof(SpeedPercent));
                }

                return new SkirmishSetup(this, seats);
            }
        }
    }
}
