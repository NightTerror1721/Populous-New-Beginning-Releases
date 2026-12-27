using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;
using Populous.Data.Generation;
using Populous.Data.Levels;

namespace Populous.Data.Skirmish
{
    /// <summary>
    /// Reads and writes <see cref="SkirmishSetup"/> (<c>populous.skirmish</c> v1, FourCC <c>PSKM</c>; plan F19.5.1): the
    /// last setup and named presets in the player folder (binary), replay headers. Only values that differ from the
    /// defaults are written.
    /// </summary>
    public static class SkirmishSerializer
    {
        /// <summary>Format version.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.skirmish";

        /// <summary>Binary container kind.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PSKM");

        private static readonly string[] RootKeys =
        {
            ContentDocument.FormatKey, ContentDocument.VersionKey, "map", "seats", "availability", "startMana", "rules", "shamanLives",
            "maxPopulation", "maxBuildings", "alliancesFixed", "startTroops", "start", "speed",
            "victoryGargoyle",
        };

        private static readonly string[] GargoyleKeys = { "minutes", "people" };
        private static readonly string[] MapKeys = { "level", "procedural" };
        private static readonly string[] AvailabilityKeys = { "spells", "buildings", "chargingAtStart", "special" };
        private static readonly string[] SeatKeys =
        {
            "seat", "control", "site", "look", "aiCharacter", "aiSkill", "startMana", "availability", "team", "income", "startTroops", "start",
            "maxPopulation", "advantage",
        };

        private static readonly string[] OverrideKeys = { "addSpells", "removeSpells", "addBuildings", "removeBuildings", "special" };
        private static readonly string[] ControlNames = { "closed", "human", "computer" };
        private static readonly string[] SpecialNames = { "none", "bloodlust", "teleport", "armageddon", "drawn" };
        // Before plan F19.6 rev 8 (§9.3): start troops by name → the preset that replaces them (5 braves became small's 6).
        private static readonly string[] TroopNames = { "mapDefault", "shamanAnd5Braves", "shamanAnd10BravesAndHut" };
        private static readonly string[] TroopPresets = { StartPossessions.MapId, "small", "medium" };

        /// <summary>The DOM of <paramref name="setup"/>.</summary>
        public static BJObject ToDom(SkirmishSetup setup)
        {
            if (setup == null)
            {
                throw new ArgumentNullException(nameof(setup));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var map = new BJObject();
            if (setup.Map.IsProcedural)
            {
                map.Add("procedural", ProceduralMapSpecSerializer.ToDom(setup.Map.Procedural));
            }
            else
            {
                map.Add("level", setup.Map.LevelId);
            }

            root.Add("map", map);
            var seats = new BJArray(setup.Seats.Count);
            for (int i = 0; i < setup.Seats.Count; i++)
            {
                seats.Add(SeatToDom(setup.Seats[i]));
            }

            root.Add("seats", seats);
            var availability = new BJObject();
            availability.Add("spells", LevelSerializer.StringsToDom(setup.Availability.Spells));
            availability.Add("buildings", LevelSerializer.StringsToDom(setup.Availability.Buildings));
            availability.Add("chargingAtStart", LevelSerializer.StringsToDom(setup.Availability.ChargingAtStart));
            availability.Add("special", SpecialNames[(int)setup.Availability.Special]);
            root.Add("availability", availability);
            AddOptional(root, "startMana", setup.StartMana);
            var rules = new BJArray();
            for (int i = 0; i < LevelRuleNames.Count; i++)
            {
                if ((setup.Rules & LevelRuleNames.RuleAt(i)) != 0)
                {
                    rules.Add(LevelRuleNames.NameOf(LevelRuleNames.RuleAt(i)));
                }
            }

            root.Add("rules", rules);
            AddOptional(root, "shamanLives", setup.ShamanLives);
            AddOptional(root, "maxPopulation", setup.MaxPopulation);
            AddOptional(root, "maxBuildings", setup.MaxBuildings);
            root.Add("alliancesFixed", setup.AlliancesFixed);
            root.Add("start", StartPresets.PossessionsToDom(setup.StartPossessions));
            root.Add("speed", setup.SpeedPercent);
            if (setup.VictoryGargoyle != null)
            {
                var gargoyle = new BJObject();
                gargoyle.Add("minutes", setup.VictoryGargoyle.Minutes);
                gargoyle.Add("people", setup.VictoryGargoyle.People);
                root.Add("victoryGargoyle", gargoyle);
            }

            return root;
        }

        /// <summary>A setup from its DOM.</summary>
        /// <exception cref="ContentFormatException">A missing, unknown or out-of-range field.</exception>
        public static SkirmishSetup FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJObject mapDom = DomFields.RequiredObject(root, "map", string.Empty);
            DomFields.CheckKeys(mapDom, "map", trust, MapKeys);
            BJObject procedural = DomFields.OptionalObject(mapDom, "procedural", "map");
            SkirmishMapSource map = procedural != null
                ? SkirmishMapSource.FromSpec(ProceduralMapSpecSerializer.FromDom(procedural, "map.procedural", trust))
                : Wrap("map", () => SkirmishMapSource.FromLevel(DomFields.RequiredString(mapDom, "level", "map")));
            BJArray seatsDom = DomFields.RequiredArray(root, "seats", string.Empty);
            var seats = new SkirmishSeat[seatsDom.Count];
            for (int i = 0; i < seats.Length; i++)
            {
                string path = DomFields.Index("seats", i);
                seats[i] = SeatFromDom(DomFields.AsObject(seatsDom[i], path), path, trust);
            }

            BJObject availabilityDom = DomFields.RequiredObject(root, "availability", string.Empty);
            DomFields.CheckKeys(availabilityDom, "availability", trust, AvailabilityKeys);
            string[] spells = LevelSerializer.ReadStrings(availabilityDom, "spells", "availability");
            string[] buildings = LevelSerializer.ReadStrings(availabilityDom, "buildings", "availability");
            string[] charging = availabilityDom.TryGetValue("chargingAtStart", out _)
                ? LevelSerializer.ReadStrings(availabilityDom, "chargingAtStart", "availability")
                : null;
            var special = (SpecialSpellChoice)Name(availabilityDom, "special", "availability", SpecialNames, 0);
            SkirmishAvailability availability = Wrap("availability", () => new SkirmishAvailability(spells, buildings, charging, special));
            var b = new SkirmishSetup.Builder
            {
                Map = map,
                Seats = seats,
                Availability = availability,
                StartMana = OptionalInt(root, "startMana", string.Empty, 0, SkirmishSetup.MaxStartMana),
                Rules = LevelSerializer.ReadRules(root),
                ShamanLives = OptionalInt(root, "shamanLives", string.Empty, 1, LevelTribeRules.MaxShamanLives),
                MaxPopulation = OptionalInt(root, "maxPopulation", string.Empty, 1, int.MaxValue),
                MaxBuildings = OptionalInt(root, "maxBuildings", string.Empty, 1, int.MaxValue),
                AlliancesFixed = DomFields.OptionalBool(root, "alliancesFixed", string.Empty, false),
                StartPossessions = Possessions(root, string.Empty, trust) ?? StartPossessions.Map,
                SpeedPercent = DomFields.OptionalInt(root, "speed", string.Empty, 100),
                VictoryGargoyle = Gargoyle(root, trust),
            };
            return Wrap(string.Empty, b.Build);
        }

        // Optional "victoryGargoyle" {minutes, people} (plan F19.6 §9.4); absent = none (older setups).
        private static VictoryGargoyle Gargoyle(BJObject root, ContentTrust trust)
        {
            BJObject dom = DomFields.OptionalObject(root, "victoryGargoyle", string.Empty);
            if (dom == null)
            {
                return null;
            }

            DomFields.CheckKeys(dom, "victoryGargoyle", trust, GargoyleKeys);
            return new VictoryGargoyle(
                DomFields.OptionalInt(dom, "minutes", "victoryGargoyle", VictoryGargoyle.DefaultMinutes, VictoryGargoyle.MinMinutes,
                    VictoryGargoyle.MaxMinutes),
                DomFields.OptionalInt(dom, "people", "victoryGargoyle", VictoryGargoyle.DefaultPeople, VictoryGargoyle.MinPeople,
                    VictoryGargoyle.MaxPeople));
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(SkirmishSetup setup) => ContentJson.Write(ToDom(setup));

        /// <summary>From JSON.</summary>
        public static SkirmishSetup FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The binary container.</summary>
        public static byte[] ToBinary(SkirmishSetup setup) => ContentContainer.Encode(ToDom(setup), Kind, FormatVersion);

        /// <summary>From the binary container.</summary>
        public static SkirmishSetup FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        private static BJObject SeatToDom(SkirmishSeat seat)
        {
            var dom = new BJObject();
            dom.Add("seat", seat.Seat);
            dom.Add("control", ControlNames[(int)seat.Control]);
            dom.Add("site", seat.Site);
            if (seat.Look != null)
            {
                dom.Add("look", LevelSerializer.LookToDom(seat.Look));
            }

            if (seat.AiCharacter != null)
            {
                dom.Add("aiCharacter", seat.AiCharacter);
            }

            if (seat.AiSkill != SkirmishSeat.DefaultSkill)
            {
                dom.Add("aiSkill", seat.AiSkill);
            }

            AddOptional(dom, "startMana", seat.StartMana);
            if (seat.Availability != null)
            {
                SeatAvailabilityOverride o = seat.Availability;
                var a = new BJObject();
                AddList(a, "addSpells", o.AddSpells);
                AddList(a, "removeSpells", o.RemoveSpells);
                AddList(a, "addBuildings", o.AddBuildings);
                AddList(a, "removeBuildings", o.RemoveBuildings);
                if (o.Special.HasValue)
                {
                    a.Add("special", SpecialNames[(int)o.Special.Value]);
                }

                dom.Add("availability", a);
            }

            if (seat.Team != 0)
            {
                dom.Add("team", seat.Team);
            }

            if (seat.IncomePercent != 100)
            {
                dom.Add("income", seat.IncomePercent);
            }

            if (seat.StartPossessions != null)
            {
                dom.Add("start", StartPresets.PossessionsToDom(seat.StartPossessions));
            }

            AddOptional(dom, "maxPopulation", seat.MaxPopulation);
            if (seat.TerrainAdvantage != 0)
            {
                dom.Add("advantage", seat.TerrainAdvantage);
            }

            return dom;
        }

        private static SkirmishSeat SeatFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, SeatKeys);
            var b = new SkirmishSeat.Builder(DomFields.RequiredInt(dom, "seat", path, 1, SkirmishSetup.MaxSeats))
            {
                Control = (SeatControl)Name(dom, "control", path, ControlNames, (int)SeatControl.Computer),
                Site = DomFields.RequiredInt(dom, "site", path, 0, SkirmishSetup.MaxSeats - 1),
                AiCharacter = DomFields.OptionalString(dom, "aiCharacter", path, null),
                AiSkill = DomFields.OptionalString(dom, "aiSkill", path, null),
                StartMana = OptionalInt(dom, "startMana", path, 0, SkirmishSetup.MaxStartMana),
                Team = DomFields.OptionalInt(dom, "team", path, 0, 0, SkirmishSeat.MaxTeams),
                IncomePercent = DomFields.OptionalInt(dom, "income", path, 100, LevelTribeRules.MinIncomePercent, LevelTribeRules.MaxIncomePercent),
                StartPossessions = Possessions(dom, path, trust),
                MaxPopulation = OptionalInt(dom, "maxPopulation", path, 0, int.MaxValue),
                TerrainAdvantage = DomFields.OptionalInt(dom, "advantage", path, 0, -2, 2),
            };
            BJObject look = DomFields.OptionalObject(dom, "look", path);
            if (look != null)
            {
                b.Look = LevelSerializer.LookFromDom(look, DomFields.Path(path, "look"), trust);
            }

            BJObject a = DomFields.OptionalObject(dom, "availability", path);
            if (a != null)
            {
                string ap = DomFields.Path(path, "availability");
                DomFields.CheckKeys(a, ap, trust, OverrideKeys);
                SpecialSpellChoice? special = a.TryGetValue("special", out _) ? (SpecialSpellChoice)Name(a, "special", ap, SpecialNames, 0) : (SpecialSpellChoice?)null;
                b.Availability = Wrap(ap, () => new SeatAvailabilityOverride(LevelSerializer.ReadStrings(a, "addSpells", ap), LevelSerializer.ReadStrings(a, "removeSpells", ap),
                    LevelSerializer.ReadStrings(a, "addBuildings", ap), LevelSerializer.ReadStrings(a, "removeBuildings", ap), special));
            }

            return Wrap(path, b.Build);
        }

        private static void AddList(BJObject dom, string key, IReadOnlyList<string> values)
        {
            if (values.Count > 0)
            {
                dom.Add(key, LevelSerializer.StringsToDom(values));
            }
        }

        private static void AddOptional(BJObject dom, string key, int? value)
        {
            if (value.HasValue)
            {
                dom.Add(key, value.Value);
            }
        }

        private static int? OptionalInt(BJObject dom, string key, string path, int min, int max) =>
            dom.TryGetValue(key, out _) ? DomFields.RequiredInt(dom, key, path, min, max) : (int?)null;

        private static int Name(BJObject dom, string key, string path, string[] names, int fallback)
        {
            string text = DomFields.OptionalString(dom, key, path, null);
            if (text == null)
            {
                return fallback;
            }

            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], text, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            throw new ContentFormatException(DomFields.Path(path, key), "unknown value " + text + " (expected " + string.Join(", ", names) + ")");
        }

        private static T Wrap<T>(string path, Func<T> build)
        {
            try
            {
                return build();
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(path, e.Message);
            }
        }

        // "start" (rev 8), else the old "startTroops" converted; null when neither is there.
        private static StartPossessions Possessions(BJObject dom, string path, ContentTrust trust)
        {
            BJObject start = DomFields.OptionalObject(dom, "start", path);
            if (start != null)
            {
                return StartPresets.PossessionsFromDom(start, DomFields.Path(path, "start"), trust);
            }

            if (!dom.TryGetValue("startTroops", out _))
            {
                return null;
            }

            string preset = TroopPresets[Name(dom, "startTroops", path, TroopNames, 0)];
            return StartPresets.Default.Find(preset) ?? StartPossessions.Map;
        }
    }
}
