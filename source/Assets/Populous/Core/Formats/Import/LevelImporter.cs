using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Pieces;
using Populous.Data.Scripts;
using Populous.Formats.Levels;

namespace Populous.Formats.Import
{
    /// <summary>
    /// Builds our <see cref="LevelDefinition"/> from the four files of an original level. It reproduces what a normal campaign
    /// game creates at load, translates every object through the <see cref="ObjectTranslationTable"/> and reports everything it
    /// cannot translate one to one.
    /// </summary>
    public sealed class LevelImporter
    {
        /// <summary>Id prefix of the converted original AI scripts (<c>original/cpscr010</c>, F16.7).</summary>
        public const string ComputerScriptPrefix = "original/cpscr";

        private const byte RevealFogEffect = 81;
        private const byte LightningBoltEffect = 17;
        private const byte LandBridgeEffect = 24;
        private const byte SparkleEffect = 60;
        private const byte SmallSparkleEffect = 61;
        private const byte ShamanModel = 7;
        private const byte HeadScenery = 9;
        private const byte IslandScenery = 15;
        private const byte TopLevelScenery = 18;
        private const byte SubLevelScenery = 19;
        private const int CellUnits = LevelDefinition.UnitsPerCell;

        private readonly ObjectTranslationTable _objects;
        private readonly GameDefinitions _definitions;
        private readonly OriginalWorldTable _worlds;

        /// <summary>
        /// An importer. <paramref name="definitions"/> may be null (then ids are not checked); <paramref name="worlds"/>
        /// null means <see cref="OriginalWorldTable.CreateDefault"/>.
        /// </summary>
        public LevelImporter(ObjectTranslationTable objects, GameDefinitions definitions, OriginalWorldTable worlds = null)
        {
            _objects = objects ?? throw new ArgumentNullException(nameof(objects));
            _definitions = definitions;
            _worlds = worlds ?? OriginalWorldTable.CreateDefault();
        }

        /// <summary>Builds our level. <paramref name="id"/> is our level id (e.g. "campaign-01").</summary>
        /// <exception cref="Binary.OriginalFormatException">A file is malformed.</exception>
        /// <exception cref="ArgumentException">The result is not a valid level (for example fewer than two tribes play).</exception>
        public LevelDefinition Import(string id, ReadOnlySpan<byte> dat, ReadOnlySpan<byte> hdr, ReadOnlySpan<byte> ver, ReadOnlySpan<byte> inf,
            string sourceName, ImportReport report)
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            OriginalLevelVersion version = ver.IsEmpty ? OriginalLevelVersion.Default : LevelVersionReader.Read(ver, sourceName + ".ver");
            OriginalLevelHeader header = LevelHeaderReader.Read(hdr, sourceName + ".hdr");
            OriginalLevel level = LevelReader.Read(dat, version, sourceName + ".dat");
            string description = inf.IsEmpty ? string.Empty : LevelInfoReader.Read(inf, sourceName + ".inf");

            // Loader rules 1 and 2: which records exist, and with which owner.
            var records = new List<OriginalObject>(level.Objects.Count);
            var owners = new List<byte>(level.Objects.Count);
            uint owning = 0;
            for (int i = 0; i < level.Objects.Count; i++)
            {
                OriginalObject record = level.Objects[i];
                byte owner = record.Owner;
                if (unchecked((sbyte)owner) >= header.TribeCount)
                {
                    report.Record(TranslationOutcome.Skipped);
                    report.Warn(record + ": owner " + owner + " is not one of the " + header.TribeCount + " tribes; the game skips it");
                    continue;
                }

                // Owners 128-254 pass the game's signed test too, but the game then writes outside its tribe table, so
                // there is no behaviour to reproduce. No shipped level has one; such a record is skipped with a warning.
                if (owner >= 128 && owner != OriginalObject.NoOwner)
                {
                    report.Record(TranslationOutcome.Skipped);
                    report.Warn(record + ": owner " + owner + " is neither a tribe nor 255 (nobody); skipped");
                    continue;
                }

                if ((record.Type == OriginalObjectType.General && record.Model == OriginalTrigger.Model)
                    || (record.Type == OriginalObjectType.Effect && record.Model == RevealFogEffect))
                {
                    owner = 0;
                }

                if (owner != OriginalObject.NoOwner)
                {
                    owning |= 1u << owner;
                }

                records.Add(record);
                owners.Add(owner);
            }

            LevelTribe[] tribes = ImportTribes(header, records, owners, owning, report);
            var placements = new List<LevelPlacement>();
            var rewardOfRecord = new Dictionary<int, PieceUse>();
            var availabilityOfRecord = new Dictionary<int, byte>();
            var pendingTriggers = new List<KeyValuePair<OriginalObject, TribeId>>();
            var elementOfRecord = new Dictionary<int, LevelElementRef>();

            for (int i = 0; i < records.Count; i++)
            {
                OriginalObject record = records[i];
                TribeId owner = owners[i] == OriginalObject.NoOwner ? TribeId.Neutral : TribeId.FromIndex(owners[i]);
                if (!_objects.TryTranslate(record.Type, record.Model, out ObjectTranslation row))
                {
                    report.AddUnmapped(record, "no translation for " + record.Type + " model " + record.Model);
                    continue;
                }

                switch (row.Outcome)
                {
                    case TranslationOutcome.Placement:
                        elementOfRecord[record.RecordNumber] = new LevelElementRef(LevelElementKind.Placement, placements.Count);
                        placements.Add(ToPlacement(record, row, owner));
                        CheckDefinition(row, report);
                        report.Record(TranslationOutcome.Placement);
                        break;

                    case TranslationOutcome.Feature when row.Reason == ObjectTranslationTable.DiscoveryFeature:
                        // Discoveries are the rewards of the triggers that link them (plan F10.7, D24).
                        PieceUse reward = TriggerImport.Reward(record, report);
                        availabilityOfRecord[record.RecordNumber] = new OriginalDiscovery(record).Availability;
                        if (reward != null)
                        {
                            rewardOfRecord[record.RecordNumber] = reward;
                            report.Record(TranslationOutcome.Feature);
                        }

                        break;

                    case TranslationOutcome.Feature when row.Reason == ObjectTranslationTable.TriggerFeature:
                        elementOfRecord[record.RecordNumber] = new LevelElementRef(LevelElementKind.Trigger, pendingTriggers.Count);
                        pendingTriggers.Add(new KeyValuePair<OriginalObject, TribeId>(record, owner));
                        report.Record(TranslationOutcome.Feature);
                        break;

                    case TranslationOutcome.Skipped:
                        report.Record(TranslationOutcome.Skipped);
                        break;

                    default:
                        report.AddUnmapped(record, "unknown feature " + row.Reason);
                        break;
                }
            }

            var triggers = new List<LevelTrigger>(pendingTriggers.Count);
            var bound = new HashSet<int>();
            for (int i = 0; i < pendingTriggers.Count; i++)
            {
                OriginalObject record = pendingTriggers[i].Key;
                var data = new OriginalTrigger(record);
                LinkedRewards(data, availabilityOfRecord, out bool once, out bool permanent);
                bool library = TriggerImport.BecomesLibrary(data.Kind, permanent);
                int site = BindSite(record, data, once, permanent, library, placements, bound);
                bool shamanOnly = site >= 0 && placements[site].DefinitionId == TriggerImport.PermanentHeadLook;
                triggers.Add(TriggerImport.ToTrigger(record, pendingTriggers[i].Value, elementOfRecord, rewardOfRecord, report, site, library, shamanOnly));
            }

            return new LevelDefinition(id, header.Name, description, _worlds.WorldIdOf(header.Landscape),
                TimeBase.Original, new TerrainHeights(MapSize.Medium, level.Heights.Values), tribes, Camera(header), NoAccess(level),
                placements, Markers(header), Availability(header.DefaultAvailability, report), Rules(header.Flags, report),
                triggers, null, new LevelSource(LevelSource.OriginalKind, sourceName), ModelSetOf(header.ObjectBank));
        }

        // ------------------------------------------------------------------ tribes

        private static LevelTribe[] ImportTribes(OriginalLevelHeader header, List<OriginalObject> records, List<byte> owners, uint owning,
            ImportReport report)
        {
            // Loader rule 3: a tribe that owns no object does not play.
            uint inPlay = 0;
            for (int t = 0; t < header.TribeCount; t++)
            {
                if ((owning & (1u << t)) != 0)
                {
                    inPlay |= 1u << t;
                }
                else
                {
                    report.Warn("original tribe " + t + " owns no object, so it does not play");
                }
            }

            var tribes = new List<LevelTribe>(header.TribeCount);
            for (int t = 0; t < header.TribeCount; t++)
            {
                if ((inPlay & (1u << t)) == 0)
                {
                    continue;
                }

                // Our tribe index equals the original index (0 → 1 Blue …), so the alliance bits keep their position.
                uint alliances = (header.AllianceMasks[t] & inPlay) | (1u << t);
                if ((header.AllianceMasks[t] & ~inPlay & 0xFu) != 0)
                {
                    report.Warn("original tribe " + t + " is allied with a tribe that does not play; that alliance is dropped");
                }

                ScriptRef[] scripts = t == 0
                    ? Array.Empty<ScriptRef>()
                    : new[] { new ScriptRef(ComputerScriptPrefix + header.ComputerScripts[t - 1].ToString("D3")) };
                tribes.Add(new LevelTribe(TribeId.FromIndex(t), t == 0 ? TribeControl.Human : TribeControl.Computer,
                    StartPosition(t, records, owners, report), scripts, alliances));
            }

            return tribes.ToArray();
        }

        /// <summary>The shaman's cell centre (the tribe records are filler); without a shaman, the first object of the tribe.</summary>
        private static WorldCoord StartPosition(int tribe, List<OriginalObject> records, List<byte> owners, ImportReport report)
        {
            int first = -1;
            for (int i = 0; i < records.Count; i++)
            {
                if (owners[i] != tribe)
                {
                    continue;
                }

                if (records[i].Type == OriginalObjectType.Person && records[i].Model == ShamanModel)
                {
                    return CellCentre(records[i].X, records[i].Z);
                }

                if (first < 0)
                {
                    first = i;
                }
            }

            report.Warn("original tribe " + tribe + " has no shaman; its start is its first object");
            return CellCentre(records[first].X, records[first].Z);
        }

        // ------------------------------------------------------------------ objects

        private static LevelPlacement ToPlacement(in OriginalObject record, in ObjectTranslation row, TribeId owner)
        {
            Angle heading = Angle.FromSteps(0);
            int variant = 0;
            WorldCoord? target = null;
            WorldCoord position = WorldCoord.FromUnits(record.X, record.Z);
            switch (record.Type)
            {
                case OriginalObjectType.Building:
                    // The loader divides the angle by 512 (toward zero): one of four orientations.
                    heading = Angle.FromSteps((record.Int32(7) / 512) * 512);
                    // The original keeps a building on its anchor cell's corner (in the original: anchor = pos & 0xfe00) and
                    // its footprint offsets, model and outline are measured from that corner + half a cell; ours sit on the
                    // anchor cell's centre (FootprintImporter, BuildingSpawner).
                    position = CellCentre(record.X, record.Z);
                    break;

                case OriginalObjectType.Scenery:
                    heading = Angle.FromSteps(record.UInt16(10));
                    if (record.Model == HeadScenery)
                    {
                        variant = record.Byte(12);
                    }
                    else if (record.Model == IslandScenery || record.Model == TopLevelScenery || record.Model == SubLevelScenery)
                    {
                        variant = record.Byte(15);
                    }

                    break;

                case OriginalObjectType.Effect:
                    if (record.Model == LightningBoltEffect || record.Model == LandBridgeEffect)
                    {
                        target = WorldCoord.FromUnits(record.Int32(7) & 0xFFFF, record.Int32(11) & 0xFFFF);
                    }
                    else if (record.Model == SparkleEffect || record.Model == SmallSparkleEffect)
                    {
                        variant = record.Int32(7) & Angle.StepMask;
                    }

                    break;
            }

            return new LevelPlacement(row.Kind, row.DefinitionId, owner, position, heading, variant, target,
                ScriptRef.None);
        }

        // Which kinds of reward a trigger links.
        private static void LinkedRewards(in OriginalTrigger data, Dictionary<int, byte> availabilityOfRecord, out bool once, out bool permanent)
        {
            once = false;
            permanent = false;
            for (int i = 0; i < OriginalTrigger.LinkCount; i++)
            {
                if (availabilityOfRecord.TryGetValue(data.Link(i), out byte availability))
                {
                    once |= availability == TriggerImport.OnceAvailability;
                    permanent |= availability == TriggerImport.PermanentAvailability;
                }
            }
        }

        // The worship site of a trigger (plan F12.5, D1, D2; a site binds one trigger): the stone head on its cell takes the
        // look its trigger gives it or, for a library, becomes the vault; a library trigger without a head binds the nearest
        // vault in its area. Returns the site's placement, or −1.
        private static int BindSite(in OriginalObject record, in OriginalTrigger data, bool once, bool permanent, bool library,
            List<LevelPlacement> placements, HashSet<int> bound)
        {
            int cellX = record.X >> 9;
            int cellZ = record.Z >> 9;
            for (int i = 0; i < placements.Count; i++)
            {
                LevelPlacement p = placements[i];
                if (bound.Contains(i) || p.Kind != EntityKind.Scenery || p.DefinitionId != TriggerImport.OnceHeadLook
                    || (p.Position.UnitsX >> 9) != cellX || (p.Position.UnitsZ >> 9) != cellZ)
                {
                    continue;
                }

                placements[i] = library
                    ? new LevelPlacement(EntityKind.Building, TriggerImport.VaultBuilding, TribeId.Neutral, p.Position, p.Heading, 0, null, p.Script)
                    : new LevelPlacement(p.Kind, TriggerImport.SiteLook(data.Kind, once, permanent), p.Owner, p.Position, p.Heading, p.Variant, p.Target, p.Script);
                bound.Add(i);
                return i;
            }

            if (data.Kind != TriggerImport.LibraryKind)
            {
                return -1;
            }

            int best = -1;
            int bestDistance = Math.Max(1, (int)data.CellRadius) + 1;
            for (int i = 0; i < placements.Count; i++)
            {
                LevelPlacement p = placements[i];
                if (bound.Contains(i) || p.Kind != EntityKind.Building || p.DefinitionId != TriggerImport.VaultBuilding)
                {
                    continue;
                }

                int distance = Math.Max(CellDistance(p.Position.UnitsX >> 9, cellX), CellDistance(p.Position.UnitsZ >> 9, cellZ));
                if (distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            if (best >= 0)
            {
                bound.Add(best);
            }

            return best;
        }

        // Cells between two columns of the medium map, across the wrap.
        private static int CellDistance(int a, int b)
        {
            const int cells = (int)MapSize.Medium;
            int d = Math.Abs(a - b) % cells;
            return Math.Min(d, cells - d);
        }

        private void CheckDefinition(in ObjectTranslation row, ImportReport report)
        {
            if (_definitions == null)
            {
                return;
            }

            bool found;
            switch (row.Kind)
            {
                case EntityKind.Unit: found = _definitions.TryGetUnit(row.DefinitionId, out _); break;
                case EntityKind.Building: found = _definitions.TryGetBuilding(row.DefinitionId, out _); break;
                case EntityKind.Scenery: found = _definitions.TryGetScenery(row.DefinitionId, out _); break;
                default: return; // vehicles and effects have no definitions yet (F5, F12)
            }

            if (!found)
            {
                report.AddMissingDefinition(row.Kind.ToString().ToLowerInvariant() + " " + row.DefinitionId);
            }
        }

        // ------------------------------------------------------------------ header

        /// <summary>
        /// The model set of an object bank (header +97): the game loads bank 2 for bank 0, so the campaign uses banks 2 and 6.
        /// </summary>
        public static string ModelSetOf(int objectBank) => "original/bank-" + (objectBank == 0 ? 2 : objectBank).ToString(System.Globalization.CultureInfo.InvariantCulture);


        private static CameraStart Camera(OriginalLevelHeader header)
        {
            CellCoord? cell = header.CameraPosition.IsZero
                ? (CellCoord?)null
                : new CellCoord(header.CameraPosition.CellX, header.CameraPosition.CellZ);
            Angle? heading = header.CameraAngle == 0 ? (Angle?)null : Angle.FromSteps(header.CameraAngle);
            return new CameraStart(cell, heading);
        }

        private static List<CellCoord> NoAccess(OriginalLevel level)
        {
            var cells = new List<CellCoord>();
            ReadOnlySpan<byte> layer = level.NoAccess;
            for (int i = 0; i < layer.Length; i++)
            {
                if (layer[i] != 0)
                {
                    cells.Add(new CellCoord(i % OriginalHeightMap.Side, i / OriginalHeightMap.Side));
                }
            }

            return cells;
        }

        /// <summary>Markers by index; unset ones are null, and the unset ones after the last set marker are dropped.</summary>
        private static CellCoord?[] Markers(OriginalLevelHeader header)
        {
            int count = 0;
            for (int i = 0; i < OriginalLevelHeader.MarkerCount; i++)
            {
                if (!header.Marker(i).IsZero)
                {
                    count = i + 1;
                }
            }

            var markers = new CellCoord?[count];
            for (int i = 0; i < count; i++)
            {
                OriginalMapPos marker = header.Marker(i);
                markers[i] = marker.IsZero ? (CellCoord?)null : new CellCoord(marker.CellX, marker.CellZ);
            }

            return markers;
        }

        private static LevelAvailability Availability(OriginalAvailability availability, ImportReport report)
        {
            // Only spells a level can grant for good and buildings of the build panel are imported; the other bits
            // (Burn, editor tools, Armageddon/Bloodlust/Teleport, hut stages, vault, prison…) are editor leftovers.
            // See OriginalModels.IsPermanentSpell and IsBuildable.
            var spells = new List<string>();
            for (int model = 0; model <= OriginalModels.LastSpellModel; model++)
            {
                if (OriginalModels.IsPermanentSpell(model) && OriginalAvailability.Has(availability.Spells, model))
                {
                    spells.Add(OriginalModels.SpellId(model));
                }
            }

            var buildings = new List<string>();
            for (int model = 0; model <= OriginalModels.LastBuildingModel; model++)
            {
                if (OriginalModels.IsBuildable(model) && OriginalAvailability.Has(availability.Buildings, model))
                {
                    buildings.Add(OriginalModels.BuildingId(model));
                }
            }

            if (availability.BuildingsThisLevel != 0 || availability.BuildingsOnce != 0 || availability.SpellsNotCharging != 0)
            {
                report.Warn("the header sets this-level, once or not-charging availability masks, which are not imported");
            }

            return new LevelAvailability(spells, buildings);
        }

        private static LevelRules Rules(OriginalLevelFlags flags, ImportReport report)
        {
            LevelRules rules = LevelRules.None;
            if ((flags & OriginalLevelFlags.UseFog) != 0)
            {
                rules |= LevelRules.Exploration;
            }

            if ((flags & OriginalLevelFlags.HumanShamanOmniscient) != 0)
            {
                rules |= LevelRules.HumanShamanSeesAll;
            }

            // 0x10 (no guest) and 0x20 (no reincarnation time) are read by no code of the original, so they change nothing.
            if ((flags & (OriginalLevelFlags.NoGuest | OriginalLevelFlags.NoReincarnateTime)) != 0)
            {
                report.Warn("level flags " + (int)flags + ": 0x10 and 0x20 are never read by the game; not imported");
            }

            return rules;
        }

        private static WorldCoord CellCentre(int x, int z) =>
            WorldCoord.FromUnits(((x / CellUnits) * CellUnits) + (CellUnits / 2), ((z / CellUnits) * CellUnits) + (CellUnits / 2));
    }
}
