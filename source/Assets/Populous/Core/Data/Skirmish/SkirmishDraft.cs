using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Data.Generation;
using Populous.Data.Levels;
using Populous.Data.Looks;

namespace Populous.Data.Skirmish
{
    /// <summary>
    /// The skirmish screen's editable state (plan F19.5.6): what the widgets change, with the screen's rules (a site picked
    /// by another seat is swapped, a map change resets sites, "level defaults" re-reads the level). Plain data, no Unity:
    /// <see cref="Build"/> gives the immutable <see cref="SkirmishSetup"/>; <see cref="SkirmishSetup.Validate"/> judges it.
    /// </summary>
    public sealed class SkirmishDraft
    {
        private readonly SkirmishSeat.Builder[] _seats = new SkirmishSeat.Builder[SkirmishSetup.MaxSeats];
        private readonly SortedSet<string> _spells = new SortedSet<string>(StringComparer.Ordinal);
        private readonly SortedSet<string> _buildings = new SortedSet<string>(StringComparer.Ordinal);
        private readonly SortedSet<string> _charging = new SortedSet<string>(StringComparer.Ordinal);
        private LevelAvailability _levelDefaults = LevelAvailability.Empty;

        /// <summary>The character a new seat starts with: the standard one (pick "drawn" in the menu for a random one).</summary>
        public const string DefaultAiCharacter = "balanced";

        /// <summary>
        /// A draft on level <paramref name="levelId"/> with <paramref name="sites"/> sites, seat 1 human, the rest computer, every
        /// seat with the <see cref="DefaultAiCharacter"/>.
        /// </summary>
        public SkirmishDraft(string levelId, int sites, LevelAvailability levelDefaults)
        {
            for (int i = 0; i < _seats.Length; i++)
            {
                _seats[i] = new SkirmishSeat.Builder(i + 1)
                {
                    Control = i == 0 ? SeatControl.Human : SeatControl.Computer, Site = i, AiCharacter = DefaultAiCharacter,
                };
            }

            foreach (string id in SkirmishAvailability.DefaultCharging)
            {
                _charging.Add(id);
            }

            SetLevel(levelId, sites, levelDefaults);
        }

        /// <summary>True for a generated map.</summary>
        public bool IsProcedural { get; private set; }

        /// <summary>The level of a level source.</summary>
        public string LevelId { get; private set; }

        /// <summary>Sites of the map (the seat count).</summary>
        public int Sites { get; private set; }

        /// <summary>Generator values of a procedural source (tribes = <see cref="Sites"/>).</summary>
        public ProceduralMapSpec.Builder Procedural { get; } = new ProceduralMapSpec.Builder();

        /// <summary>Start mana of every seat; null = the game's.</summary>
        public int? StartMana { get; set; }

        /// <summary>Level options.</summary>
        public LevelRules Rules { get; set; }

        /// <summary>Shaman lives; null = infinite.</summary>
        public int? ShamanLives { get; set; }

        /// <summary>People cap; null = none.</summary>
        public int? MaxPopulation { get; set; }

        /// <summary>Buildings cap; null = none.</summary>
        public int? MaxBuildings { get; set; }

        /// <summary>Alliances fixed.</summary>
        public bool AlliancesFixed { get; set; }

        /// <summary>Start troops.</summary>
        public StartPossessions StartPossessions { get; set; } = StartPossessions.Map;

        /// <summary>Speed %.</summary>
        public int SpeedPercent { get; set; } = 100;

        /// <summary>Victory gargoyle (plan F19.6 §9.4); null = none.</summary>
        public VictoryGargoyle VictoryGargoyle { get; set; }

        /// <summary>The special spell.</summary>
        public SpecialSpellChoice Special { get; set; }

        /// <summary>Spells available (sorted).</summary>
        public IReadOnlyCollection<string> Spells => _spells;

        /// <summary>Buildings available (sorted).</summary>
        public IReadOnlyCollection<string> Buildings => _buildings;

        /// <summary>Spells charging at the start (sorted).</summary>
        public IReadOnlyCollection<string> Charging => _charging;

        /// <summary>Seat <paramref name="seat"/> (1-8), to edit.</summary>
        public SkirmishSeat.Builder Seat(int seat) => _seats[seat - 1];

        /// <summary>A level source: sites reset to 1..n, availability to the level's (R5).</summary>
        public void SetLevel(string levelId, int sites, LevelAvailability levelDefaults)
        {
            if (string.IsNullOrEmpty(levelId))
            {
                throw new ArgumentException("a level id is needed", nameof(levelId));
            }

            IsProcedural = false;
            LevelId = levelId;
            SetSites(sites);
            _levelDefaults = levelDefaults ?? LevelAvailability.Empty;
            LevelDefaults();
        }

        /// <summary>A procedural source with <paramref name="tribes"/> sites; the availability stays.</summary>
        public void SetProcedural(int tribes)
        {
            IsProcedural = true;
            SetSites(tribes);
            Procedural.Tribes = tribes;
        }

        /// <summary>The level's own spells and buildings (empty for a procedural map).</summary>
        public LevelAvailability LevelAvailability => _levelDefaults;

        /// <summary>The level's availability again ("level defaults", R5); a procedural map keeps the current lists.</summary>
        public void LevelDefaults()
        {
            if (IsProcedural)
            {
                return;
            }

            _spells.Clear();
            _buildings.Clear();
            foreach (string id in _levelDefaults.Spells)
            {
                _spells.Add(id);
            }

            foreach (string id in _levelDefaults.Buildings)
            {
                _buildings.Add(id);
            }

            _charging.RemoveWhere(id => !_spells.Contains(id));
        }

        /// <summary>Turns spell <paramref name="id"/> on or off; off also stops it charging.</summary>
        public void SetSpell(string id, bool on)
        {
            if (on)
            {
                _spells.Add(id);
            }
            else
            {
                _spells.Remove(id);
                _charging.Remove(id);
            }
        }

        /// <summary>Turns building <paramref name="id"/> on or off.</summary>
        public void SetBuilding(string id, bool on)
        {
            if (on)
            {
                _buildings.Add(id);
            }
            else
            {
                _buildings.Remove(id);
            }
        }

        /// <summary>Spell <paramref name="id"/> charges from the start (P10); on also makes it available.</summary>
        public void SetCharging(string id, bool on)
        {
            if (on)
            {
                _charging.Add(id);
                _spells.Add(id);
            }
            else
            {
                _charging.Remove(id);
            }
        }

        /// <summary>
        /// Gives <paramref name="site"/> to <paramref name="seat"/>; an open seat that had it takes the seat's old site
        /// (the screen's marker click).
        /// </summary>
        public void TakeSite(int seat, int site)
        {
            if (site < 0 || site >= Sites)
            {
                throw new ArgumentOutOfRangeException(nameof(site));
            }

            SkirmishSeat.Builder taker = Seat(seat);
            for (int i = 0; i < Sites; i++)
            {
                if (_seats[i] != taker && _seats[i].Site == site)
                {
                    _seats[i].Site = taker.Site;
                }
            }

            taker.Site = site;
        }

        /// <summary>The setup.</summary>
        /// <exception cref="ArgumentException">A seat or a procedural value out of range.</exception>
        public SkirmishSetup Build()
        {
            var seats = new SkirmishSeat[Sites];
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i] = _seats[i].Build();
            }

            SkirmishMapSource map = IsProcedural ? SkirmishMapSource.FromSpec(Procedural.Build()) : SkirmishMapSource.FromLevel(LevelId);
            return new SkirmishSetup.Builder
            {
                Map = map,
                Seats = seats,
                Availability = new SkirmishAvailability(new List<string>(_spells), new List<string>(_buildings), new List<string>(_charging), Special),
                StartMana = StartMana,
                Rules = Rules,
                ShamanLives = ShamanLives,
                MaxPopulation = MaxPopulation,
                MaxBuildings = MaxBuildings,
                AlliancesFixed = AlliancesFixed,
                StartPossessions = StartPossessions,
                SpeedPercent = SpeedPercent,
                VictoryGargoyle = VictoryGargoyle,
            }.Build();
        }

        /// <summary>A draft with the values of <paramref name="setup"/> (the last match, a preset).</summary>
        public static SkirmishDraft From(SkirmishSetup setup, LevelAvailability levelDefaults)
        {
            if (setup == null)
            {
                throw new ArgumentNullException(nameof(setup));
            }

            var draft = new SkirmishDraft(setup.Map.LevelId ?? "procedural", setup.Seats.Count, levelDefaults);
            if (setup.Map.IsProcedural)
            {
                ProceduralMapSpec spec = setup.Map.Procedural;
                draft.SetProcedural(spec.Tribes);
                ProceduralMapSpec.Builder p = draft.Procedural;
                p.Size = spec.Size;
                p.TypeId = spec.TypeId;
                p.Seed = spec.Seed;
                p.Symmetry = spec.Symmetry;
                p.LandPercent = spec.LandPercent;
                p.CoastIrregularity = spec.CoastIrregularity;
                p.Relief = spec.Relief;
                p.Roughness = spec.Roughness;
                p.Mountains = spec.Mountains;
                p.Terraces = spec.Terraces;
                p.Slopes = spec.Slopes;
                p.StartRadius = spec.StartRadius;
                p.TreesPercent = spec.TreesPercent;
                p.Clumping = spec.Clumping;
                p.WildPercent = spec.WildPercent;
                p.Heads = spec.Heads;
                p.RandomInequality = spec.RandomInequality;
                p.SurpriseInequality = spec.SurpriseInequality;
                p.World = spec.World;
            }

            for (int i = 0; i < setup.Seats.Count; i++)
            {
                draft._seats[i] = SkirmishSeat.Builder.From(setup.Seats[i]);
            }

            draft._spells.Clear();
            draft._buildings.Clear();
            draft._charging.Clear();
            draft._spells.UnionWith(setup.Availability.Spells);
            draft._buildings.UnionWith(setup.Availability.Buildings);
            draft._charging.UnionWith(setup.Availability.ChargingAtStart);
            draft.Special = setup.Availability.Special;
            draft.StartMana = setup.StartMana;
            draft.Rules = setup.Rules;
            draft.ShamanLives = setup.ShamanLives;
            draft.MaxPopulation = setup.MaxPopulation;
            draft.MaxBuildings = setup.MaxBuildings;
            draft.AlliancesFixed = setup.AlliancesFixed;
            draft.StartPossessions = setup.StartPossessions;
            draft.SpeedPercent = setup.SpeedPercent;
            draft.VictoryGargoyle = setup.VictoryGargoyle;
            return draft;
        }

        private void SetSites(int sites)
        {
            if (sites < SkirmishSetup.MinSeats || sites > SkirmishSetup.MaxSeats)
            {
                throw new ArgumentOutOfRangeException(nameof(sites));
            }

            Sites = sites;
            for (int i = 0; i < _seats.Length; i++)
            {
                _seats[i].Site = i < sites ? i : 0;
            }
        }
    }
}
