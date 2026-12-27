using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Data.Looks;
using Populous.Data.Scripts;

namespace Populous.Data.Levels
{
    /// <summary>
    /// <see cref="LevelDefinition"/> ⇄ BinJson2 DOM ⇄ indented JSON (the source in the repository) or the binary
    /// <c>.bjson</c> container (what the game loads). Format "populous.level", version 1. Both encodings hold the same
    /// fields; only <c>map.heights</c> differs (text rows in JSON, one binary block of N² little-endian <c>u16</c> in
    /// <c>.bjson</c>). Positions are whole world units (512 per cell); cells are <c>[x, z]</c>; names of enums and rules
    /// are lower-case words, so new values never need a new format version.
    /// </summary>
    public static class LevelSerializer
    {
        /// <summary>Format name in the header.</summary>
        public const string FormatName = "populous.level";

        /// <summary>Layout version written by this build.</summary>
        public const int CurrentVersion = 2;

        /// <summary>FourCC of the <c>.bjson</c> container.</summary>
        public static readonly BJFourCC BinaryKind = new BJFourCC("PLVL");

        private static readonly string[] RootKeys =
        {
            ContentDocument.FormatKey, ContentDocument.VersionKey, "id", "name", "description", "world", "modelSet", "timeBase", "source", "map",
            "tribes", "scripts", "camera", "noAccess", "rules", "availability", "placements", "markers", "triggers",
        };

        private static readonly string[] SourceKeys = { "kind", "reference" };
        private static readonly string[] MapKeys = { "size", "heights" };
        private static readonly string[] TribeKeys = { "id", "control", "start", "alliances", "scripts", "look", "posts", "availability", "startMana", "shamanLives", "income", "maxPopulation", "maxBuildings", "name" };
        private static readonly string[] PostKeys = { "kind", "cell", "to", "warriors", "firewarriors", "mode", "relevance", "locked" };
        private static readonly string[] LookKeys = { "colour", "shaman", "buildingStyle" };
        private static readonly string[] PointKeys = { "x", "z" };
        private static readonly string[] CameraKeys = { "cell", "heading" };
        private static readonly string[] AvailabilityKeys = { "spells", "buildings", "chargingAtStart" };
        private static readonly string[] PlacementKeys = { "kind", "def", "owner", "x", "z", "heading", "variant", "target", "script" };
        private static readonly string[] TriggerKeys =
        {
            "x", "z", "owner", "radius", "mode", "conditions", "gates", "actions", "links", "linkOwner", "script", "site",
        };

        private static readonly string[] GateKeys = { "uses", "chance", "cooldown", "growth", "delay", "startActive", "dormant" };

        private static readonly string[] LinkKeys = { "placement", null, "trigger" };

        // ------------------------------------------------------------------ public API

        /// <summary>The DOM of a level for one encoding.</summary>
        public static BJObject ToDom(LevelDefinition level, ContentEncoding encoding)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            BJObject root = ContentDocument.NewRoot(FormatName, CurrentVersion);
            root.Add("id", level.Id);
            root.Add("name", level.Name);
            if (level.Description.Length > 0)
            {
                root.Add("description", level.Description);
            }

            root.Add("world", level.World);
            if (level.ModelSet != null)
            {
                root.Add("modelSet", level.ModelSet);
            }

            root.Add("timeBase", level.TimeBase.UnitsPerSecond);
            var source = new BJObject();
            source.Add("kind", level.Source.Kind ?? LevelSource.AuthoredKind);
            if (!string.IsNullOrEmpty(level.Source.Reference))
            {
                source.Add("reference", level.Source.Reference);
            }

            root.Add("source", source);

            var map = new BJObject();
            map.Add("size", (int)level.Size);
            map.Add("heights", encoding == ContentEncoding.Binary ? HeightsToBinary(level.Heights) : BJValue.FromArray(HeightRowsCodec.Encode(level.Heights)));
            root.Add("map", map);

            var tribes = new BJArray(level.Tribes.Count);
            for (int i = 0; i < level.Tribes.Count; i++)
            {
                tribes.Add(Element("tribes", i, () => TribeToDom(level.Tribes[i])));
            }

            root.Add("tribes", tribes);
            ScriptRefCodec.AddList(root, "scripts", level.Scripts);

            var camera = new BJObject();
            if (level.Camera.Cell.HasValue)
            {
                camera.Add("cell", CellToDom(level.Camera.Cell.Value));
            }

            if (level.Camera.Heading.HasValue)
            {
                camera.Add("heading", level.Camera.Heading.Value.Steps);
            }

            root.Add("camera", camera);

            var noAccess = new BJArray(level.NoAccessCells.Count);
            for (int i = 0; i < level.NoAccessCells.Count; i++)
            {
                noAccess.Add(CellToDom(level.NoAccessCells[i]));
            }

            root.Add("noAccess", noAccess);

            var rules = new BJArray();
            LevelRules named = LevelRules.None;
            for (int i = 0; i < LevelRuleNames.Count; i++)
            {
                LevelRules rule = LevelRuleNames.RuleAt(i);
                named |= rule;
                if ((level.Rules & rule) != 0)
                {
                    rules.Add(LevelRuleNames.NameOf(rule));
                }
            }

            if ((level.Rules & ~named) != 0)
            {
                throw new ArgumentException("level rules " + (int)(level.Rules & ~named) + " have no file name, so they cannot be saved");
            }

            root.Add("rules", rules);

            root.Add("availability", AvailabilityToDom(level.Availability));

            var placements = new BJArray(level.Placements.Count);
            for (int i = 0; i < level.Placements.Count; i++)
            {
                placements.Add(Element("placements", i, () => PlacementToDom(level.Placements[i])));
            }

            root.Add("placements", placements);

            var markers = new BJArray(level.Markers.Count);
            for (int i = 0; i < level.Markers.Count; i++)
            {
                markers.Add(level.Markers[i].HasValue ? BJValue.FromArray(CellToDom(level.Markers[i].Value)) : BJValue.Null);
            }

            root.Add("markers", markers);

            var triggers = new BJArray(level.Triggers.Count);
            for (int i = 0; i < level.Triggers.Count; i++)
            {
                triggers.Add(Element("triggers", i, () => TriggerToDom(level.Triggers[i])));
            }

            root.Add("triggers", triggers);
            return root;
        }

        /// <summary>Reads a level from its DOM (either encoding of the heights).</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static LevelDefinition FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, FormatName, CurrentVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);

            string id = DomFields.RequiredString(root, "id", string.Empty);
            string name = DomFields.OptionalString(root, "name", string.Empty, string.Empty);
            string description = DomFields.OptionalString(root, "description", string.Empty, string.Empty);
            string world = DomFields.RequiredString(root, "world", string.Empty);
            string modelSet = DomFields.OptionalString(root, "modelSet", string.Empty, null);
            var timeBase = new TimeBase(DomFields.RequiredInt(root, "timeBase", string.Empty, 1, 1000));

            LevelSource source = new LevelSource(LevelSource.AuthoredKind, string.Empty);
            BJObject sourceDom = DomFields.OptionalObject(root, "source", string.Empty);
            if (sourceDom != null)
            {
                DomFields.CheckKeys(sourceDom, "source", trust, SourceKeys);
                string kind = DomFields.RequiredString(sourceDom, "kind", "source");
                string reference = DomFields.OptionalString(sourceDom, "reference", "source", string.Empty);
                source = Wrap("source.kind", () => new LevelSource(kind, reference));
            }

            BJObject map = DomFields.RequiredObject(root, "map", string.Empty);
            DomFields.CheckKeys(map, "map", trust, MapKeys);
            MapSize size = ReadMapSize(map);
            int side = (int)size;
            TerrainHeights heights = ReadHeights(map, size);

            BJArray tribesDom = DomFields.RequiredArray(root, "tribes", string.Empty);
            var tribes = new LevelTribe[tribesDom.Count];
            for (int i = 0; i < tribes.Length; i++)
            {
                string path = DomFields.Index("tribes", i);
                tribes[i] = Wrap(path, () => TribeFromDom(DomFields.AsObject(tribesDom[i], path), path, trust, side));
            }

            ScriptRef[] scripts = ScriptRefCodec.OptionalList(root, "scripts", string.Empty, trust);

            var camera = default(CameraStart);
            BJObject cameraDom = DomFields.OptionalObject(root, "camera", string.Empty);
            if (cameraDom != null)
            {
                DomFields.CheckKeys(cameraDom, "camera", trust, CameraKeys);
                CellCoord? cell = null;
                if (cameraDom.TryGetValue("cell", out BJValue cellValue) && !cellValue.IsNull)
                {
                    cell = CellFromDom(cellValue, "camera.cell", side);
                }

                Angle? heading = null;
                if (cameraDom.TryGetValue("heading", out BJValue headingValue) && !headingValue.IsNull)
                {
                    heading = Angle.FromSteps(DomFields.RequiredInt(cameraDom, "heading", "camera", 0, Angle.StepMask));
                }

                camera = new CameraStart(cell, heading);
            }

            CellCoord[] noAccess = ReadCells(root, "noAccess", side);
            LevelRules rules = ReadRules(root);

            LevelAvailability availability = LevelAvailability.Empty;
            BJObject availabilityDom = DomFields.OptionalObject(root, "availability", string.Empty);
            if (availabilityDom != null)
            {
                availability = AvailabilityFromDom(availabilityDom, "availability", trust);
            }

            BJArray placementsDom = DomFields.OptionalArray(root, "placements", string.Empty);
            var placements = new LevelPlacement[placementsDom?.Count ?? 0];
            for (int i = 0; i < placements.Length; i++)
            {
                string path = DomFields.Index("placements", i);
                placements[i] = Wrap(path, () => PlacementFromDom(DomFields.AsObject(placementsDom[i], path), path, trust));
            }

            BJArray markersDom = DomFields.OptionalArray(root, "markers", string.Empty);
            var markers = new CellCoord?[markersDom?.Count ?? 0];
            for (int i = 0; i < markers.Length; i++)
            {
                BJValue value = markersDom[i];
                markers[i] = value.IsNull ? (CellCoord?)null : CellFromDom(value, DomFields.Index("markers", i), side);
            }

            BJArray triggersDom = DomFields.OptionalArray(root, "triggers", string.Empty);
            var triggers = new LevelTrigger[triggersDom?.Count ?? 0];
            for (int i = 0; i < triggers.Length; i++)
            {
                string path = DomFields.Index("triggers", i);
                triggers[i] = Wrap(path, () => TriggerFromDom(DomFields.AsObject(triggersDom[i], path), path, trust));
            }

            return Wrap(string.Empty, () => new LevelDefinition(id, name, description, world, timeBase, heights, tribes, camera, noAccess,
                placements, markers, availability, rules, triggers, scripts, source, modelSet));
        }

        /// <summary>Indented JSON (2 spaces, '\n' line ends, final newline): the source format of the repository.</summary>
        public static string ToJson(LevelDefinition level) => ContentJson.Write(ToDom(level, ContentEncoding.Json));

        /// <summary>Reads a level from JSON.</summary>
        /// <exception cref="ContentFormatException">Invalid JSON or level.</exception>
        public static LevelDefinition FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The binary <c>.bjson</c> file of a level (kind "PLVL").</summary>
        public static byte[] ToBinary(LevelDefinition level) =>
            ContentContainer.Encode(ToDom(level, ContentEncoding.Binary), BinaryKind, CurrentVersion);

        /// <summary>Reads a level from a <c>.bjson</c> file.</summary>
        /// <exception cref="ContentFormatException">Wrong kind, corrupted or invalid.</exception>
        public static LevelDefinition FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, BinaryKind, trust), trust);

        // ------------------------------------------------------------------ names

        /// <summary>File name of an entity kind ("unit", "building"…).</summary>
        public static string KindName(EntityKind kind)
        {
            switch (kind)
            {
                case EntityKind.Unit: return "unit";
                case EntityKind.Building: return "building";
                case EntityKind.Vehicle: return "vehicle";
                case EntityKind.Scenery: return "scenery";
                case EntityKind.Effect: return "effect";
                case EntityKind.Projectile: return "projectile";
                default: throw new ArgumentException("no file name for entity kind " + kind, nameof(kind));
            }
        }

        /// <summary>The entity kind of a file name (the reverse of <see cref="KindName"/>).</summary>
        /// <exception cref="ContentFormatException">Unknown name.</exception>
        internal static EntityKind ParseKind(string name, string path)
        {
            switch (name)
            {
                case "unit": return EntityKind.Unit;
                case "building": return EntityKind.Building;
                case "vehicle": return EntityKind.Vehicle;
                case "scenery": return EntityKind.Scenery;
                case "effect": return EntityKind.Effect;
                case "projectile": return EntityKind.Projectile;
                default: throw new ContentFormatException(path, "unknown entity kind \"" + name + "\"");
            }
        }

        private static string ControlName(TribeControl control) => control == TribeControl.Human ? "human" : "computer";

        private static TribeControl ParseControl(string name, string path)
        {
            switch (name)
            {
                case "human": return TribeControl.Human;
                case "computer": return TribeControl.Computer;
                default: throw new ContentFormatException(path, "unknown tribe control \"" + name + "\"");
            }
        }

        // ------------------------------------------------------------------ writing helpers

        private static BJValue HeightsToBinary(TerrainHeights heights)
        {
            ReadOnlySpan<ushort> values = heights.Values;
            var bytes = new byte[values.Length * 2];
            for (int i = 0; i < values.Length; i++)
            {
                bytes[i * 2] = (byte)values[i];
                bytes[(i * 2) + 1] = (byte)(values[i] >> 8);
            }

            return BJValue.FromBinary(bytes);
        }

        private static BJObject TribeToDom(LevelTribe tribe)
        {
            var dom = new BJObject();
            dom.Add("id", (int)tribe.Id.Raw);
            dom.Add("control", ControlName(tribe.Control));
            dom.Add("start", PointToDom(tribe.StartPosition));
            var alliances = new BJArray();
            for (int index = 0; index < TribeId.MaxTribes; index++)
            {
                if ((tribe.AllianceMask & (1u << index)) != 0)
                {
                    alliances.Add(index + 1);
                }
            }

            dom.Add("alliances", alliances);
            ScriptRefCodec.AddList(dom, "scripts", tribe.Scripts);
            if (tribe.Look != null)
            {
                dom.Add("look", LookToDom(tribe.Look));
            }

            if (tribe.Name != null)
            {
                dom.Add("name", tribe.Name);
            }

            if (tribe.Posts.Count > 0)
            {
                var posts = new BJArray(tribe.Posts.Count);
                for (int i = 0; i < tribe.Posts.Count; i++)
                {
                    posts.Add(PostToDom(tribe.Posts[i]));
                }

                dom.Add("posts", posts);
            }

            LevelTribeRules rules = tribe.Rules;
            if (rules != null)
            {
                if (rules.Availability != null)
                {
                    dom.Add("availability", AvailabilityToDom(rules.Availability));
                }

                if (rules.StartMana.HasValue)
                {
                    dom.Add("startMana", rules.StartMana.Value);
                }

                if (rules.ShamanLives.HasValue)
                {
                    dom.Add("shamanLives", rules.ShamanLives.Value);
                }

                if (rules.IncomePercent != 100)
                {
                    dom.Add("income", rules.IncomePercent);
                }

                if (rules.MaxPopulation.HasValue)
                {
                    dom.Add("maxPopulation", rules.MaxPopulation.Value);
                }

                if (rules.MaxBuildings.HasValue)
                {
                    dom.Add("maxBuildings", rules.MaxBuildings.Value);
                }
            }

            return dom;
        }

        private static BJObject AvailabilityToDom(LevelAvailability availability)
        {
            var dom = new BJObject();
            dom.Add("spells", StringsToDom(availability.Spells));
            dom.Add("buildings", StringsToDom(availability.Buildings));
            if (availability.ChargingAtStart != null)
            {
                dom.Add("chargingAtStart", StringsToDom(availability.ChargingAtStart));
            }

            return dom;
        }

        private static LevelAvailability AvailabilityFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, AvailabilityKeys);
            string[] spells = ReadStrings(dom, "spells", path);
            string[] buildings = ReadStrings(dom, "buildings", path);
            string[] charging = dom.TryGetValue("chargingAtStart", out _) ? ReadStrings(dom, "chargingAtStart", path) : null;
            return Wrap(path, () => new LevelAvailability(spells, buildings, charging));
        }

        private static BJObject PostToDom(LevelPost post)
        {
            var dom = new BJObject();
            dom.Add("kind", post.Kind == LevelPostKind.Patrol ? "patrol" : "guard");
            dom.Add("cell", CellToDom(post.Cell));
            if (post.Kind == LevelPostKind.Patrol)
            {
                dom.Add("to", CellToDom(post.To));
            }

            if (post.Warriors > 0)
            {
                dom.Add("warriors", post.Warriors);
            }

            if (post.Firewarriors > 0)
            {
                dom.Add("firewarriors", post.Firewarriors);
            }

            if (post.Mode != LevelPostMode.Keep)
            {
                dom.Add("mode", PostModeName(post.Mode));
            }

            if (post.Relevance >= 0)
            {
                dom.Add("relevance", post.Relevance);
            }

            if (post.Locked)
            {
                dom.Add("locked", true);
            }

            return dom;
        }

        private static string PostModeName(LevelPostMode mode) => mode == LevelPostMode.Auto ? "auto" : mode == LevelPostMode.Once ? "once" : "keep";

        private static LevelPost PostFromDom(BJObject dom, string path, ContentTrust trust, int side)
        {
            DomFields.CheckKeys(dom, path, trust, PostKeys);
            string kindName = DomFields.RequiredString(dom, "kind", path);
            LevelPostKind kind;
            switch (kindName)
            {
                case "guard": kind = LevelPostKind.Guard; break;
                case "patrol": kind = LevelPostKind.Patrol; break;
                default: throw new ContentFormatException(DomFields.Path(path, "kind"), "unknown post kind '" + kindName + "' (guard, patrol)");
            }

            CellCoord cell = CellFromDom(DomFields.Required(dom, "cell", path), DomFields.Path(path, "cell"), side);
            CellCoord to = cell;
            if (kind == LevelPostKind.Patrol)
            {
                to = CellFromDom(DomFields.Required(dom, "to", path), DomFields.Path(path, "to"), side);
            }

            string modeName = DomFields.OptionalString(dom, "mode", path, "keep");
            LevelPostMode mode;
            switch (modeName)
            {
                case "keep": mode = LevelPostMode.Keep; break;
                case "once": mode = LevelPostMode.Once; break;
                case "auto": mode = LevelPostMode.Auto; break;
                default: throw new ContentFormatException(DomFields.Path(path, "mode"), "unknown post mode '" + modeName + "' (keep, once, auto)");
            }

            int warriors = DomFields.OptionalInt(dom, "warriors", path, 0, 0, LevelPost.MaxUnits);
            int fire = DomFields.OptionalInt(dom, "firewarriors", path, 0, 0, LevelPost.MaxUnits);
            int relevance = DomFields.OptionalInt(dom, "relevance", path, -1, 0, 100);
            bool locked = DomFields.OptionalBool(dom, "locked", path, false);
            return Wrap(path, () => new LevelPost(kind, cell, to, warriors, fire, mode, relevance, locked));
        }

        private static BJObject PlacementToDom(LevelPlacement placement)
        {
            var dom = new BJObject();
            dom.Add("kind", KindName(placement.Kind));
            dom.Add("def", placement.DefinitionId);
            dom.Add("owner", (int)placement.Owner.Raw);
            AddPoint(dom, placement.Position);
            dom.Add("heading", placement.Heading.Steps);
            if (placement.Variant != 0)
            {
                dom.Add("variant", placement.Variant);
            }

            if (placement.Target.HasValue)
            {
                dom.Add("target", PointToDom(placement.Target.Value));
            }

            if (!placement.Script.IsNone)
            {
                dom.Add("script", ScriptRefCodec.ToDom(placement.Script));
            }

            return dom;
        }

        private static BJObject TriggerToDom(LevelTrigger trigger)
        {
            var dom = new BJObject();
            AddPoint(dom, trigger.Position);
            dom.Add("owner", (int)trigger.Owner.Raw);
            dom.Add("radius", trigger.CellRadius);
            if (trigger.Mode == ConditionMode.Any)
            {
                dom.Add("mode", "any");
            }

            dom.Add("conditions", BJValue.FromArray(DefinitionsSerializer.PieceUsesToDom(trigger.Conditions)));
            TriggerGates gates = trigger.Gates;
            var gatesDom = new BJObject();
            gatesDom.Add("uses", gates.Uses);
            if (gates.ChanceOneIn > 0)
            {
                gatesDom.Add("chance", gates.ChanceOneIn);
            }

            gatesDom.Add("cooldown", gates.CooldownTurns);
            if (gates.Growth > 0)
            {
                gatesDom.Add("growth", gates.Growth);
            }

            if (gates.DelayTurns > 0)
            {
                gatesDom.Add("delay", gates.DelayTurns);
            }

            if (!gates.StartActive)
            {
                gatesDom.Add("startActive", false);
            }

            if (gates.DormantAfterFire)
            {
                gatesDom.Add("dormant", true);
            }

            dom.Add("gates", gatesDom);
            dom.Add("actions", BJValue.FromArray(DefinitionsSerializer.PieceUsesToDom(trigger.Actions)));
            var links = new BJArray(trigger.Links.Count);
            for (int i = 0; i < trigger.Links.Count; i++)
            {
                LevelElementRef link = trigger.Links[i];
                var linkDom = new BJObject();
                linkDom.Add(LinkKeys[(int)link.Kind], link.Index);
                links.Add(linkDom);
            }

            dom.Add("links", links);
            if (trigger.LinkOwner == LinkOwner.FiringTribe)
            {
                dom.Add("linkOwner", "firing-tribe");
            }

            if (trigger.Site >= 0)
            {
                dom.Add("site", trigger.Site);
            }

            if (!trigger.Script.IsNone)
            {
                dom.Add("script", ScriptRefCodec.ToDom(trigger.Script));
            }

            return dom;
        }

        private static void AddPoint(BJObject dom, WorldCoord position)
        {
            dom.Add("x", WholeUnits(position.RawX));
            dom.Add("z", WholeUnits(position.RawZ));
        }

        private static BJObject PointToDom(WorldCoord position)
        {
            var dom = new BJObject();
            AddPoint(dom, position);
            return dom;
        }

        private static int WholeUnits(int raw)
        {
            if ((raw & (WorldCoord.SubUnitsPerUnit - 1)) != 0)
            {
                throw new ArgumentException("level files store whole world units; position " + raw + " (raw) has a fraction");
            }

            return raw >> WorldCoord.SubUnitBits;
        }

        private static BJArray CellToDom(CellCoord cell)
        {
            var array = new BJArray(2);
            array.Add(cell.X);
            array.Add(cell.Z);
            return array;
        }

        internal static BJArray StringsToDom(IReadOnlyList<string> values)
        {
            var array = new BJArray(values.Count);
            for (int i = 0; i < values.Count; i++)
            {
                array.Add(values[i]);
            }

            return array;
        }

        // ------------------------------------------------------------------ reading helpers

        private static MapSize ReadMapSize(BJObject map)
        {
            int size = DomFields.RequiredInt(map, "size", "map");
            if (!MapMetrics.IsSupported(size))
            {
                throw new ContentFormatException("map.size", "a map is 64, 128, 256 or 512 cells per side, got " + size);
            }

            return (MapSize)size;
        }

        private static TerrainHeights ReadHeights(BJObject map, MapSize size)
        {
            BJValue heights = DomFields.Required(map, "heights", "map");
            if (heights.IsArray)
            {
                return HeightRowsCodec.Decode(heights.AsArray(), size, "map.heights");
            }

            if (!heights.IsBinary)
            {
                throw new ContentFormatException("map.heights", "expected rows of text or a binary block");
            }

            ReadOnlySpan<byte> bytes = heights.AsBinary().Span;
            int side = (int)size;
            if (bytes.Length != side * side * 2)
            {
                throw new ContentFormatException("map.heights", "a " + side + " map needs " + (side * side * 2) + " bytes of heights, got " + bytes.Length);
            }

            var values = new ushort[side * side];
            for (int i = 0; i < values.Length; i++)
            {
                int value = bytes[i * 2] | (bytes[(i * 2) + 1] << 8);
                if (value > TerrainHeights.MaxHeight)
                {
                    throw new ContentFormatException("map.heights", "height " + value + " at (" + (i % side) + ", " + (i / side) + ") is above " + TerrainHeights.MaxHeight);
                }

                values[i] = (ushort)value;
            }

            return new TerrainHeights(size, values);
        }

        private static LevelTribe TribeFromDom(BJObject dom, string path, ContentTrust trust, int side)
        {
            DomFields.CheckKeys(dom, path, trust, TribeKeys);
            TribeId id = TribeId.FromRaw(DomFields.RequiredInt(dom, "id", path, 1, TribeId.MaxTribes));
            TribeControl control = ParseControl(DomFields.RequiredString(dom, "control", path), DomFields.Path(path, "control"));
            WorldCoord start = PointFromDom(DomFields.RequiredObject(dom, "start", path), DomFields.Path(path, "start"), trust);
            uint mask = 0;
            BJArray alliances = DomFields.OptionalArray(dom, "alliances", path);
            if (alliances != null)
            {
                for (int i = 0; i < alliances.Count; i++)
                {
                    string allyPath = DomFields.Index(DomFields.Path(path, "alliances"), i);
                    int ally = DomFields.InRange(DomFields.AsInt(alliances[i], allyPath), 1, TribeId.MaxTribes, allyPath);
                    mask |= 1u << (ally - 1);
                }
            }
            else
            {
                mask = 1u << id.Index;
            }

            ScriptRef[] scripts = ScriptRefCodec.OptionalList(dom, "scripts", path, trust);
            BJObject lookDom = DomFields.OptionalObject(dom, "look", path);
            TribeLookOverride look = lookDom == null ? null : LookFromDom(lookDom, DomFields.Path(path, "look"), trust);
            BJArray postsDom = DomFields.OptionalArray(dom, "posts", path);
            var posts = new LevelPost[postsDom?.Count ?? 0];
            for (int i = 0; i < posts.Length; i++)
            {
                string postPath = DomFields.Index(DomFields.Path(path, "posts"), i);
                posts[i] = PostFromDom(DomFields.AsObject(postsDom[i], postPath), postPath, trust, side);
            }

            BJObject availabilityDom = DomFields.OptionalObject(dom, "availability", path);
            LevelAvailability availability = availabilityDom == null ? null : AvailabilityFromDom(availabilityDom, DomFields.Path(path, "availability"), trust);
            int? startMana = dom.TryGetValue("startMana", out _) ? DomFields.RequiredInt(dom, "startMana", path, 0, int.MaxValue) : (int?)null;
            int? lives = dom.TryGetValue("shamanLives", out _)
                ? DomFields.RequiredInt(dom, "shamanLives", path, 1, LevelTribeRules.MaxShamanLives)
                : (int?)null;
            int income = DomFields.OptionalInt(dom, "income", path, 100, LevelTribeRules.MinIncomePercent, LevelTribeRules.MaxIncomePercent);
            int? maxPopulation = dom.TryGetValue("maxPopulation", out _) ? DomFields.RequiredInt(dom, "maxPopulation", path, 0, int.MaxValue) : (int?)null;
            int? maxBuildings = dom.TryGetValue("maxBuildings", out _) ? DomFields.RequiredInt(dom, "maxBuildings", path, 1, int.MaxValue) : (int?)null;
            var rules = new LevelTribeRules(availability, startMana, lives, income, maxPopulation, maxBuildings);
            string name = DomFields.OptionalString(dom, "name", path, null);
            if (name != null && (name.Trim().Length == 0 || name.Length > LevelTribe.MaxNameLength))
            {
                throw new ContentFormatException(DomFields.Path(path, "name"), "a tribe name must be 1-" + LevelTribe.MaxNameLength + " characters, not blank");
            }

            return new LevelTribe(id, control, start, scripts, mask, look, posts, rules, name);
        }

        /// <summary>The DOM of a look override (also used by the skirmish setup).</summary>
        internal static BJObject LookToDom(TribeLookOverride value)
        {
            var look = new BJObject();
            if (value.ColourId != null)
            {
                look.Add("colour", value.ColourId);
            }

            if (value.ShamanDesign.HasValue)
            {
                look.Add("shaman", value.ShamanDesign.Value);
            }

            if (value.BuildingStyle.HasValue)
            {
                look.Add("buildingStyle", value.BuildingStyle.Value);
            }

            return look;
        }

        /// <summary>A look override from its DOM (also used by the skirmish setup).</summary>
        internal static TribeLookOverride LookFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, LookKeys);
            string colour = DomFields.OptionalString(dom, "colour", path, null);
            int? shaman = dom.TryGetValue("shaman", out _)
                ? DomFields.RequiredInt(dom, "shaman", path, 1, TribeLook.ShamanDesigns)
                : (int?)null;
            int? style = dom.TryGetValue("buildingStyle", out _)
                ? DomFields.RequiredInt(dom, "buildingStyle", path, 1, TribeLook.BuildingStyles)
                : (int?)null;
            if (colour != null && colour.Length == 0)
            {
                throw new ContentFormatException(DomFields.Path(path, "colour"), "an empty colour id");
            }

            return new TribeLookOverride(colour, shaman, style);
        }

        private static LevelPlacement PlacementFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, PlacementKeys);
            EntityKind kind = ParseKind(DomFields.RequiredString(dom, "kind", path), DomFields.Path(path, "kind"));
            string definition = DomFields.RequiredString(dom, "def", path);
            TribeId owner = TribeId.FromRaw(DomFields.OptionalInt(dom, "owner", path, 0, 0, TribeId.MaxTribes));
            WorldCoord position = ReadPoint(dom, path);
            Angle heading = Angle.FromSteps(DomFields.OptionalInt(dom, "heading", path, 0, 0, Angle.StepMask));
            int variant = DomFields.OptionalInt(dom, "variant", path, 0, 0, int.MaxValue);
            BJObject targetDom = DomFields.OptionalObject(dom, "target", path);
            WorldCoord? target = targetDom == null ? (WorldCoord?)null : PointFromDom(targetDom, DomFields.Path(path, "target"), trust);
            ScriptRef script = ScriptRefCodec.OptionalField(dom, "script", path, trust);
            return new LevelPlacement(kind, definition, owner, position, heading, variant, target, script);
        }

        private static LevelTrigger TriggerFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, TriggerKeys);
            WorldCoord position = ReadPoint(dom, path);
            TribeId owner = TribeId.FromRaw(DomFields.OptionalInt(dom, "owner", path, 0, 0, TribeId.MaxTribes));
            int radius = DomFields.OptionalInt(dom, "radius", path, 0, 0, 255);
            string mode = DomFields.OptionalString(dom, "mode", path, "all");
            if (mode != "all" && mode != "any")
            {
                throw new ContentFormatException(DomFields.Path(path, "mode"), "expected \"all\" or \"any\"");
            }

            var gates = new TriggerGates(0);
            BJObject gatesDom = DomFields.OptionalObject(dom, "gates", path);
            if (gatesDom != null)
            {
                string gatesPath = DomFields.Path(path, "gates");
                DomFields.CheckKeys(gatesDom, gatesPath, trust, GateKeys);
                gates = new TriggerGates(DomFields.OptionalInt(gatesDom, "uses", gatesPath, 0, 0, 1 << 20), DomFields.OptionalInt(gatesDom, "chance", gatesPath, 0, 0, 1 << 20),
                    DomFields.OptionalInt(gatesDom, "cooldown", gatesPath, 1, 0, 1 << 20), DomFields.OptionalInt(gatesDom, "growth", gatesPath, 0, 0, 1 << 20),
                    DomFields.OptionalInt(gatesDom, "delay", gatesPath, 0, 0, 1 << 20), OptionalBool(gatesDom, "startActive", gatesPath, true),
                    OptionalBool(gatesDom, "dormant", gatesPath, false));
            }

            var links = new List<LevelElementRef>();
            BJArray linksDom = DomFields.OptionalArray(dom, "links", path);
            if (linksDom != null)
            {
                for (int i = 0; i < linksDom.Count; i++)
                {
                    string linkPath = DomFields.Index(DomFields.Path(path, "links"), i);
                    BJObject link = DomFields.AsObject(linksDom[i], linkPath);
                    if (link.Count != 1)
                    {
                        throw new ContentFormatException(linkPath, "a link names exactly one of placement or trigger");
                    }

                    string key = link.KeyAt(0);
                    int kindIndex = Array.IndexOf(LinkKeys, key);
                    if (kindIndex < 0)
                    {
                        throw new ContentFormatException(DomFields.Path(linkPath, key), "unknown link kind");
                    }

                    int index = DomFields.InRange(DomFields.AsInt(link.ValueAt(0), DomFields.Path(linkPath, key)), 0, int.MaxValue, DomFields.Path(linkPath, key));
                    links.Add(new LevelElementRef((LevelElementKind)kindIndex, index));
                }
            }

            string linkOwner = DomFields.OptionalString(dom, "linkOwner", path, "template");
            if (linkOwner != "template" && linkOwner != "firing-tribe")
            {
                throw new ContentFormatException(DomFields.Path(path, "linkOwner"), "expected \"template\" or \"firing-tribe\"");
            }

            ScriptRef script = ScriptRefCodec.OptionalField(dom, "script", path, trust);
            return new LevelTrigger(position, owner, radius, mode == "any" ? ConditionMode.Any : ConditionMode.All,
                DefinitionsSerializer.PieceUsesFromDom(dom, "conditions", path, trust), gates, DefinitionsSerializer.PieceUsesFromDom(dom, "actions", path, trust),
                links, linkOwner == "firing-tribe" ? LinkOwner.FiringTribe : LinkOwner.Template, script,
                DomFields.OptionalInt(dom, "site", path, -1, -1, int.MaxValue));
        }

        private static bool OptionalBool(BJObject dom, string key, string path, bool fallback)
        {
            if (!dom.TryGetValue(key, out BJValue value) || value.IsNull)
            {
                return fallback;
            }

            if (!value.IsBool)
            {
                throw new ContentFormatException(DomFields.Path(path, key), "expected true or false");
            }

            return value.AsBool();
        }

        private static WorldCoord ReadPoint(BJObject dom, string path) =>
            WorldCoord.FromUnits(DomFields.RequiredInt(dom, "x", path, 0, 1 << 20), DomFields.RequiredInt(dom, "z", path, 0, 1 << 20));

        private static WorldCoord PointFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, PointKeys);
            return ReadPoint(dom, path);
        }

        private static CellCoord CellFromDom(in BJValue value, string path, int side)
        {
            BJArray pair = DomFields.AsArray(value, path);
            if (pair.Count != 2)
            {
                throw new ContentFormatException(path, "a cell is [x, z]");
            }

            int x = DomFields.InRange(DomFields.AsInt(pair[0], DomFields.Index(path, 0)), 0, side - 1, DomFields.Index(path, 0));
            int z = DomFields.InRange(DomFields.AsInt(pair[1], DomFields.Index(path, 1)), 0, side - 1, DomFields.Index(path, 1));
            return new CellCoord(x, z);
        }

        private static CellCoord[] ReadCells(BJObject root, string key, int side)
        {
            BJArray array = DomFields.OptionalArray(root, key, string.Empty);
            var cells = new CellCoord[array?.Count ?? 0];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = CellFromDom(array[i], DomFields.Index(key, i), side);
            }

            return cells;
        }

        internal static LevelRules ReadRules(BJObject root)
        {
            BJArray array = DomFields.OptionalArray(root, "rules", string.Empty);
            LevelRules rules = LevelRules.None;
            for (int i = 0; i < (array?.Count ?? 0); i++)
            {
                string path = DomFields.Index("rules", i);
                string name = DomFields.AsString(array[i], path);
                if (!LevelRuleNames.TryParse(name, out LevelRules rule))
                {
                    throw new ContentFormatException(path, "unknown level rule \"" + name + "\"");
                }

                rules |= rule;
            }

            return rules;
        }

        internal static string[] ReadStrings(BJObject dom, string key, string path)
        {
            BJArray array = DomFields.OptionalArray(dom, key, path);
            var values = new string[array?.Count ?? 0];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = DomFields.AsString(array[i], DomFields.Index(DomFields.Path(path, key), i));
            }

            return values;
        }

        /// <summary>Serializes element <paramref name="index"/> of <paramref name="list"/>, naming it in any ArgumentException.</summary>
        private static BJObject Element(string list, int index, Func<BJObject> write)
        {
            try
            {
                return write();
            }
            catch (ArgumentException e)
            {
                throw new ArgumentException(DomFields.Index(list, index) + ": " + e.Message, e);
            }
        }

        /// <summary>Runs a model constructor and turns its ArgumentException into a ContentFormatException at <paramref name="path"/>.</summary>
        private static T Wrap<T>(string path, Func<T> build)
        {
            try
            {
                return build();
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(path, e.Message, e);
            }
        }
    }
}
