using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Generation;
using Populous.Data.Levels;
using Populous.Data.Pieces;
using Populous.Data.Scripts;

namespace Populous.Data.Skirmish
{
    /// <summary>
    /// Turns a <see cref="SkirmishSetup"/> and its source level into an ordinary level (plan F19.5.3, D1): seat k plays as
    /// tribe k from the site it took (D2), with the site's people, buildings, posts and triggers; sites nobody took are
    /// emptied (Q3); level AI scripts are dropped (D7); alliances come from teams (P1); per-seat rules become
    /// <see cref="LevelTribeRules"/> (D3). Pure and deterministic: the same setup, source and seed give the same level.
    /// </summary>
    public static class SkirmishLevelBuilder
    {
        /// <summary>The special spell ids by <see cref="SpecialSpellChoice"/> (index 1-3).</summary>
        public static readonly IReadOnlyList<string> SpecialSpells = new[] { "bloodlust", "teleport", "armageddon" };

        /// <summary>The level of <paramref name="setup"/> on <paramref name="source"/>.</summary>
        /// <param name="setup">The setup (validated by the caller: <see cref="SkirmishSetup.Validate"/> has no errors).</param>
        /// <param name="source">The source level: the chosen level, or the generated one (its tribes in seat order).</param>
        /// <param name="matchSeed">Draws a <see cref="SpecialSpellChoice.Drawn"/> special.</param>
        /// <param name="definitions">Building footprints for the start possessions (null = every building a 5 × 5 body).</param>
        /// <exception cref="ArgumentException">Seats that do not fit the source's sites.</exception>
        public static SkirmishBuild Build(SkirmishSetup setup, LevelDefinition source, ulong matchSeed, GameDefinitions definitions = null)
        {
            if (setup == null)
            {
                throw new ArgumentNullException(nameof(setup));
            }

            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (setup.Seats.Count != source.Tribes.Count)
            {
                throw new ArgumentException("the setup has " + setup.Seats.Count + " seats, the map " + source.Tribes.Count + " sites", nameof(setup));
            }

            SiteMap sites = MapSites(setup, source);
            string special = Resolve(setup.Availability.Special, matchSeed, 0);
            var tribes = new List<LevelTribe>(setup.Seats.Count);
            var aiSeats = new List<AiSeat>();
            for (int i = 0; i < setup.Seats.Count; i++)
            {
                SkirmishSeat seat = setup.Seats[i];
                if (!seat.IsOpen)
                {
                    continue;
                }

                LevelTribe site = source.Tribes[seat.Site];
                TribeId id = TribeId.FromRaw((byte)seat.Seat);
                var control = seat.Control == SeatControl.Human ? TribeControl.Human : TribeControl.Computer;
                tribes.Add(new LevelTribe(id, control, site.StartPosition, null, AllianceMask(setup, seat), seat.Look, site.Posts,
                    RulesOf(setup, seat, special, matchSeed)));
                if (control == TribeControl.Computer)
                {
                    aiSeats.Add(new AiSeat(id, seat.AiCharacter, seat.AiSkill));
                }
            }

            int[] placementIndex = new int[source.Placements.Count];
            var placements = new List<LevelPlacement>(source.Placements.Count);
            for (int i = 0; i < source.Placements.Count; i++)
            {
                LevelPlacement p = source.Placements[i];
                placementIndex[i] = -1;
                if (sites.IsDropped(p.Owner) || (p.Kind != EntityKind.Scenery && !p.Owner.IsNeutral && ReplacesTroops(setup, sites.Map(p.Owner), p)))
                {
                    continue;
                }

                placementIndex[i] = placements.Count;
                placements.Add(p.Owner.IsNeutral ? p : new LevelPlacement(p.Kind, p.DefinitionId, sites.Map(p.Owner), p.Position, p.Heading, p.Variant,
                    p.Target, p.Script));
            }

            int[] missing = AddPossessions(setup, source, placements, StartBase.Footprints(definitions));
            // A trigger owned by a closed site goes to Neutral (the multiplayer levels own every worship trigger by tribe 1; the
            // worshipper fires it): only triggers tied to a removed placement, or waiting on a closed tribe's defeat, are dropped.
            var triggerIndex = new int[source.Triggers.Count];
            int kept = 0;
            for (int i = 0; i < source.Triggers.Count; i++)
            {
                LevelTrigger t = source.Triggers[i];
                bool drop = (t.Site >= 0 && placementIndex[t.Site] < 0) || NamesDropped(t.Conditions, sites);
                triggerIndex[i] = drop ? -1 : kept++;
            }

            var triggers = new List<LevelTrigger>(kept);
            for (int i = 0; i < source.Triggers.Count; i++)
            {
                if (triggerIndex[i] < 0)
                {
                    continue;
                }

                LevelTrigger t = source.Triggers[i];
                TribeId owner = sites.IsDropped(t.Owner) ? TribeId.Neutral : sites.Map(t.Owner);
                int site = t.Site >= 0 ? placementIndex[t.Site] : -1;
                triggers.Add(new LevelTrigger(t.Position, owner, t.CellRadius, t.Mode, RemapTribes(t.Conditions, sites), t.Gates,
                    t.Actions, RemapLinks(t.Links, placementIndex, triggerIndex), t.LinkOwner, t.Script, site));
            }

            int spread = SkirmishBuild.NoGargoyle;
            bool gargoyleMissing = false;
            if (setup.VictoryGargoyle != null)
            {
                spread = AddGargoyle(setup.VictoryGargoyle, source.Heights, tribes, placements, triggers, setup.Map.Procedural != null,
                    StartBase.Footprints(definitions));
                gargoyleMissing = spread == SkirmishBuild.NoGargoyle;
            }

            var availability = new LevelAvailability(WithSpecial(setup.Availability.Spells, special), setup.Availability.Buildings,
                setup.Availability.ChargingAtStart);
            var level = new LevelDefinition(LevelIdOf(setup, source), source.Name, source.Description, source.World, source.TimeBase, source.Heights,
                tribes, CameraOf(source, tribes), source.NoAccessCells, placements, source.Markers, availability, setup.Rules,
                triggers, source.Scripts, new LevelSource(LevelSource.AuthoredKind, source.Id), source.ModelSet);
            return new SkirmishBuild(level, aiSeats, special, missing, spread, gargoyleMissing);
        }

        /// <summary>The scenery of the victory gargoyle.</summary>
        public const string GargoyleScenery = "gargoyle";

        /// <summary>
        /// The worship trigger of the victory gargoyle (plan F19.6 §9.4, from pieces): worship {person, peopleForFullRate P,
        /// needed minutes × 180} → win-match {acting tribe, allies}, once, owned by Neutral (any tribe's people worship it, Q2 a).
        /// </summary>
        public static LevelTrigger GargoyleTrigger(WorldCoord position, int site, VictoryGargoyle gargoyle)
        {
            var worship = new PieceUse("worship", PieceArgs.ObjectOf(
                ("who", PieceArgs.Of("person")),
                ("peopleForFullRate", PieceArgs.Of(gargoyle.People)),
                ("needed", PieceArgs.Of(gargoyle.Needed))));
            var win = new PieceUse("win-match", PieceArgs.ObjectOf(("tribe", PieceArgs.Of("acting")), ("allies", PieceArgs.Of(true))));
            return new LevelTrigger(position, TribeId.Neutral, 1, ConditionMode.All, new[] { worship }, new TriggerGates(1, 0, 1),
                new[] { win }, null, LinkOwner.Template, ScriptRef.None, site);
        }

        // Places the gargoyle and its trigger; returns the spread %, or NoGargoyle when no cell qualifies.
        private static int AddGargoyle(VictoryGargoyle gargoyle, TerrainHeights heights, List<LevelTribe> tribes, List<LevelPlacement> placements,
            List<LevelTrigger> triggers, bool ring, StartBase.FootprintOf footprints)
        {
            var starts = new List<CellCoord>(tribes.Count);
            for (int i = 0; i < tribes.Count; i++)
            {
                starts.Add(CellOf(tribes[i].StartPosition));
            }

            if (!GargoyleSite.TryFind(heights, starts, StartBase.Taken(placements, heights.Side, footprints), out GargoyleSite.Site found, ring))
            {
                return SkirmishBuild.NoGargoyle;
            }

            var position = WorldCoord.FromUnits((found.Cell.X * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2),
                (found.Cell.Z * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2));
            int site = placements.Count;
            placements.Add(new LevelPlacement(EntityKind.Scenery, GargoyleScenery, TribeId.Neutral, position, Angle.Zero, 0, null,
                ScriptRef.None));
            triggers.Add(GargoyleTrigger(position, site, gargoyle));
            return found.SpreadPercent;
        }

        /// <summary>The generator spec of a procedural setup, its teams and terrain advantages taken from the seats (F19.5.4).</summary>
        /// <param name="setup">A procedural setup.</param>
        /// <param name="definitions">Footprints for the start plateau's growth (null = 5 × 5 each).</param>
        public static ProceduralMapSpec ProceduralSpec(SkirmishSetup setup, GameDefinitions definitions = null)
        {
            if (setup?.Map.Procedural == null)
            {
                throw new ArgumentException("not a procedural setup", nameof(setup));
            }

            ProceduralMapSpec spec = setup.Map.Procedural;
            var teams = new int[setup.Seats.Count];
            var advantage = new int[setup.Seats.Count];
            for (int i = 0; i < teams.Length; i++)
            {
                SkirmishSeat seat = SeatOnSite(setup, i);
                teams[i] = seat?.Team ?? 0;
                advantage[i] = seat?.TerrainAdvantage ?? 0;
            }

            return new ProceduralMapSpec.Builder
            {
                Size = spec.Size, TypeId = spec.TypeId, Tribes = setup.Seats.Count, Seed = spec.Seed, Symmetry = spec.Symmetry, Teams = teams,
                LandPercent = spec.LandPercent, CoastIrregularity = spec.CoastIrregularity, Relief = spec.Relief, Roughness = spec.Roughness,
                Mountains = spec.Mountains, Terraces = spec.Terraces, Slopes = spec.Slopes, StartRadius = StartRadius(setup, definitions),
                TreesPercent = spec.TreesPercent, Clumping = spec.Clumping, WildPercent = spec.WildPercent, Heads = spec.Heads,
                SeatAdvantage = advantage, RandomInequality = spec.RandomInequality, SurpriseInequality = spec.SurpriseInequality, World = spec.World,
                VictoryCentre = setup.VictoryGargoyle != null,
            }.Build();
        }

        /// <summary>Most start plateau radius the possessions grow it to.</summary>
        public const int MaxGrownStartRadius = 12;

        /// <summary>
        /// The start plateau radius of a procedural setup (plan F19.6 §9.3): the spec's, grown to fit the largest open seat's
        /// start buildings, ⌈√(Σ footprint cells × 2)⌉, at most <see cref="MaxGrownStartRadius"/> (never shrunk).
        /// </summary>
        public static int StartRadius(SkirmishSetup setup, GameDefinitions definitions = null)
        {
            int radius = setup.Map.Procedural.StartRadius;
            StartBase.FootprintOf footprints = StartBase.Footprints(definitions);
            for (int i = 0; i < setup.Seats.Count; i++)
            {
                SkirmishSeat seat = setup.Seats[i];
                StartPossessions p = seat.IsOpen ? seat.StartPossessions ?? setup.StartPossessions : StartPossessions.Map;
                if (p.MapDefault || p.BuildingTotal == 0)
                {
                    continue;
                }

                long cells = 0;
                for (int k = 0; k < StartPossessions.BuildingKinds.Count; k++)
                {
                    cells += (long)p.BuildingAt(k) * StartBase.Cells(footprints, StartPossessions.BuildingKinds[k]);
                }

                int need = (int)IntMath.Sqrt((ulong)(cells * 2));
                need += (long)need * need < cells * 2 ? 1 : 0;
                radius = Math.Max(radius, Math.Min(MaxGrownStartRadius, need));
            }

            return radius;
        }

        private static SkirmishSeat SeatOnSite(SkirmishSetup setup, int site)
        {
            for (int i = 0; i < setup.Seats.Count; i++)
            {
                if (setup.Seats[i].IsOpen && setup.Seats[i].Site == site)
                {
                    return setup.Seats[i];
                }
            }

            return null;
        }

        private static SiteMap MapSites(SkirmishSetup setup, LevelDefinition source)
        {
            var to = new byte[TribeId.MaxTribes + 1];
            var dropped = new bool[TribeId.MaxTribes + 1];
            for (int s = 0; s < source.Tribes.Count; s++)
            {
                dropped[source.Tribes[s].Id.Raw] = true;
            }

            var taken = new bool[source.Tribes.Count];
            for (int i = 0; i < setup.Seats.Count; i++)
            {
                SkirmishSeat seat = setup.Seats[i];
                if (!seat.IsOpen)
                {
                    continue;
                }

                if (seat.Site >= source.Tribes.Count || taken[seat.Site])
                {
                    throw new ArgumentException("seat " + seat.Seat + " takes site " + seat.Site + ", which is out of range or taken", nameof(setup));
                }

                taken[seat.Site] = true;
                TribeId levelTribe = source.Tribes[seat.Site].Id;
                to[levelTribe.Raw] = (byte)seat.Seat;
                dropped[levelTribe.Raw] = false;
            }

            return new SiteMap(to, dropped);
        }

        private static uint AllianceMask(SkirmishSetup setup, SkirmishSeat seat)
        {
            uint mask = 1u << (seat.Seat - 1);
            for (int i = 0; seat.Team != 0 && i < setup.Seats.Count; i++)
            {
                SkirmishSeat other = setup.Seats[i];
                if (other.IsOpen && other.Team == seat.Team)
                {
                    mask |= 1u << (other.Seat - 1);
                }
            }

            return mask;
        }

        private static LevelTribeRules RulesOf(SkirmishSetup setup, SkirmishSeat seat, string generalSpecial, ulong matchSeed)
        {
            LevelAvailability availability = null;
            if (seat.Availability != null)
            {
                SkirmishAvailability own = setup.Availability.With(seat.Availability);
                string special = seat.Availability.Special.HasValue ? Resolve(own.Special, matchSeed, seat.Seat) : generalSpecial;
                availability = new LevelAvailability(WithSpecial(own.Spells, special), own.Buildings, own.ChargingAtStart);
            }

            // Written always: no cap in the setup is no cap in the match, while a level that says nothing has the game's 200.
            int maxPopulation = seat.MaxPopulation ?? setup.MaxPopulation ?? LevelTribeRules.NoPopulationCap;
            return new LevelTribeRules(availability, seat.StartMana ?? setup.StartMana, setup.ShamanLives, seat.IncomePercent, maxPopulation,
                setup.MaxBuildings);
        }

        private static string Resolve(SpecialSpellChoice choice, ulong matchSeed, int seat)
        {
            switch (choice)
            {
                case SpecialSpellChoice.None:
                    return null;
                case SpecialSpellChoice.Drawn:
                    var draw = new StageRandom(matchSeed, "skirmish/special/" + seat);
                    return SpecialSpells[draw.NextInt(SpecialSpells.Count)];
                default:
                    return SpecialSpells[(int)choice - 1];
            }
        }

        private static IReadOnlyList<string> WithSpecial(IReadOnlyList<string> spells, string special)
        {
            // The three special spells never come with the standard arsenal (a map's own list included): only the special
            // option gives one of them.
            var list = new List<string>(spells.Count + 1);
            for (int i = 0; i < spells.Count; i++)
            {
                if (!IsSpecial(spells[i]))
                {
                    list.Add(spells[i]);
                }
            }

            if (special != null)
            {
                list.Add(special);
            }

            return list;
        }

        /// <summary>True for bloodlust, teleport and armageddon: the special option's spells, kept out of the standard arsenal.</summary>
        public static bool IsSpecial(string spell)
        {
            for (int i = 0; i < SpecialSpells.Count; i++)
            {
                if (string.Equals(SpecialSpells[i], spell, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static StartPossessions PossessionsOf(SkirmishSetup setup, TribeId tribe)
        {
            SkirmishSeat seat = setup.Seats[tribe.Raw - 1];
            return seat.StartPossessions ?? setup.StartPossessions;
        }

        // With possessions other than the map's, the site's people and buildings make way for the chosen ones.
        private static bool ReplacesTroops(SkirmishSetup setup, TribeId seat, LevelPlacement p) =>
            !seat.IsNeutral && !PossessionsOf(setup, seat).MapDefault && (p.Kind == EntityKind.Unit || p.Kind == EntityKind.Building);

        // Each open seat's chosen possessions round its site (StartBase); missing[seat − 1] = buildings that found no room.
        private static int[] AddPossessions(SkirmishSetup setup, LevelDefinition source, List<LevelPlacement> placements,
            StartBase.FootprintOf footprints)
        {
            var missing = new int[setup.Seats.Count];
            byte[] taken = null;
            for (int i = 0; i < setup.Seats.Count; i++)
            {
                SkirmishSeat seat = setup.Seats[i];
                TribeId tribe = TribeId.FromRaw((byte)seat.Seat);
                StartPossessions possessions = seat.IsOpen ? PossessionsOf(setup, tribe) : StartPossessions.Map;
                if (possessions.MapDefault)
                {
                    continue;
                }

                taken ??= StartBase.Taken(placements, source.Heights.Side, footprints);
                CellCoord start = CellOf(source.Tribes[seat.Site].StartPosition);
                var draw = new StageRandom(0x5EA7UL + (ulong)seat.Seat, "skirmish/troops");
                missing[i] = StartBase.Place(tribe, start, source.Heights, Counts(possessions, true), Counts(possessions, false), footprints,
                    taken, draw, placements);
            }

            if (taken != null)
            {
                // Only when a seat chose its possessions: with the map's own, the level's trees stay as they are.
                StartClearing.Clear(placements, source.Heights, StartCells(source), footprints);
            }

            return missing;
        }

        private static CellCoord[] StartCells(LevelDefinition source)
        {
            var cells = new CellCoord[source.Tribes.Count];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = CellOf(source.Tribes[i].StartPosition);
            }

            return cells;
        }

        private static List<(string, int)> Counts(StartPossessions p, bool units)
        {
            IReadOnlyList<string> kinds = units ? StartPossessions.UnitKinds : StartPossessions.BuildingKinds;
            var list = new List<(string, int)>(kinds.Count);
            for (int k = 0; k < kinds.Count; k++)
            {
                int n = units ? p.UnitAt(k) : p.BuildingAt(k);
                if (n > 0)
                {
                    list.Add((kinds[k], n));
                }
            }

            return list;
        }

        private static CellCoord CellOf(WorldCoord p) => new CellCoord(p.UnitsX / MapMetrics.UnitsPerCell, p.UnitsZ / MapMetrics.UnitsPerCell);

        private static IReadOnlyList<PieceUse> RemapTribes(IReadOnlyList<PieceUse> conditions, SiteMap sites)
        {
            PieceUse[] copy = null;
            for (int i = 0; i < conditions.Count; i++)
            {
                PieceUse c = conditions[i];
                if (c.Piece != "tribe-defeated" || c.Args.Kind != PieceArgsKind.Object)
                {
                    continue;
                }

                var entries = new List<KeyValuePair<string, PieceArgs>>(c.Args.Count);
                for (int k = 0; k < c.Args.Count; k++)
                {
                    PieceArgs value = c.Args.Items[k];
                    if (c.Args.Keys[k] == "tribe" && value.Kind == PieceArgsKind.Int && value.Number >= 1 && value.Number <= TribeId.MaxTribes)
                    {
                        value = PieceArgs.Of(sites.Map(TribeId.FromRaw((byte)value.Number)).Raw);
                    }

                    entries.Add(new KeyValuePair<string, PieceArgs>(c.Args.Keys[k], value));
                }

                copy ??= Copy(conditions);
                copy[i] = new PieceUse(c.Piece, PieceArgs.ObjectOf(entries));
            }

            return copy ?? conditions;
        }

        private static PieceUse[] Copy(IReadOnlyList<PieceUse> list)
        {
            var copy = new PieceUse[list.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = list[i];
            }

            return copy;
        }

        // True when a tribe-defeated condition names a tribe whose site is closed (the tribe is not in play).
        private static bool NamesDropped(IReadOnlyList<PieceUse> conditions, SiteMap sites)
        {
            for (int i = 0; i < conditions.Count; i++)
            {
                PieceUse c = conditions[i];
                if (c.Piece != "tribe-defeated" || c.Args.Kind != PieceArgsKind.Object)
                {
                    continue;
                }

                for (int k = 0; k < c.Args.Count; k++)
                {
                    PieceArgs value = c.Args.Items[k];
                    if (c.Args.Keys[k] == "tribe" && value.Kind == PieceArgsKind.Int && value.Number >= 1 && value.Number <= TribeId.MaxTribes
                        && sites.IsDropped(TribeId.FromRaw((byte)value.Number)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static IReadOnlyList<LevelElementRef> RemapLinks(IReadOnlyList<LevelElementRef> links, int[] placementIndex, int[] triggerIndex)
        {
            if (links == null || links.Count == 0)
            {
                return links;
            }

            var copy = new List<LevelElementRef>(links.Count);
            for (int i = 0; i < links.Count; i++)
            {
                LevelElementRef link = links[i];
                int[] index = link.Kind == LevelElementKind.Placement ? placementIndex : link.Kind == LevelElementKind.Trigger ? triggerIndex : null;
                if (index == null)
                {
                    copy.Add(link);
                }
                else if (link.Index < index.Length && index[link.Index] >= 0)
                {
                    copy.Add(new LevelElementRef(link.Kind, index[link.Index]));
                }
            }

            return copy;
        }

        // The human seat's start, else the source camera.
        private static CameraStart CameraOf(LevelDefinition source, List<LevelTribe> tribes)
        {
            for (int i = 0; i < tribes.Count; i++)
            {
                if (tribes[i].Control == TribeControl.Human)
                {
                    return new CameraStart(CellOf(tribes[i].StartPosition), source.Camera.Heading);
                }
            }

            return source.Camera;
        }

        private static string LevelIdOf(SkirmishSetup setup, LevelDefinition source) =>
            setup.Map.IsProcedural ? source.Id : "skirmish-" + source.Id;
    }
}
