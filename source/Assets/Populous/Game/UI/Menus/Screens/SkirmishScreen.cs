using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Generation;
using Populous.Data.Levels;
using Populous.Data.Looks;
using Populous.Data.Skirmish;
using Populous.UI.Menus;
using UnityEngine;

namespace Populous.UI.Menus.Screens
{
    /// <summary>
    /// The skirmish screen (plan F19.5.6), on the menu system: a columns screen (map source and list, the map preview with
    /// its start markers, tabs Players / Spells and buildings / Rules, a footer) whose widgets read and write one
    /// <see cref="SkirmishDraft"/> through <c>skirmish.*</c> bindings; the issues line and the Start button follow
    /// <see cref="SkirmishSetup.Validate"/>. Pickers grey a colour or shaman another open seat has; a marker press gives
    /// its site to the selected seat. Opened with <c>skirmish.open</c> (the last setup, else a 4-seat game on the first
    /// multiplayer level).
    /// </summary>
    public sealed partial class SkirmishScreen : IDisposable
    {
        /// <summary>Screen id in screens.json.</summary>
        public const string ScreenId = "skirmish";

        private static readonly string[] Controls = { "closed", "human", "computer" };
        private static readonly string[] Sizes = { "small", "medium", "large" };
        private static readonly string[] Specials = { "none", "bloodlust", "teleport", "armageddon", "drawn" };
        private static readonly string[] Lives = { "infinite", "1", "2", "3", "5", "10" };
        private static readonly string[] Speeds = { "options", "200", "300", "400" }; // Q4 a: "options" = gameplay.gameSpeed
        private static readonly string[] Populations = { "none", "50", "100", "200", "400" };
        private static readonly string[] BuildingCaps = { "none", "40", "80", "120", "160" };
        private static readonly string[] Teams = { "0", "1", "2", "3", "4" };
        private static readonly string[] Designs = { "default", "1", "2", "3", "4", "5", "6", "7", "8" };
        private static readonly string[] SeatManas = { "general", "0", "10000", "20000", "30000", "50000", "75000", "100000", "150000", "200000", "300000", "500000" };
        private static readonly string[] SeatPopulations = { "general", "50", "100", "200", "400" };
        private static readonly string[] SeatSpecials = { "general", "none", "bloodlust", "teleport", "armageddon", "drawn" };
        private static readonly string[] Advantages = { "-2", "-1", "0", "1", "2" };
        private static readonly string[] Symmetries = { "auto", "translation", "rotation", "free" };
        private static readonly string[] Lands = { "type", "20", "30", "40", "50", "60", "70", "80", "90" };
        private static readonly string[] Slopes = { "type", "gentle", "normal", "steep" };
        private static readonly string[] Placements = { "contested", "heights", "onePerTribe", "centre" };
        private static readonly string[] AdvantagePresets = { "even", "oneStrong", "oneWeak", "ladder", "custom" };
        private static readonly string[] AvailabilityOrigins = { "level", "all", "basic", "custom" };

        // P9 "Basic": the first spells and the plain buildings (no boats, balloons or the special spells).
        private static readonly string[] BasicSpells = { "blast", "convert", "lightning", "whirlwind", "insect-plague", "land-bridge", "swamp", "invisibility" };
        private static readonly string[] BasicBuildings = { "hut", "tower", "warrior-training", "temple", "spy-training", "firewarrior-training" };
        private static readonly string[] HeadSpecials = { "bloodlust", "teleport", "armageddon" };

        /// <summary>The per-seat settings dialog's screen id (plan F19.5.6, Q12).</summary>
        public const string SeatScreenId = "skirmishSeat";

        private static readonly string[] PlayerFilters = { "any", "2", "3", "4", "5", "6", "7", "8" };

        private readonly List<string> _levels = new List<string>();
        private readonly List<string> _types = new List<string>();
        private readonly Dictionary<string, (bool Land, bool OwnMountains)> _typeControls = new Dictionary<string, (bool, bool)>(StringComparer.Ordinal);

        // Torus and centre types: their start lattice or ring depends on the tribe count, so it redraws the map (F19.6 §9.1, Q1).
        private readonly HashSet<string> _tribesReshape = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _colours = new List<string> { "default" };
        private readonly List<string> _characters = new List<string> { "drawn" };
        private readonly List<string> _skills = new List<string>();
        private readonly List<string> _worlds = new List<string> { "auto", "any" };
        private readonly HashSet<string> _spellIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _buildingIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _spellOrder = new List<string>();
        private readonly List<string> _spellIcons = new List<string>();
        private readonly List<string> _buildingOrder = new List<string>();
        private readonly Dictionary<string, string> _levelNames = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _levelSites = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly System.Random _random = new System.Random();
        private Rows _levelRows;
        private GameDefinitions _definitions;
        private Populous.Data.Appearance.TribeColours _tribeColours;
        private readonly ISkirmishContent _content;
        private ISkirmishMapPreview _preview;
        private string _playersFilter = "any";
        private int _selected = 1;
        private int _editSeat = 1;
        private readonly List<string> _presets = new List<string>();
        private string _preset;
        private string _presetName = string.Empty;
        private ScreenHost _host;
        private SkirmishDraft _draft;
        private int _edits;
        private MatchTribeLooks _defaults = MatchTribeLooks.Classic;
        private IReadOnlyList<SkirmishIssue> _issues = Array.Empty<SkirmishIssue>();
        private string _buildError;

        /// <summary>The draft being edited, or null before the screen opened.</summary>
        public SkirmishDraft Draft => _draft;

        /// <summary>The map preview.</summary>
        public ISkirmishMapPreview Preview => _preview;

        /// <summary>The selected seat (marker presses give it their site).</summary>
        public int SelectedSeat => _draft != null && _selected <= _draft.Sites ? _selected : 1;

        /// <summary>A screen over <paramref name="content"/> (the app's baked content, player folder and game flow).</summary>
        public SkirmishScreen(ISkirmishContent content) => _content = content ?? throw new ArgumentNullException(nameof(content));

        /// <inheritdoc/>
        public void Dispose() => (_preview as IDisposable)?.Dispose();

        /// <summary>Registers the screen's bindings, conditions and actions on <paramref name="host"/>.</summary>
        public void Register(ScreenHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            SettingBinding b = host.Binding;
            ActionRegistry a = host.Actions;
            a.Register("skirmish.open", (c, arg) => Open());
            a.Register("skirmish.observe", (c, arg) => Observe());
            a.Register("skirmish.start", (c, arg) => Start());
            a.Register("skirmish.defaults", (c, arg) => Edit(() => _draft.LevelDefaults()));
            b.RegisterChoice("skirmish.availability", AvailabilityOrigin, v => Edit(() => SetAvailabilityOrigin(v)), () => AvailabilityOrigins);
            a.Register("skirmish.reseed", (c, arg) => Edit(() => _draft.Procedural.Seed = NewSeed()));
            a.RegisterCondition("skirmish.valid", arg => _draft != null && _buildError == null && !SkirmishSetup.HasErrors(_issues));
            a.RegisterCondition("skirmish.procedural", arg => _draft != null && _draft.IsProcedural);
            a.RegisterCondition("skirmish.typeLand", arg => TypeControls().Land);
            a.RegisterCondition("skirmish.typeOwnMountains", arg => TypeControls().OwnMountains);
            a.RegisterCondition("skirmish.seatOpen", arg => _draft != null && Seat(arg) >= 1 && Seat(arg) <= _draft.Sites
                && _draft.Seat(Seat(arg)).Control != SeatControl.Closed);
            a.RegisterCondition("skirmish.seatShown", arg => _draft != null && Seat(arg) <= _draft.Sites);
            a.RegisterCondition("skirmish.seatComputer", arg => _draft != null && Seat(arg) <= _draft.Sites
                && _draft.Seat(Seat(arg)).Control == SeatControl.Computer);
            a.RegisterCondition("skirmish.colourFree", arg => LookFree(arg, true));
            a.RegisterCondition("skirmish.shamanFree", arg => LookFree(arg, false));
            a.Register("skirmish.level", (c, arg) => Edit(() => SetLevel(arg)));
            a.Register("skirmish.randomSites", (c, arg) => Edit(RandomSites));
            a.Register("skirmish.randomLooks", (c, arg) => Edit(RandomLooks));

            _levelRows = new Rows(LevelCount, LevelCell);
            b.RegisterRows("skirmish.levelRows", _levelRows);
            b.RegisterRows("skirmish.spellRows", new Rows(() => _spellOrder.Count, SpellCell));
            b.RegisterRows("skirmish.buildingRows", new Rows(() => _buildingOrder.Count, BuildingCell));
            b.RegisterChoice("skirmish.map.players", () => _playersFilter, v =>
            {
                _playersFilter = Array.IndexOf(PlayerFilters, v) >= 0 ? v : "any";
                _levelRows.Changed();
            }, () => PlayerFilters);
            b.RegisterInt("skirmish.selectedSeat", () => SelectedSeat, v => _selected = Math.Max(1, Math.Min(SkirmishSetup.MaxSeats, v)));
            b.RegisterText("skirmish.map.info", InfoText);
            (_preview as IDisposable)?.Dispose();
            _preview = _content.CreatePreview(() => _draft, SeatRgb, PressMarker, () => _definitions, () => _edits);
            b.RegisterPreview("skirmish.preview", _preview);

            b.RegisterChoice("skirmish.map.kind", () => _draft == null ? "level" : _draft.IsProcedural ? "procedural" : "level",
                v => Edit(() => SetKind(v)), () => new[] { "level", "procedural" });
            b.RegisterChoice("skirmish.map.level", () => _draft?.LevelId, v => Edit(() => SetLevel(v)), () => _levels);
            b.RegisterChoice("skirmish.map.type", () => _draft?.Procedural.TypeId, v => Edit(() => _draft.Procedural.TypeId = v), () => _types);
            b.RegisterChoice("skirmish.map.size", () => SizeName(_draft?.Procedural.Size ?? MapSize.Medium),
                v => Edit(() => _draft.Procedural.Size = SizeOf(v)), () => Sizes);
            b.RegisterChoice("skirmish.map.tribes", () => (_draft?.Sites ?? 4).ToString(CultureInfo.InvariantCulture),
                v => Edit(() => _draft.SetProcedural(int.Parse(v, CultureInfo.InvariantCulture))), () => new[] { "2", "3", "4", "5", "6", "7", "8" });
            b.RegisterInt("skirmish.map.heads", () => _draft?.Procedural.Heads?.Count ?? StoneHeadSpec.Default.Count,
                v => Edit(() => _draft.Procedural.Heads = WithCount(_draft.Procedural.Heads ?? StoneHeadSpec.Default, v)));
            b.RegisterInt("skirmish.map.trees", () => _draft?.Procedural.TreesPercent ?? 100, v => Edit(() => _draft.Procedural.TreesPercent = v));
            b.RegisterInt("skirmish.map.wild", () => _draft?.Procedural.WildPercent ?? 100, v => Edit(() => _draft.Procedural.WildPercent = v));
            RegisterGenerator(b);
            b.RegisterText("skirmish.map.seed", () => _draft == null ? string.Empty : _draft.Procedural.Seed.ToString(CultureInfo.InvariantCulture), SetSeed);
            b.RegisterText("skirmish.issues", IssuesText);

            for (int seat = 1; seat <= SkirmishSetup.MaxSeats; seat++)
            {
                int s = seat;
                string p = "skirmish.seat." + s + ".";
                b.RegisterChoice(p + "control", () => Controls[(int)(_draft?.Seat(s).Control ?? SeatControl.Closed)],
                    v => Edit(() => _draft.Seat(s).Control = (SeatControl)Index(Controls, v)), () => Controls);
                b.RegisterChoice(p + "site", () => ((_draft?.Seat(s).Site ?? 0) + 1).ToString(CultureInfo.InvariantCulture),
                    v => Edit(() => _draft.TakeSite(s, int.Parse(v, CultureInfo.InvariantCulture) - 1)), SiteOptions);
                b.RegisterChoice(p + "colour", () => _draft?.Seat(s).Look?.ColourId ?? "default",
                    v => Edit(() => SetLook(s, v == "default" ? null : v, Look(s)?.ShamanDesign, Look(s)?.BuildingStyle)), () => _colours);
                b.RegisterChoice(p + "shaman", () => Design(Look(s)?.ShamanDesign),
                    v => Edit(() => SetLook(s, Look(s)?.ColourId, DesignOf(v), Look(s)?.BuildingStyle)), () => Designs);
                b.RegisterChoice(p + "style", () => Design(Look(s)?.BuildingStyle),
                    v => Edit(() => SetLook(s, Look(s)?.ColourId, Look(s)?.ShamanDesign, DesignOf(v))), () => Designs);
                b.RegisterChoice(p + "team", () => (_draft?.Seat(s).Team ?? 0).ToString(CultureInfo.InvariantCulture),
                    v => Edit(() => _draft.Seat(s).Team = int.Parse(v, CultureInfo.InvariantCulture)), () => Teams);
                b.RegisterChoice(p + "character", () => _draft?.Seat(s).AiCharacter ?? "drawn",
                    v => Edit(() => _draft.Seat(s).AiCharacter = v == "drawn" ? null : v), () => _characters);
                b.RegisterChoice(p + "skill", () => _draft?.Seat(s).AiSkill ?? SkirmishSeat.DefaultSkill,
                    v => Edit(() => _draft.Seat(s).AiSkill = v), () => _skills);
                b.RegisterInt(p + "income", () => _draft?.Seat(s).IncomePercent ?? 100, v => Edit(() => _draft.Seat(s).IncomePercent = v));
                b.RegisterChoice(p + "advantage", () => (_draft?.Seat(s).TerrainAdvantage ?? 0).ToString(CultureInfo.InvariantCulture),
                    v => Edit(() => _draft.Seat(s).TerrainAdvantage = int.Parse(v, CultureInfo.InvariantCulture)), () => Advantages);
                b.RegisterSwatch(p + "colour", v => ColourRgb(s, v));
                b.RegisterImage(p + "shaman", v => Portrait(s, v));
                b.RegisterTag(p + "colour", v => Holder(s, other => ColourOf(other, Look(other)?.ColourId ?? "default") == ColourOf(s, v)));
                b.RegisterTag(p + "shaman", v => Holder(s, other => ShamanOf(other, Design(Look(other)?.ShamanDesign)) == ShamanOf(s, v)));
                b.RegisterTag(p + "site", v => Holder(s, other => ((_draft.Seat(other).Site + 1).ToString(CultureInfo.InvariantCulture)) == v));
            }

            RegisterSeatSettings(b, a);
            RegisterHeadEditor(b, a);
            RegisterPossessions(b, a);
            RegisterPresets(b, a);
            b.RegisterText("skirmish.overrides", OverridesText);
            b.RegisterInt("skirmish.mana", () => _draft?.StartMana ?? 30_000, v => Edit(() => _draft.StartMana = v));
            b.RegisterChoice("skirmish.lives", () => _draft?.ShamanLives?.ToString(CultureInfo.InvariantCulture) ?? "infinite",
                v => Edit(() => _draft.ShamanLives = NumberOrNull(v)), () => Lives);
            b.RegisterChoice("skirmish.maxPopulation", () => _draft?.MaxPopulation?.ToString(CultureInfo.InvariantCulture) ?? "none",
                v => Edit(() => _draft.MaxPopulation = NumberOrNull(v)), () => Populations);
            b.RegisterChoice("skirmish.maxBuildings", () => _draft?.MaxBuildings?.ToString(CultureInfo.InvariantCulture) ?? "none",
                v => Edit(() => _draft.MaxBuildings = NumberOrNull(v)), () => BuildingCaps);
            b.RegisterChoice("skirmish.speed", () => SpeedChoice(_draft?.SpeedPercent ?? 100), v => Edit(() => _draft.SpeedPercent = SpeedPercentOf(v)),
                () => Speeds);
            b.RegisterChoice("skirmish.special", () => Specials[(int)(_draft?.Special ?? SpecialSpellChoice.None)],
                v => Edit(() => _draft.Special = (SpecialSpellChoice)Index(Specials, v)), () => Specials);
            b.RegisterBool("skirmish.fog", () => HasRule(LevelRules.Exploration), v => Edit(() => SetRule(LevelRules.Exploration, v)));
            b.RegisterBool("skirmish.lineOfSight", () => HasRule(LevelRules.LineOfSight), v => Edit(() => SetRule(LevelRules.LineOfSight, v)));
            b.RegisterBool("skirmish.noReincarnationDelay", () => HasRule(LevelRules.NoReincarnationDelay),
                v => Edit(() => SetRule(LevelRules.NoReincarnationDelay, v)));
            b.RegisterBool("skirmish.armageddonRandomArmies", () => HasRule(LevelRules.ArmageddonRandomArmies),
                v => Edit(() => SetRule(LevelRules.ArmageddonRandomArmies, v)));
            b.RegisterBool("skirmish.alliancesFixed", () => _draft != null && _draft.AlliancesFixed, v => Edit(() => _draft.AlliancesFixed = v));
            RegisterGargoyle(b, a);
        }

        /// <summary>Registers a spell or building toggle (the screen lists the shipped ids; mods add theirs in screens.json).</summary>
        private void RegisterIds(GameDefinitions definitions)
        {
            SettingBinding b = _host.Binding;
            foreach (SpellDefinition spell in definitions.Spells)
            {
                string id = spell.Id;
                if (SkirmishLevelBuilder.IsSpecial(id))
                {
                    continue; // the special option picks one of these; they are not in the standard arsenal
                }

                if (_spellIds.Add(id))
                {
                    _spellOrder.Add(id);
                    _spellIcons.Add(string.IsNullOrEmpty(spell.Icon) ? id : spell.Icon);
                    b.RegisterBool("skirmish.spell." + id, () => Contains(_draft?.Spells, id), v => Edit(() => _draft.SetSpell(id, v)));
                    b.RegisterBool("skirmish.charge." + id, () => Contains(_draft?.Charging, id), v => Edit(() => _draft.SetCharging(id, v)));
                    b.RegisterBool("skirmish.edit.spell." + id, () => SeatHas(_editSeat, id, true), v => Edit(() => SetSeatHas(_editSeat, id, true, v)));
                }
            }

            foreach (BuildingDefinition building in definitions.Buildings)
            {
                string id = building.Id;
                if (!building.Has(BuildingRoles.LevelOnly) && _buildingIds.Add(id))
                {
                    if (Array.IndexOf(Populous.UI.Buildings.BuildingBarOrder.Ids, id) >= 0)
                    {
                        _buildingOrder.Add(id); // the grid shows the bar's buildings (a hut's upgrades go with the hut)
                    }

                    b.RegisterBool("skirmish.building." + id, () => Contains(_draft?.Buildings, id), v => Edit(() => _draft.SetBuilding(id, v)));
                    b.RegisterBool("skirmish.edit.building." + id, () => SeatHas(_editSeat, id, false), v => Edit(() => SetSeatHas(_editSeat, id, false, v)));
                }
            }
        }

        // The generator's other values (plan F19.6, the mock-up's procedural pane and its "Advanced" part).
        private void RegisterGenerator(SettingBinding b)
        {
            ProceduralMapSpec.Builder G() => _draft.Procedural;
            b.RegisterChoice("skirmish.map.world", () => _draft == null ? "auto" : WorldName(G().World), v => Edit(() => G().World = WorldOf(v)), () => _worlds);
            b.RegisterChoice("skirmish.map.symmetry", () => Symmetries[(int)(_draft?.Procedural.Symmetry ?? MapSymmetry.Auto)],
                v => Edit(() => G().Symmetry = (MapSymmetry)Index(Symmetries, v)), () => Symmetries);
            b.RegisterChoice("skirmish.map.land", () => _draft == null || G().LandPercent == 0 ? "type" : G().LandPercent.ToString(CultureInfo.InvariantCulture),
                v => Edit(() => G().LandPercent = NumberOrNull(v) ?? 0), () => Lands);
            b.RegisterInt("skirmish.map.relief", () => _draft?.Procedural.Relief ?? 45, v => Edit(() => G().Relief = v));
            b.RegisterInt("skirmish.map.coast", () => _draft?.Procedural.CoastIrregularity ?? 55, v => Edit(() => G().CoastIrregularity = v));
            b.RegisterInt("skirmish.map.roughness", () => _draft?.Procedural.Roughness ?? 45, v => Edit(() => G().Roughness = v));
            b.RegisterInt("skirmish.map.mountains", () => _draft?.Procedural.Mountains ?? 30, v => Edit(() => G().Mountains = v));
            b.RegisterInt("skirmish.map.terraces", () => _draft?.Procedural.Terraces ?? 0, v => Edit(() => G().Terraces = v));
            b.RegisterChoice("skirmish.map.slopes", () => _draft?.Procedural.Slopes is SlopeProfile sl ? Slopes[(int)sl + 1] : "type",
                v => Edit(() => G().Slopes = v == "type" ? (SlopeProfile?)null : (SlopeProfile)(Index(Slopes, v) - 1)), () => Slopes);
            b.RegisterInt("skirmish.map.startRadius", () => _draft?.Procedural.StartRadius ?? 7, v => Edit(() => G().StartRadius = v));
            b.RegisterInt("skirmish.map.clumping", () => _draft?.Procedural.Clumping ?? 60, v => Edit(() => G().Clumping = v));
            b.RegisterChoice("skirmish.map.headPlacement", () => Placements[(int)Heads().Placement],
                v => Edit(() => G().Heads = WithHeads(Heads(), placement: (HeadPlacement)Index(Placements, v))), () => Placements);
            foreach (SpellTier tier in new[] { SpellTier.Low, SpellTier.Mid, SpellTier.High })
            {
                SpellTier t = tier;
                b.RegisterBool("skirmish.map.tier." + t.ToString().ToLowerInvariant(), () => Has(Heads().Tiers, t),
                    v => Edit(() => G().Heads = WithHeads(Heads(), tiers: Toggle(Heads().Tiers, t, v))));
            }

            foreach (string special in HeadSpecials)
            {
                string id = special;
                b.RegisterBool("skirmish.map.headSpecial." + id, () => Has(Heads().Specials, id),
                    v => Edit(() => G().Heads = WithHeads(Heads(), specials: Toggle(Heads().Specials, id, v))));
            }

            b.RegisterChoice("skirmish.map.advantage", AdvantagePreset, v => Edit(() => SetAdvantagePreset(v)), () => AdvantagePresets);
            b.RegisterInt("skirmish.map.inequality", () => _draft?.Procedural.RandomInequality ?? 0, v => Edit(() => G().RandomInequality = v));
            b.RegisterBool("skirmish.map.surprise", () => _draft != null && G().SurpriseInequality, v => Edit(() => G().SurpriseInequality = v));
        }

        private StoneHeadSpec Heads() => _draft?.Procedural.Heads ?? StoneHeadSpec.Default;

        private static StoneHeadSpec WithHeads(StoneHeadSpec spec, IReadOnlyList<SpellTier> tiers = null, IReadOnlyList<string> specials = null,
            HeadPlacement? placement = null) =>
            spec.With(tiers, specials, null, placement);

        private static List<T> Toggle<T>(IReadOnlyList<T> list, T item, bool on)
        {
            var copy = new List<T>(list);
            copy.Remove(item);
            if (on)
            {
                copy.Add(item);
            }

            return copy;
        }

        private static bool Has<T>(IReadOnlyList<T> list, T item)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (EqualityComparer<T>.Default.Equals(list[i], item))
                {
                    return true;
                }
            }

            return false;
        }

        private static string WorldName(WorldChoice w) => w.Kind == WorldChoiceKind.Fixed ? w.WorldId : w.Kind == WorldChoiceKind.Any ? "any" : "auto";

        private static WorldChoice WorldOf(string v) => v == "any" ? WorldChoice.Any : v == "auto" || string.IsNullOrEmpty(v) ? WorldChoice.Auto : WorldChoice.Fixed(v);

        // The seats' terrain advantage as a preset (the mock-up's "Terrain advantage"): even, one strong, one weak, a ladder, else custom.
        private string AdvantagePreset()
        {
            if (_draft == null)
            {
                return "even";
            }

            foreach (string preset in AdvantagePresets)
            {
                if (preset != "custom" && Matches(preset))
                {
                    return preset;
                }
            }

            return "custom";
        }

        private bool Matches(string preset)
        {
            for (int seat = 1; seat <= _draft.Sites; seat++)
            {
                if (_draft.Seat(seat).TerrainAdvantage != AdvantageOf(preset, seat, _draft.Sites))
                {
                    return false;
                }
            }

            return true;
        }

        private void SetAdvantagePreset(string preset)
        {
            if (preset == "custom")
            {
                return; // the table's column (or the seat's settings) sets each one
            }

            for (int seat = 1; seat <= _draft.Sites; seat++)
            {
                _draft.Seat(seat).TerrainAdvantage = AdvantageOf(preset, seat, _draft.Sites);
            }
        }

        // A preset's advantage for seat of n: one strong / one weak (seat 1 +2 / −2), a ladder from +2 (seat 1) to −2 (the last).
        private static int AdvantageOf(string preset, int seat, int n)
        {
            switch (preset)
            {
                case "oneStrong":
                    return seat == 1 ? 2 : 0;
                case "oneWeak":
                    return seat == 1 ? -2 : 0;
                case "ladder":
                    return n <= 1 ? 0 : 2 - (int)Math.Round(4.0 * (seat - 1) / (n - 1), MidpointRounding.AwayFromZero);
                default:
                    return 0;
            }
        }

        /// <summary>The folder presets and the last setup live in (tests set it).</summary>
        public string PlayerFolder
        {
            get => _playerFolder ?? Application.persistentDataPath; // read late: not allowed in a MonoBehaviour's field initializer
            set => _playerFolder = value;
        }

        private string _playerFolder;

        // P4: named setups in the player folder: a list (picking one loads it), a name, Save and Delete.
        private void RegisterPresets(SettingBinding b, ActionRegistry a)
        {
            b.RegisterChoice("skirmish.preset", () => _preset ?? "none", v => Edit(() => LoadPreset(v)), () => _presets);
            b.RegisterText("skirmish.presetName", () => _presetName, v =>
            {
                string name = v?.Trim();
                if (string.IsNullOrEmpty(name))
                {
                    return false;
                }

                try
                {
                    _content.PresetPath(PlayerFolder, name);
                }
                catch (ArgumentException)
                {
                    return false; // not a file name
                }

                _presetName = name;
                return true;
            });
            a.Register("skirmish.savePreset", (c, arg) => SavePreset());
            a.Register("skirmish.deletePreset", (c, arg) => DeletePreset());
            a.RegisterCondition("skirmish.presetChosen", arg => _preset != null);
        }

        private void ListPresets()
        {
            _presets.Clear();
            _presets.Add("none");
            try
            {
                _presets.AddRange(_content.ListPresets(PlayerFolder));
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogWarning("[Skirmish] presets unreadable (" + e.Message + ").");
            }

            if (_preset != null && !_presets.Contains(_preset))
            {
                _preset = null;
            }
        }

        private void LoadPreset(string name)
        {
            if (name == "none" || string.IsNullOrEmpty(name))
            {
                _preset = null;
                return;
            }

            SkirmishSetup setup = _content.LoadSetup(_content.PresetPath(PlayerFolder, name), out string error);
            if (setup == null || !(setup.Map.IsProcedural ? _types.Contains(setup.Map.Procedural.TypeId) : _levels.Contains(setup.Map.LevelId)))
            {
                UnityEngine.Debug.LogWarning("[Skirmish] preset " + name + " not loaded (" + (error ?? "its map is not here") + ").");
                return;
            }

            _draft = FromLast(setup);
            _preset = name;
            _presetName = name;
            _selected = Math.Min(_selected, _draft.Sites);
        }

        private void SavePreset()
        {
            if (_draft == null)
            {
                return;
            }

            string name = string.IsNullOrEmpty(_presetName) ? NewPresetName() : _presetName;
            try
            {
                _content.SaveSetup(_draft.Build(), _content.PresetPath(PlayerFolder, name));
                _preset = name;
                _presetName = name;
            }
            catch (Exception e) when (e is ArgumentException || e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogWarning("[Skirmish] preset not saved (" + e.Message + ").");
            }

            ListPresets();
        }

        private void DeletePreset()
        {
            if (_preset == null)
            {
                return;
            }

            try
            {
                System.IO.File.Delete(_content.PresetPath(PlayerFolder, _preset));
            }
            catch (Exception e) when (e is ArgumentException || e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogWarning("[Skirmish] preset not deleted (" + e.Message + ").");
            }

            _preset = null;
            ListPresets();
        }

        private string NewPresetName()
        {
            string prefix = Text("ui.skirmish.presetDefault", "Preset");
            for (int n = 1; ; n++)
            {
                string name = prefix + " " + n.ToString(CultureInfo.InvariantCulture);
                if (!_presets.Contains(name))
                {
                    return name;
                }
            }
        }

        // P9: where the general spells / buildings come from: the level's own, all, the basic set, else custom (edited).
        private string AvailabilityOrigin()
        {
            if (_draft == null)
            {
                return "level";
            }

            foreach (string origin in AvailabilityOrigins)
            {
                if (origin != "custom" && SameAvailability(origin))
                {
                    return origin;
                }
            }

            return "custom";
        }

        private void SetAvailabilityOrigin(string origin)
        {
            if (origin == "level")
            {
                _draft.LevelDefaults();
                return;
            }

            if (origin != "all" && origin != "basic")
            {
                return; // custom: the grids edit it
            }

            foreach (string id in _spellOrder)
            {
                _draft.SetSpell(id, Wanted(origin, id, true));
            }

            foreach (string id in _buildingOrder)
            {
                _draft.SetBuilding(id, Wanted(origin, id, false));
            }
        }

        private bool SameAvailability(string origin)
        {
            if (origin == "level")
            {
                return !_draft.IsProcedural && SameSet(_draft.LevelAvailability.Spells, _draft.Spells, _spellOrder)
                    && SameSet(_draft.LevelAvailability.Buildings, _draft.Buildings, _buildingOrder);
            }

            foreach (string id in _spellOrder)
            {
                if (Contains(_draft.Spells, id) != Wanted(origin, id, true))
                {
                    return false;
                }
            }

            foreach (string id in _buildingOrder)
            {
                if (Contains(_draft.Buildings, id) != Wanted(origin, id, false))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool SameSet(IReadOnlyList<string> a, IReadOnlyCollection<string> b, List<string> ids)
        {
            foreach (string id in ids)
            {
                if (Has(a, id) != Contains(b, id))
                {
                    return false;
                }
            }

            return true;
        }

        // An origin's spell / building: all (but the special spells, which the special selector gives), or the basic set.
        private static bool Wanted(string origin, string id, bool spell)
        {
            if (spell && Array.IndexOf(HeadSpecials, id) >= 0)
            {
                return false;
            }

            return origin == "all" || Array.IndexOf(spell ? BasicSpells : BasicBuildings, id) >= 0;
        }

        /// <summary>The seat the settings dialog edits.</summary>
        public int EditSeat => _editSeat;

        // The per-seat settings dialog (Q12): its bindings read and write seat _editSeat; null values follow the general ones.
        private void RegisterSeatSettings(SettingBinding b, ActionRegistry a)
        {
            a.Register("skirmish.seatSettings", (c, arg) =>
            {
                int seat = Seat(arg);
                if (_draft != null && seat >= 1 && seat <= _draft.Sites)
                {
                    _editSeat = _selected = seat;
                    _host.Open(SeatScreenId);
                }
            });
            a.Register("skirmish.edit.reset", (c, arg) => Edit(() =>
            {
                SkirmishSeat.Builder seat = _draft.Seat(_editSeat);
                seat.StartMana = null;
                seat.Availability = null;
                seat.IncomePercent = 100;
                seat.StartPossessions = null;
                seat.MaxPopulation = null;
                seat.TerrainAdvantage = 0;
            }));
            b.RegisterText("skirmish.edit.title", () => string.Format(CultureInfo.InvariantCulture, Text("ui.skirmish.seatTitle", "Player {0}"), _editSeat));
            b.RegisterChoice("skirmish.edit.mana", () => EditSeatB?.StartMana?.ToString(CultureInfo.InvariantCulture) ?? "general",
                v => EditOfSeat(seat => seat.StartMana = NumberOrNull(v)), () => SeatManas);
            b.RegisterInt("skirmish.edit.income", () => EditSeatB?.IncomePercent ?? 100, v => EditOfSeat(seat => seat.IncomePercent = v));
            b.RegisterChoice("skirmish.edit.advantage", () => (EditSeatB?.TerrainAdvantage ?? 0).ToString(CultureInfo.InvariantCulture),
                v => EditOfSeat(seat => seat.TerrainAdvantage = int.Parse(v, CultureInfo.InvariantCulture)), () => Advantages);
            b.RegisterChoice("skirmish.edit.population", () => EditSeatB?.MaxPopulation?.ToString(CultureInfo.InvariantCulture) ?? "general",
                v => EditOfSeat(seat => seat.MaxPopulation = NumberOrNull(v)), () => SeatPopulations);
            b.RegisterChoice("skirmish.edit.special", () => EditSeatB?.Availability?.Special is SpecialSpellChoice sp ? Specials[(int)sp] : "general",
                v => Edit(() => SetSeatSpecial(_editSeat, v == "general" ? (SpecialSpellChoice?)null : (SpecialSpellChoice)Index(Specials, v))), () => SeatSpecials);
        }

        // An edit of the dialog's seat (none when it is no longer shown).
        private void EditOfSeat(Action<SkirmishSeat.Builder> change) => Edit(() =>
        {
            SkirmishSeat.Builder seat = EditSeatB;
            if (seat != null)
            {
                change(seat);
            }
        });

        private SkirmishSeat.Builder EditSeatB => _draft != null && _editSeat <= _draft.Sites ? _draft.Seat(_editSeat) : null;

        // True when seat can cast (spell) or build id: the general lists with its override.
        private bool SeatHas(int seat, string id, bool spell)
        {
            if (_draft == null || seat > _draft.Sites)
            {
                return false;
            }

            SeatAvailabilityOverride o = _draft.Seat(seat).Availability;
            if (o != null && Contains(spell ? o.AddSpells : o.AddBuildings, id))
            {
                return true;
            }

            return Contains(spell ? _draft.Spells : _draft.Buildings, id) && (o == null || !Contains(spell ? o.RemoveSpells : o.RemoveBuildings, id));
        }

        // Seat's own change: on/off against the general lists (the same as general: no change).
        private void SetSeatHas(int seat, string id, bool spell, bool on)
        {
            SkirmishSeat.Builder b = _draft.Seat(seat);
            SeatAvailabilityOverride o = b.Availability;
            var add = new List<string>(spell ? (IEnumerable<string>)(o?.AddSpells ?? Array.Empty<string>()) : o?.AddBuildings ?? Array.Empty<string>());
            var remove = new List<string>(spell ? (IEnumerable<string>)(o?.RemoveSpells ?? Array.Empty<string>()) : o?.RemoveBuildings ?? Array.Empty<string>());
            add.Remove(id);
            remove.Remove(id);
            bool general = Contains(spell ? _draft.Spells : _draft.Buildings, id);
            if (on && !general)
            {
                add.Add(id);
            }
            else if (!on && general)
            {
                remove.Add(id);
            }

            b.Availability = Override(spell ? add : o?.AddSpells, spell ? remove : o?.RemoveSpells,
                spell ? o?.AddBuildings : add, spell ? o?.RemoveBuildings : remove, o?.Special);
        }

        private void SetSeatSpecial(int seat, SpecialSpellChoice? special)
        {
            SkirmishSeat.Builder b = _draft.Seat(seat);
            SeatAvailabilityOverride o = b.Availability;
            b.Availability = Override(o?.AddSpells, o?.RemoveSpells, o?.AddBuildings, o?.RemoveBuildings, special);
        }

        private static SeatAvailabilityOverride Override(IReadOnlyList<string> addSpells, IReadOnlyList<string> removeSpells,
            IReadOnlyList<string> addBuildings, IReadOnlyList<string> removeBuildings, SpecialSpellChoice? special)
        {
            var o = new SeatAvailabilityOverride(addSpells, removeSpells, addBuildings, removeBuildings, special);
            return o.IsEmpty ? null : o;
        }

        // The availability tab's "changes per player" line: each open seat's own spells, buildings and special.
        private string OverridesText()
        {
            if (_draft == null)
            {
                return string.Empty;
            }

            bool any = false;
            for (int seat = 1; seat <= _draft.Sites && !any; seat++)
            {
                any = _draft.Seat(seat).Availability != null && _draft.Seat(seat).Control != SeatControl.Closed;
            }

            if (!any)
            {
                return Text("ui.skirmish.overridesNone", "None.");
            }

            var text = new StringBuilder();
            for (int seat = 1; seat <= _draft.Sites; seat++)
            {
                SeatAvailabilityOverride o = _draft.Seat(seat).Availability;
                if (o == null || _draft.Seat(seat).Control == SeatControl.Closed)
                {
                    continue;
                }

                var parts = new List<string>();
                foreach (string id in o.AddSpells)
                {
                    parts.Add("+" + Text("ui.skirmish.spell." + id, id));
                }

                foreach (string id in o.RemoveSpells)
                {
                    parts.Add("-" + Text("ui.skirmish.spell." + id, id));
                }

                foreach (string id in o.AddBuildings)
                {
                    parts.Add("+" + Text("ui.skirmish.building." + id, id));
                }

                foreach (string id in o.RemoveBuildings)
                {
                    parts.Add("-" + Text("ui.skirmish.building." + id, id));
                }

                if (o.Special.HasValue)
                {
                    parts.Add(Text("ui.skirmish.special", "Special") + ": " + Text("ui.skirmish.special." + Specials[(int)o.Special.Value], Specials[(int)o.Special.Value]));
                }

                text.Append(text.Length > 0 ? "\n" : string.Empty)
                    .Append(string.Format(CultureInfo.InvariantCulture, Text("ui.skirmish.seatTitle", "Player {0}"), seat)).Append(": ")
                    .Append(string.Join(", ", parts));
            }

            return text.Length > 0 ? text.ToString() : Text("ui.skirmish.overridesNone", "None.");
        }

        private SkirmishDraft _playerDraft; // the player's draft while "Watch a match" edits a copy

        private void Open()
        {
            if (!LoadLists())
            {
                return;
            }

            if (_playerDraft != null)
            {
                _draft = _playerDraft; // back from watching: the player's own draft
                _playerDraft = null;
                _edits++;
            }

            if (_draft == null)
            {
                SkirmishSetup last = _content.LoadSetup(_content.LastPath(PlayerFolder), out string error);
                if (error != null)
                {
                    UnityEngine.Debug.LogWarning("[Skirmish] last setup unreadable (" + error + "): defaults.");
                }

                _edits++;
                _draft = last != null && (last.Map.IsProcedural ? _types.Contains(last.Map.Procedural.TypeId) : _levels.Contains(last.Map.LevelId)) ? FromLast(last) : NewDraft(_levels[0]);
                if (_draft.Procedural.Seed == 0)
                {
                    _draft.Procedural.Seed = NewSeed();
                }
            }

            ListPresets();
            Revalidate();
            _host.Open(ScreenId);
        }

        // The main menu's "Watch a match" (plan F19.7 §3.11): the skirmish screen on a copy of the draft with every human seat
        // given to the computer, so Start makes a match with no human seat, which is watched. The player's own draft (and last
        // setup) is untouched: "Skirmish" opens it again.
        private void Observe()
        {
            Open();
            if (_draft == null || _host == null || !_host.Stack.IsOpen(ScreenId))
            {
                return;
            }

            SkirmishDraft copy;
            try
            {
                copy = FromLast(_draft.Build());
            }
            catch (ArgumentException)
            {
                return; // a draft that does not build: shown as it is, with its error
            }

            _playerDraft = _draft;
            _draft = copy;
            Edit(() =>
            {
                for (int seat = 1; seat <= _draft.Sites; seat++)
                {
                    if (_draft.Seat(seat).Control == SeatControl.Human)
                    {
                        _draft.Seat(seat).Control = SeatControl.Computer;
                    }
                }
            });
        }

        private bool LoadLists()
        {
            if (_levels.Count > 0)
            {
                return true;
            }

            ResetLists();
            try
            {
                foreach (string id in _content.ListLevels())
                {
                    if (id.StartsWith("multiplayer-", StringComparison.Ordinal))
                    {
                        _levels.Add(id); // Q9: the shipped multiplayer levels (a mod adds its own with this prefix)
                        _levelNames[id] = StoredName(id);
                    }
                }

                MapTypeCatalog types = _content.ReadMapTypes();
                for (int i = 0; i < types.Types.Count; i++)
                {
                    _types.Add(types.Types[i].Id);
                    ProceduralMapGenerator.Controls(types.Types[i], out bool land, out bool ownMountains);
                    _typeControls[types.Types[i].Id] = (land, ownMountains);
                    if (types.Types[i].Family != MapTypeFamily.Terrain)
                    {
                        _tribesReshape.Add(types.Types[i].Id);
                    }
                }

                LoadPresets();
                GameDefinitions definitions = _content.ReadDefinitions();
                RegisterIds(definitions);
                _definitions = definitions;
                _headSpells.Clear();
                _headSpells.AddRange(HeadSpell.Pool(definitions.Spells));
                Populous.Data.Appearance.TribeColours colours = _content.ReadTribeColours();
                _tribeColours = colours;
                for (int i = 0; i < colours.Count; i++)
                {
                    _colours.Add(colours[i].Id);
                }

                IReadOnlyList<string> worlds = _content.WorldIds();
                for (int i = 0; i < worlds.Count; i++)
                {
                    if (worlds[i] != null && !_worlds.Contains(worlds[i]))
                    {
                        _worlds.Add(worlds[i]);
                    }
                }

                _defaults = TribeLookResolver.Defaults(_content.ReadTribesAppearance(), colours);
                Populous.Data.AI.AiCharacterCatalog characters = _content.ReadAiCharacters();
                for (int i = 0; i < characters.SkirmishCount; i++)
                {
                    _characters.Add(characters.SkirmishAt(i).Id);
                }

                Populous.Data.AI.AiSkillCatalog skills = _content.ReadAiDifficulty();
                for (int i = 0; i < skills.PresetCount; i++)
                {
                    _skills.Add(skills.PresetAt(i).Id);
                }
            }
            catch (Exception e) when (e is System.IO.IOException || e is Populous.Data.Content.ContentFormatException)
            {
                UnityEngine.Debug.LogWarning("[Skirmish] content missing (" + e.Message + "): run Populous > Bake content.");
                ResetLists();
                return false;
            }

            return _levels.Count > 0;
        }

        // Back to the built-in first entries, so a failed or empty load does not leave duplicates for the next Open.
        // What the draft's map type does with the land % and mountain controls (both acting when unknown or not procedural).
        private (bool Land, bool OwnMountains) TypeControls() =>
            _draft != null && _draft.IsProcedural && _typeControls.TryGetValue(_draft.Procedural.TypeId, out var controls) ? controls : (true, true);

        private void ResetLists()
        {
            _levels.Clear();
            _levelNames.Clear();
            _levelSites.Clear();
            _filteredFor = null; // a reload refilters
            _levelRows?.Changed();
            _types.Clear();
            _typeControls.Clear();
            _tribesReshape.Clear();
            _colours.Clear();
            _colours.Add("default");
            _characters.Clear();
            _characters.Add("drawn");
            _skills.Clear();
            _worlds.RemoveRange(2, _worlds.Count - 2);
        }

        private SkirmishDraft NewDraft(string levelId)
        {
            LevelDefinition level = _content.ReadLevel(levelId);
            var draft = new SkirmishDraft(levelId, level.Tribes.Count, level.Availability) { StartMana = 30_000 };
            draft.Procedural.TypeId = _types.Count > 0 ? _types[0] : "pangea";
            return draft;
        }

        private SkirmishDraft FromLast(SkirmishSetup last)
        {
            LevelAvailability defaults = last.Map.IsProcedural ? LevelAvailability.Empty : _content.ReadLevel(last.Map.LevelId).Availability;
            return SkirmishDraft.From(last, defaults);
        }

        private void Start()
        {
            Revalidate();
            if (_buildError != null || SkirmishSetup.HasErrors(_issues))
            {
                return;
            }

            _content.Start(_draft.Build(), _playerDraft == null);
        }

        private void SetKind(string kind)
        {
            if (kind == "procedural")
            {
                _draft.SetProcedural(Math.Max(SkirmishSetup.MinSeats, _draft.Sites));
            }
            else
            {
                SetLevel(_draft.LevelId != null && _levels.Contains(_draft.LevelId) ? _draft.LevelId : _levels[0]);
            }
        }

        private void SetLevel(string levelId)
        {
            if (!_levels.Contains(levelId))
            {
                throw new ArgumentException("no multiplayer level \"" + levelId + "\"", nameof(levelId));
            }

            LevelDefinition level = _content.ReadLevel(levelId);
            _levelSites[levelId] = level.Tribes.Count;
            _draft.SetLevel(levelId, level.Tribes.Count, level.Availability);
            _levelRows?.Changed();
        }

        // The open seats' sites drawn again (each a different site).
        private void RandomSites()
        {
            var sites = new List<int>();
            for (int i = 0; i < _draft.Sites; i++)
            {
                sites.Add(i);
            }

            for (int i = sites.Count - 1; i > 0; i--)
            {
                int j = _random.Next(i + 1);
                (sites[i], sites[j]) = (sites[j], sites[i]);
            }

            for (int seat = 1; seat <= _draft.Sites; seat++)
            {
                _draft.Seat(seat).Site = sites[seat - 1];
            }
        }

        // Each seat a different colour and shaman, drawn.
        private void RandomLooks()
        {
            var colours = new List<string>();
            for (int i = 1; i < _colours.Count; i++)
            {
                colours.Add(_colours[i]); // [0] is "default"
            }

            var designs = new List<int>();
            for (int d = 1; d <= TribeLook.ShamanDesigns; d++)
            {
                designs.Add(d);
            }

            Shuffle(colours);
            Shuffle(designs);
            for (int seat = 1; seat <= _draft.Sites; seat++)
            {
                string colour = seat - 1 < colours.Count ? colours[seat - 1] : null;
                int? shaman = seat - 1 < designs.Count ? designs[seat - 1] : (int?)null;
                SetLook(seat, colour, shaman, Look(seat)?.BuildingStyle);
            }
        }

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        // "seat.value": true unless another open seat already has that colour (or shaman) — the pickers grey it.
        private bool LookFree(string arg, bool colour)
        {
            if (_draft == null || arg == null)
            {
                return true;
            }

            int dot = arg.IndexOf('.');
            int seat = dot > 0 ? Seat(arg.Substring(0, dot)) : 0;
            if (seat < 1 || seat > _draft.Sites)
            {
                return true;
            }

            string value = arg.Substring(dot + 1);
            string wanted = colour ? ColourOf(seat, value) : ShamanOf(seat, value);
            for (int other = 1; other <= _draft.Sites; other++)
            {
                if (other == seat || _draft.Seat(other).Control == SeatControl.Closed)
                {
                    continue;
                }

                string has = colour ? ColourOf(other, _draft.Seat(other).Look?.ColourId ?? "default") : ShamanOf(other, Design(Look(other)?.ShamanDesign));
                if (has == wanted)
                {
                    return false;
                }
            }

            return true;
        }

        // The shaman picker's picture of design choice value for seat: the design's portrait, its tribe pixels in the seat's colour.
        private MenuImage? Portrait(int seat, string value)
        {
            string design = ShamanOf(seat, value);
            return design == null ? (MenuImage?)null
                : new MenuImage("shaman-portrait-" + design, "shaman-portrait-" + design + "-tint", SeatRgb(seat));
        }

        // The other open seat that holds what holds says (its number on its colour), or null: a picker shows who has a taken option.
        private MenuTag? Holder(int seat, Func<int, bool> holds)
        {
            if (_draft == null || seat > _draft.Sites)
            {
                return null;
            }

            for (int other = 1; other <= _draft.Sites; other++)
            {
                if (other != seat && _draft.Seat(other).Control != SeatControl.Closed && holds(other))
                {
                    return new MenuTag(other.ToString(CultureInfo.InvariantCulture), SeatRgb(other));
                }
            }

            return null;
        }

        // A colour choice of seat's as a colour id ("default": the seat's default colour).
        private string ColourOf(int seat, string value) =>
            value == "default" || value == null ? _defaults.Get(Populous.Core.Identity.TribeId.FromIndex(seat - 1)).ColourId : value;

        private string ShamanOf(int seat, string value) =>
            value == "default" || value == null
                ? _defaults.Get(Populous.Core.Identity.TribeId.FromIndex(seat - 1)).ShamanDesign.ToString(CultureInfo.InvariantCulture)
                : value;

        private uint? ColourRgb(int seat, string value)
        {
            string id = ColourOf(seat, value);
            return id != null && _tribeColours != null && _tribeColours.TryGet(id, out Populous.Data.Appearance.TribeColourDefinition c) ? c.UiRgb : (uint?)null;
        }

        private uint SeatRgb(int seat) => ColourRgb(seat, _draft?.Seat(seat).Look?.ColourId ?? "default") ?? 0x8a7048u;

        private string InfoText()
        {
            if (_draft == null)
            {
                return string.Empty;
            }

            string name = _draft.IsProcedural ? Text("ui.skirmish.type." + _draft.Procedural.TypeId, _draft.Procedural.TypeId) : LevelName(_draft.LevelId);
            string sites = string.Format(CultureInfo.InvariantCulture, Text("ui.skirmish.info.sites", "{0} sites"), _draft.Sites);
            string world = _preview?.Level?.World;
            string info = name + "  ·  " + sites + (world != null ? "  ·  " + Text("ui.skirmish.world." + world, world) : string.Empty);
            if (_draft.IsProcedural && _preview != null && _preview.ShapeChanged)
            {
                info += "\n" + Text("ui.skirmish.mapChanged", "The map had to change to stay playable.");
            }

            if (_draft.IsProcedural && _tribesReshape.Contains(_draft.Procedural.TypeId))
            {
                info += "\n" + Text("ui.skirmish.tribesReshape", "On this map type, the number of tribes redraws the map.");
            }

            return info;
        }

        private string Text(string key, string fallback) => _host != null && _host.Look.Has(key) ? _host.Look.Get(key) : fallback;

        // The name the level's own data holds (its header's, for an original map); the id when it has none.
        private string LevelName(string id)
        {
            if (id == null)
            {
                return string.Empty;
            }

            return _levelNames.TryGetValue(id, out string name) ? name : id.Replace('-', ' ').ToUpperInvariant();
        }

        private string StoredName(string id)
        {
            try
            {
                string name = _content.ReadLevel(id).Name;
                if (!string.IsNullOrWhiteSpace(name))
                {
                    return name.Trim();
                }
            }
            catch (Exception e) when (e is System.IO.IOException || e is Populous.Data.Content.ContentFormatException || e is ArgumentException)
            {
                UnityEngine.Debug.LogWarning("[Skirmish] " + id + ": " + e.Message);
            }

            return id.Replace('-', ' ').ToUpperInvariant();
        }

        // The levels the players filter lets through ("any": all; a number: maps with that many start sites).
        private List<string> Filtered()
        {
            if (_playersFilter == "any")
            {
                return _levels;
            }

            if (_filteredFor != _playersFilter || _filteredCount != _levels.Count)
            {
                // Rebuilt when the filter or the list changes, not on each row read.
                _filteredFor = _playersFilter;
                _filteredCount = _levels.Count;
                _filtered.Clear();
                int wanted = int.Parse(_playersFilter, CultureInfo.InvariantCulture);
                foreach (string id in _levels)
                {
                    if (SitesOf(id) == wanted)
                    {
                        _filtered.Add(id);
                    }
                }
            }

            return _filtered;
        }

        private readonly List<string> _filtered = new List<string>();
        private string _filteredFor;
        private int _filteredCount = -1;

        private int SitesOf(string id)
        {
            if (!_levelSites.TryGetValue(id, out int n))
            {
                try
                {
                    n = _content.ReadLevel(id).Tribes.Count;
                }
                catch (Exception e) when (e is System.IO.IOException || e is Populous.Data.Content.ContentFormatException)
                {
                    n = 0;
                }

                _levelSites[id] = n;
            }

            return n;
        }

        private int LevelCount() => Filtered().Count;

        private string LevelCell(int row, string column)
        {
            List<string> levels = Filtered();
            if (row < 0 || row >= levels.Count)
            {
                return null;
            }

            string id = levels[row];
            switch (column)
            {
                case "id":
                    return id;
                case "sites":
                    return _levelSites.TryGetValue(id, out int n) ? n.ToString(CultureInfo.InvariantCulture) : string.Empty;
                default:
                    return (_draft != null && !_draft.IsProcedural && _draft.LevelId == id ? "> " : string.Empty) + LevelName(id);
            }
        }

        private string SpellCell(int row, string column) =>
            column == "id" ? _spellOrder[row] : column == "icon" ? _spellIcons[row] : column == "name" ? "ui.skirmish.spell." + _spellOrder[row] : null;

        private string BuildingCell(int row, string column) =>
            column == "id" || column == "icon" ? _buildingOrder[row] : column == "name" ? "ui.skirmish.building." + _buildingOrder[row] : null;

        /// <summary>Rows from delegates; <see cref="Changed"/> bumps the version.</summary>
        private sealed class Rows : IMenuRows
        {
            private readonly Func<int> _count;
            private readonly Func<int, string, string> _cell;

            public Rows(Func<int> count, Func<int, string, string> cell)
            {
                _count = count;
                _cell = cell;
            }

            public int Count => _count();

            public int Version { get; private set; }

            public string Cell(int row, string column) => _cell(row, column);

            public void Changed() => Version++;
        }

        private void SetLook(int seat, string colour, int? shaman, int? style)
        {
            var look = new TribeLookOverride(colour, shaman, style);
            _draft.Seat(seat).Look = look.IsEmpty ? null : look;
        }

        private TribeLookOverride Look(int seat) => _draft?.Seat(seat).Look;

        // The palette's colour ids in order ([0] of the picker list is "default").
        private List<string> PaletteColours()
        {
            var colours = new List<string>(_colours.Count);
            for (int i = 1; i < _colours.Count; i++)
            {
                colours.Add(_colours[i]);
            }

            return colours;
        }

        private IReadOnlyList<string> SiteOptions()
        {
            int n = _draft?.Sites ?? 2;
            var sites = new string[n];
            for (int i = 0; i < n; i++)
            {
                sites[i] = (i + 1).ToString(CultureInfo.InvariantCulture);
            }

            return sites;
        }

        // Every change goes through here: it re-checks the setup, so the issues line and Start follow at once.
        private void Edit(Action change)
        {
            if (_draft == null)
            {
                return;
            }

            _edits++; // the preview looks again
            string shown = _draft.IsProcedural ? null : _draft.LevelId;
            var open = new List<int>(_draft.Sites);
            for (int seat = 1; seat <= _draft.Sites; seat++)
            {
                if (_draft.Seat(seat).Control != SeatControl.Closed)
                {
                    open.Add(seat);
                }
            }

            try
            {
                change();
            }
            catch (Exception e) when (e is ArgumentException || e is System.IO.IOException || e is FormatException)
            {
                UnityEngine.Debug.LogWarning("[Skirmish] " + e.Message);
            }

            // A seat added or opened takes a colour and shaman no other open seat shows (the next free ones in order).
            if (_draft != null)
            {
                SeatLookClashes.Resolve(_draft, _defaults, PaletteColours(), open);
            }

            if (_draft == null || (_draft.IsProcedural ? null : _draft.LevelId) != shown)
            {
                _levelRows?.Changed(); // the list marks the chosen level
            }

            Revalidate();
        }

        private void Revalidate()
        {
            _buildError = null;
            try
            {
                var looks = new TribeLook[SkirmishSetup.MaxSeats];
                for (int i = 0; i < looks.Length; i++)
                {
                    looks[i] = _defaults.Get(Populous.Core.Identity.TribeId.FromIndex(i));
                }

                _issues = _draft.Build().Validate(looks, _draft.Sites, _spellIds.Contains, _buildingIds.Contains);
            }
            catch (ArgumentException e)
            {
                _buildError = e.Message;
                _issues = Array.Empty<SkirmishIssue>();
            }
        }

        private string IssuesText()
        {
            if (_buildError != null)
            {
                return _buildError;
            }

            var text = new StringBuilder();
            for (int i = 0; i < _issues.Count; i++)
            {
                if (text.Length > 0)
                {
                    text.Append("  ·  ");
                }

                string key = "ui.skirmish.issue." + _issues[i].Kind;
                string line = _host.Look.Has(key) ? _host.Look.Get(key) : _issues[i].Kind.ToString();
                text.Append(_issues[i].Seat > 0 ? line + " (" + _issues[i].Seat + ")" : line);
            }

            AppendFitIssues(text);
            return text.ToString();
        }

        private bool HasRule(LevelRules rule) => _draft != null && (_draft.Rules & rule) != 0;

        private void SetRule(LevelRules rule, bool on) => _draft.Rules = on ? _draft.Rules | rule : _draft.Rules & ~rule;

        private static StoneHeadSpec WithCount(StoneHeadSpec spec, int count) => spec.WithCount(count);

        private static bool Contains(IReadOnlyCollection<string> ids, string id)
        {
            if (ids == null)
            {
                return false;
            }

            foreach (string x in ids)
            {
                if (x == id)
                {
                    return true;
                }
            }

            return false;
        }

        private static int Seat(string arg) => int.TryParse(arg, NumberStyles.None, CultureInfo.InvariantCulture, out int seat) ? seat : 0;

        // The preset's start speed as a choice: "options" or the nearest of ×2 … ×4 (an older 150 % shows as ×2).
        private static string SpeedChoice(int percent)
        {
            int? multiplier = SkirmishSetup.SpeedMultiplierOf(percent);
            if (multiplier == null)
            {
                return "options";
            }

            return (multiplier.Value * 100).ToString(CultureInfo.InvariantCulture);
        }

        private static int SpeedPercentOf(string choice) =>
            int.TryParse(choice, NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent) ? percent : 100;

        private static int? NumberOrNull(string v) =>
            int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : (int?)null;

        private static string Design(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "default";

        private static int? DesignOf(string v) => v == "default" ? (int?)null : int.Parse(v, CultureInfo.InvariantCulture);

        private static string SizeName(MapSize size) => size == MapSize.Small ? "small" : size == MapSize.Large ? "large" : "medium";

        // A typed seed (digits, up to ulong's range); anything else is refused.
        private bool SetSeed(string text)
        {
            if (_draft == null || !ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed))
            {
                return false;
            }

            Edit(() => _draft.Procedural.Seed = seed);
            return true;
        }

        // A full-range seed (the clock's ticks only changed the low digits). UI code: the match is seeded from the result.
        private static ulong NewSeed()
        {
            var bytes = new byte[8];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            return BitConverter.ToUInt64(bytes, 0);
        }

        private static MapSize SizeOf(string v) => v == "small" ? MapSize.Small : v == "large" ? MapSize.Large : MapSize.Medium;

        private static int Index(string[] values, string value)
        {
            int i = Array.IndexOf(values, value);
            return i < 0 ? 0 : i;
        }
    }
}
