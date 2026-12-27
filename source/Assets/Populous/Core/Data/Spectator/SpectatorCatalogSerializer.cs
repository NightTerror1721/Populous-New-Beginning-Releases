using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Spectator
{
    /// <summary>
    /// Reads and writes <see cref="SpectatorCatalog"/> (<c>populous.spectator.director</c> v1, FourCC <c>PSPD</c>):
    /// <c>tuning { … }</c>, <c>camera { … }</c> (<see cref="SpectatorCameraStyle"/>), <c>groups[] { id, halfLifeMs }</c>,
    /// <c>kinds[] { id, group, weight, forced?, feed?, zoom? }</c>,
    /// <c>spells[] { id, weight }</c>, <c>buildings[] { id, factor }</c>. Missing tuning fields take the defaults.
    /// </summary>
    public static class SpectatorCatalogSerializer
    {
        /// <summary>Format version.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.spectator.director";

        /// <summary>Binary container kind.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PSPD");

        private static readonly string[] RootKeys =
            { ContentDocument.FormatKey, ContentDocument.VersionKey, "tuning", "camera", "groups", "kinds", "spells", "buildings" };

        private static readonly string[] CameraKeys =
            { "orbitStepsPerSecond", "nearCells", "nearPanPermille", "zoomPercentPerSecond", "tourZoom", "flybyCellsPerMinute", "flybyBuildings" };

        private static readonly string[] TuningKeys =
        {
            "minScore", "exitScore", "dwellMinMs", "dwellMaxMs", "switchFactor", "switchCost", "manualIdleMs", "tourDwellMs",
            "forcedGapMs", "mergeCells", "maxHotspots", "noveltyMs", "novelty", "maxScore", "feedGapMs",
        };

        private static readonly string[] GroupKeys = { "id", "halfLifeMs" };
        private static readonly string[] KindKeys = { "id", "group", "weight", "forced", "feed", "zoom" };
        private static readonly string[] SpellKeys = { "id", "weight" };
        private static readonly string[] BuildingKeys = { "id", "factor" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(SpectatorCatalog value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            DirectorTuningValues t = value.Tuning.ToValues();
            var tuning = new BJObject();
            int[] numbers = Numbers(t);
            for (int i = 0; i < TuningKeys.Length; i++)
            {
                tuning.Add(TuningKeys[i], numbers[i]);
            }

            root.Add("tuning", tuning);
            SpectatorCameraStyle c = value.Camera;
            var camera = new BJObject();
            int[] style = { c.OrbitStepsPerSecond, c.NearCells, c.NearPanPermille, c.ZoomPercentPerSecond, c.TourZoom, c.FlybyCellsPerMinute, c.FlybyBuildings };
            for (int i = 0; i < CameraKeys.Length; i++)
            {
                camera.Add(CameraKeys[i], style[i]);
            }

            root.Add("camera", camera);
            var groups = new BJArray(value.Groups.Count);
            foreach (InterestGroup group in value.Groups)
            {
                var dom = new BJObject();
                dom.Add("id", group.Id);
                dom.Add("halfLifeMs", group.HalfLifeMs);
                groups.Add(dom);
            }

            root.Add("groups", groups);
            var kinds = new BJArray(value.Kinds.Count);
            foreach (InterestKindRule kind in value.Kinds)
            {
                var dom = new BJObject();
                dom.Add("id", kind.Id);
                dom.Add("group", value.Groups[kind.Group].Id);
                dom.Add("weight", kind.Weight);
                if (kind.Forced)
                {
                    dom.Add("forced", true);
                }

                if (kind.Feed != InterestFeed.New)
                {
                    dom.Add("feed", FeedNames[(int)kind.Feed]);
                }

                if (kind.Zoom != 0)
                {
                    dom.Add("zoom", kind.Zoom);
                }

                kinds.Add(dom);
            }

            root.Add("kinds", kinds);
            root.Add("spells", Weights(value.Spells, "weight"));
            root.Add("buildings", Weights(value.Buildings, "factor"));
            return root;
        }

        /// <summary>Reads a catalog from its DOM.</summary>
        /// <exception cref="ContentFormatException">Malformed content (unknown group, duplicate id, value out of range).</exception>
        public static SpectatorCatalog FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            DirectorTuning tuning = ReadTuning(DomFields.OptionalObject(root, "tuning", string.Empty), trust);

            var groups = new List<InterestGroup>();
            var groupIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            BJArray array = DomFields.OptionalArray(root, "groups", string.Empty);
            for (int i = 0; array != null && i < array.Count; i++)
            {
                string path = DomFields.Index("groups", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, GroupKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (!groupIndex.TryAdd(id, groups.Count))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate group \"" + id + "\"");
                }

                groups.Add(new InterestGroup(id, DomFields.RequiredInt(dom, "halfLifeMs", path, 1, 3600000)));
            }

            var kinds = new List<InterestKindRule>();
            var kindIds = new HashSet<string>(StringComparer.Ordinal);
            array = DomFields.OptionalArray(root, "kinds", string.Empty);
            for (int i = 0; array != null && i < array.Count; i++)
            {
                string path = DomFields.Index("kinds", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, KindKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (!kindIds.Add(id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate kind \"" + id + "\"");
                }

                string group = DomFields.RequiredString(dom, "group", path);
                if (!groupIndex.TryGetValue(group, out int g))
                {
                    throw new ContentFormatException(DomFields.Path(path, "group"), "unknown group \"" + group + "\"");
                }

                kinds.Add(new InterestKindRule(id, g, DomFields.RequiredInt(dom, "weight", path, 0, 1000000),
                    DomFields.OptionalBool(dom, "forced", path, false), ReadFeed(dom, path), DomFields.OptionalInt(dom, "zoom", path, 0, -100, 100)));
            }

            return new SpectatorCatalog(tuning, groups, kinds, ReadWeights(root, "spells", "weight", SpellKeys, trust),
                ReadWeights(root, "buildings", "factor", BuildingKeys, trust), ReadCamera(DomFields.OptionalObject(root, "camera", string.Empty), trust));
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(SpectatorCatalog value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static SpectatorCatalog FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked container.</summary>
        public static byte[] ToBinary(SpectatorCatalog value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked container.</summary>
        public static SpectatorCatalog FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        private static int[] Numbers(in DirectorTuningValues t) => new[]
        {
            t.MinScore, t.ExitScore, t.DwellMinMs, t.DwellMaxMs, t.SwitchFactor, t.SwitchCost, t.ManualIdleMs, t.TourDwellMs,
            t.ForcedGapMs, t.MergeCells, t.MaxHotspots, t.NoveltyMs, t.Novelty, t.MaxScore, t.FeedGapMs,
        };

        // InterestFeed by value: "new" (the default, not written), "always", "never".
        private static readonly string[] FeedNames = { "new", "always", "never" };

        private static InterestFeed ReadFeed(BJObject dom, string path)
        {
            string name = DomFields.OptionalString(dom, "feed", path, null);
            if (name == null)
            {
                return InterestFeed.New;
            }

            int i = Array.IndexOf(FeedNames, name);
            if (i < 0)
            {
                throw new ContentFormatException(DomFields.Path(path, "feed"), "unknown feed rule \"" + name + "\" (new, always, never)");
            }

            return (InterestFeed)i;
        }

        // Missing fields take the shipped style's values.
        private static SpectatorCameraStyle ReadCamera(BJObject dom, ContentTrust trust)
        {
            SpectatorCameraStyle d = SpectatorCameraStyle.Default;
            if (dom == null)
            {
                return d;
            }

            const string path = "camera";
            DomFields.CheckKeys(dom, path, trust, CameraKeys);
            return new SpectatorCameraStyle(
                DomFields.OptionalInt(dom, "orbitStepsPerSecond", path, d.OrbitStepsPerSecond, 0, 256),
                DomFields.OptionalInt(dom, "nearCells", path, d.NearCells, 0, 256),
                DomFields.OptionalInt(dom, "nearPanPermille", path, d.NearPanPermille, 50, 1000),
                DomFields.OptionalInt(dom, "zoomPercentPerSecond", path, d.ZoomPercentPerSecond, 1, 200),
                DomFields.OptionalInt(dom, "tourZoom", path, d.TourZoom, -100, 100),
                DomFields.OptionalInt(dom, "flybyCellsPerMinute", path, d.FlybyCellsPerMinute, 0, 1920),
                DomFields.OptionalInt(dom, "flybyBuildings", path, d.FlybyBuildings, 0, 64));
        }

        private static DirectorTuning ReadTuning(BJObject dom, ContentTrust trust)
        {
            if (dom == null)
            {
                return DirectorTuning.Default;
            }

            const string path = "tuning";
            DomFields.CheckKeys(dom, path, trust, TuningKeys);
            int[] n = Numbers(DirectorTuning.Default.ToValues());
            for (int i = 0; i < TuningKeys.Length; i++)
            {
                n[i] = DomFields.OptionalInt(dom, TuningKeys[i], path, n[i]);
            }

            var values = new DirectorTuningValues
            {
                MinScore = n[0], ExitScore = n[1], DwellMinMs = n[2], DwellMaxMs = n[3], SwitchFactor = n[4], SwitchCost = n[5],
                ManualIdleMs = n[6], TourDwellMs = n[7], ForcedGapMs = n[8], MergeCells = n[9], MaxHotspots = n[10],
                NoveltyMs = n[11], Novelty = n[12], MaxScore = n[13], FeedGapMs = n[14],
            };
            try
            {
                return new DirectorTuning(values);
            }
            catch (ArgumentOutOfRangeException e)
            {
                throw new ContentFormatException(path, e.Message, e);
            }
        }

        private static BJArray Weights(IReadOnlyList<InterestWeight> list, string key)
        {
            var array = new BJArray(list.Count);
            foreach (InterestWeight entry in list)
            {
                var dom = new BJObject();
                dom.Add("id", entry.Id);
                dom.Add(key, entry.Value);
                array.Add(dom);
            }

            return array;
        }

        private static List<InterestWeight> ReadWeights(BJObject root, string name, string key, string[] keys, ContentTrust trust)
        {
            var list = new List<InterestWeight>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            BJArray array = DomFields.OptionalArray(root, name, string.Empty);
            for (int i = 0; array != null && i < array.Count; i++)
            {
                string path = DomFields.Index(name, i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, keys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (!seen.Add(id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate id \"" + id + "\"");
                }

                list.Add(new InterestWeight(id, DomFields.RequiredInt(dom, key, path, 0, 1000000)));
            }

            return list;
        }
    }
}
