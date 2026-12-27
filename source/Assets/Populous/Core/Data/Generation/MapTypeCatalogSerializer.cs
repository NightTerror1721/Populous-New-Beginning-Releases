using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Reads and writes <see cref="MapTypeCatalog"/> (<c>populous.generation.maptypes</c> v1, FourCC <c>PGMT</c>):
    /// <c>types[]</c> of <c>{ id, algorithm, family: terrain|torus|centre, land, slopes: gentle|normal|steep, worldGroup,
    /// trees (‰), layout?, ring? (‰), latticeB?, heads?, footReachable?, oasisForest? }</c> and <c>worldGroups[]</c> of
    /// <c>{ id, worlds[] }</c>; optional <c>headsAuto { costLow, costHigh, people [min, max], seconds [min, max], power { spell: ‰ } }</c>
    /// (absent = <see cref="HeadAutoRules.Default"/>).
    /// </summary>
    public static class MapTypeCatalogSerializer
    {
        /// <summary>Format version.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.generation.maptypes";

        /// <summary>Binary container kind.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PGMT");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "types", "worldGroups", "headsAuto" };
        private static readonly string[] HeadAutoKeys = { "costLow", "costHigh", "people", "seconds", "power" };
        private static readonly string[] TypeKeys =
        {
            "id", "algorithm", "family", "land", "slopes", "worldGroup", "trees", "layout", "ring", "latticeB", "heads",
            "footReachable", "oasisForest",
        };

        private static readonly string[] GroupKeys = { "id", "worlds" };
        private static readonly string[] FamilyNames = { "terrain", "torus", "centre" };
        private static readonly string[] LayoutNames = { "auto", "lattice", "ring", "rows", "search" };
        private static readonly string[] SlopeNames = { "gentle", "normal", "steep" };
        private static readonly string[] HeadNames = { "contested", "heights", "onePerTribe", "centre" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(MapTypeCatalog value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var types = new BJArray(value.Types.Count);
            for (int i = 0; i < value.Types.Count; i++)
            {
                MapTypeDefinition t = value.Types[i];
                var dom = new BJObject();
                dom.Add("id", t.Id);
                dom.Add("algorithm", t.Algorithm);
                dom.Add("family", FamilyNames[(int)t.Family]);
                dom.Add("land", t.DefaultLand);
                dom.Add("slopes", SlopeNames[(int)t.Slopes]);
                dom.Add("worldGroup", t.WorldGroup);
                dom.Add("trees", t.TreeFactor);
                if (t.Layout != StartLayout.Auto)
                {
                    dom.Add("layout", LayoutNames[(int)t.Layout]);
                }

                if (t.RingPermille != 0)
                {
                    dom.Add("ring", t.RingPermille);
                }

                if (t.LatticeB != 0)
                {
                    dom.Add("latticeB", t.LatticeB);
                }

                if (t.Heads.HasValue)
                {
                    dom.Add("heads", HeadNames[(int)t.Heads.Value]);
                }

                if (!t.FootReachable)
                {
                    dom.Add("footReachable", false);
                }

                if (t.OasisForest)
                {
                    dom.Add("oasisForest", true);
                }

                types.Add(dom);
            }

            root.Add("types", types);
            var groups = new BJArray(value.WorldGroups.Count);
            for (int i = 0; i < value.WorldGroups.Count; i++)
            {
                var dom = new BJObject();
                dom.Add("id", value.WorldGroups[i].Id);
                var worlds = new BJArray(value.WorldGroups[i].Worlds.Count);
                for (int w = 0; w < value.WorldGroups[i].Worlds.Count; w++)
                {
                    worlds.Add(value.WorldGroups[i].Worlds[w]);
                }

                dom.Add("worlds", worlds);
                groups.Add(dom);
            }

            root.Add("worldGroups", groups);
            HeadAutoRules rules = value.HeadAuto;
            var auto = new BJObject();
            auto.Add("costLow", rules.CostLow);
            auto.Add("costHigh", rules.CostHigh);
            auto.Add("people", Pair(rules.MinPeople, rules.MaxPeople));
            auto.Add("seconds", Pair(rules.MinSeconds, rules.MaxSeconds));
            var power = new BJObject();
            var ids = new List<string>(rules.Power.Keys);
            ids.Sort(StringComparer.Ordinal);
            for (int i = 0; i < ids.Count; i++)
            {
                power.Add(ids[i], rules.Power[ids[i]]);
            }

            auto.Add("power", power);
            root.Add("headsAuto", auto);
            return root;
        }

        /// <summary>Reads a catalog from its DOM.</summary>
        /// <exception cref="ContentFormatException">Malformed content.</exception>
        public static MapTypeCatalog FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray groupArray = DomFields.RequiredArray(root, "worldGroups", string.Empty);
            var groups = new List<WorldGroup>(groupArray.Count);
            var groupIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < groupArray.Count; i++)
            {
                string path = DomFields.Index("worldGroups", i);
                BJObject dom = DomFields.AsObject(groupArray[i], path);
                DomFields.CheckKeys(dom, path, trust, GroupKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (!groupIds.Add(id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate world group \"" + id + "\"");
                }

                string worldsPath = DomFields.Path(path, "worlds");
                BJArray worldArray = DomFields.RequiredArray(dom, "worlds", path);
                if (worldArray.Count == 0)
                {
                    throw new ContentFormatException(worldsPath, "a world group needs worlds");
                }

                var worlds = new List<string>(worldArray.Count);
                for (int w = 0; w < worldArray.Count; w++)
                {
                    worlds.Add(DomFields.AsString(worldArray[w], DomFields.Index(worldsPath, w)));
                }

                groups.Add(new WorldGroup(id, worlds));
            }

            BJArray typeArray = DomFields.RequiredArray(root, "types", string.Empty);
            if (typeArray.Count == 0)
            {
                throw new ContentFormatException("types", "a catalog needs map types");
            }

            var types = new List<MapTypeDefinition>(typeArray.Count);
            var typeIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < typeArray.Count; i++)
            {
                string path = DomFields.Index("types", i);
                BJObject dom = DomFields.AsObject(typeArray[i], path);
                DomFields.CheckKeys(dom, path, trust, TypeKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (!typeIds.Add(id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate map type \"" + id + "\"");
                }

                string algorithm = DomFields.RequiredString(dom, "algorithm", path);
                if (!MapTypeAlgorithms.IsKnown(algorithm))
                {
                    throw new ContentFormatException(DomFields.Path(path, "algorithm"), "unknown algorithm \"" + algorithm + "\"");
                }

                string group = DomFields.RequiredString(dom, "worldGroup", path);
                if (!groupIds.Contains(group))
                {
                    throw new ContentFormatException(DomFields.Path(path, "worldGroup"), "unknown world group \"" + group + "\"");
                }

                string heads = DomFields.OptionalString(dom, "heads", path, null);
                types.Add(new MapTypeDefinition(
                    id,
                    algorithm,
                    (MapTypeFamily)Name(dom, "family", path, FamilyNames, null),
                    (StartLayout)Name(dom, "layout", path, LayoutNames, "auto"),
                    DomFields.RequiredInt(dom, "land", path, MapTypeDefinition.MinLand, MapTypeDefinition.MaxLand),
                    (SlopeProfile)Name(dom, "slopes", path, SlopeNames, null),
                    group,
                    DomFields.RequiredInt(dom, "trees", path, 0, 5000),
                    DomFields.OptionalInt(dom, "ring", path, 0, 0, 500),
                    DomFields.OptionalInt(dom, "latticeB", path, 0, 0, 7),
                    heads == null ? (HeadPlacement?)null : (HeadPlacement)Name(dom, "heads", path, HeadNames, null),
                    DomFields.OptionalBool(dom, "footReachable", path, true),
                    DomFields.OptionalBool(dom, "oasisForest", path, false)));
            }

            BJObject autoDom = DomFields.OptionalObject(root, "headsAuto", string.Empty);
            return new MapTypeCatalog(types, groups, autoDom == null ? null : HeadAutoFromDom(autoDom, trust));
        }

        private static HeadAutoRules HeadAutoFromDom(BJObject dom, ContentTrust trust)
        {
            const string path = "headsAuto";
            DomFields.CheckKeys(dom, path, trust, HeadAutoKeys);
            HeadAutoRules d = HeadAutoRules.Default;
            (int minPeople, int maxPeople) = ReadPair(dom, "people", path, d.MinPeople, d.MaxPeople);
            (int minSeconds, int maxSeconds) = ReadPair(dom, "seconds", path, d.MinSeconds, d.MaxSeconds);
            var power = new Dictionary<string, int>(StringComparer.Ordinal);
            BJObject powerDom = DomFields.OptionalObject(dom, "power", path);
            if (powerDom == null)
            {
                foreach (KeyValuePair<string, int> pair in d.Power)
                {
                    power[pair.Key] = pair.Value;
                }
            }
            else
            {
                foreach (KeyValuePair<string, BJValue> pair in powerDom)
                {
                    power[pair.Key] = DomFields.AsInt(pair.Value, DomFields.Path(DomFields.Path(path, "power"), pair.Key));
                }
            }

            try
            {
                return new HeadAutoRules(DomFields.OptionalInt(dom, "costLow", path, d.CostLow),
                    DomFields.OptionalInt(dom, "costHigh", path, d.CostHigh), minPeople, maxPeople, minSeconds, maxSeconds, power);
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(path, e.Message);
            }
        }

        private static BJArray Pair(int min, int max)
        {
            var array = new BJArray(2);
            array.Add(min);
            array.Add(max);
            return array;
        }

        private static (int Min, int Max) ReadPair(BJObject dom, string key, string path, int min, int max)
        {
            BJArray array = DomFields.OptionalArray(dom, key, path);
            if (array == null)
            {
                return (min, max);
            }

            string at = DomFields.Path(path, key);
            if (array.Count != 2)
            {
                throw new ContentFormatException(at, "expected [min, max]");
            }

            return (DomFields.AsInt(array[0], DomFields.Index(at, 0)), DomFields.AsInt(array[1], DomFields.Index(at, 1)));
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(MapTypeCatalog value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static MapTypeCatalog FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked container.</summary>
        public static byte[] ToBinary(MapTypeCatalog value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked container.</summary>
        public static MapTypeCatalog FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        // An enum stored as one of `names`; `fallback` null = required.
        private static int Name(BJObject dom, string key, string path, string[] names, string fallback)
        {
            string text = fallback == null ? DomFields.RequiredString(dom, key, path) : DomFields.OptionalString(dom, key, path, fallback);
            int index = Array.IndexOf(names, text);
            if (index < 0)
            {
                throw new ContentFormatException(DomFields.Path(path, key), "expected " + string.Join(", ", names));
            }

            return index;
        }
    }
}
