using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.AI
{
    /// <summary>
    /// Reads and writes <see cref="AiOpeningCatalog"/> (<c>populous.ai.openings</c> v1, FourCC <c>PAIO</c>): optional <c>styles[]</c>
    /// (names; style k = styles[k - 1]) and <c>openings[]</c> of <c>{ id, style?, tags[], steps[] }</c>, a step <c>{ until { huts, trainingBuildings, soldiers, people }, set[] { id, value } }</c>.
    /// Parameter ids are checked against the parameter catalog when the AI starts, not here.
    /// </summary>
    public static class AiOpeningCatalogSerializer
    {
        /// <summary>Format version.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ai.openings";

        /// <summary>Most settings one step may hold.</summary>
        public const int MaxSettings = 16;

        /// <summary>Binary container kind.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PAIO");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "styles", "openings" };
        private static readonly string[] OpeningKeys = { "id", "style", "tags", "steps", "doc" };
        private static readonly string[] StepKeys = { "until", "set" };
        private static readonly string[] UntilKeys = { "huts", "trainingBuildings", "soldiers", "people" };
        private static readonly string[] SettingKeys = { "id", "value" };
        private static readonly string[] TagNames = { "close-enemy", "island", "low-wood", "no-buildings" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(AiOpeningCatalog value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            if (value.StyleCount > 0)
            {
                var styles = new BJArray(value.StyleCount);
                for (int k = 1; k <= value.StyleCount; k++)
                {
                    styles.Add(value.StyleAt(k));
                }

                root.Add("styles", styles);
            }

            var openings = new BJArray(value.Count);
            for (int i = 0; i < value.Count; i++)
            {
                AiOpening opening = value[i];
                var dom = new BJObject();
                dom.Add("id", opening.Id);
                if (opening.Doc.Length > 0)
                {
                    dom.Add("doc", opening.Doc);
                }

                if (opening.Style > 0)
                {
                    dom.Add("style", value.StyleAt(opening.Style));
                }

                var tags = new BJArray();
                for (int t = 0; t < TagNames.Length; t++)
                {
                    if (((int)opening.Tags & (1 << t)) != 0)
                    {
                        tags.Add(TagNames[t]);
                    }
                }

                dom.Add("tags", tags);
                var steps = new BJArray(opening.Steps.Count);
                for (int s = 0; s < opening.Steps.Count; s++)
                {
                    steps.Add(StepToDom(opening.Steps[s]));
                }

                dom.Add("steps", steps);
                openings.Add(dom);
            }

            root.Add("openings", openings);
            return root;
        }

        /// <summary>Reads a catalog from its DOM.</summary>
        /// <exception cref="ContentFormatException">Malformed content.</exception>
        public static AiOpeningCatalog FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            List<string> styles = ReadStyles(root);
            BJArray array = DomFields.RequiredArray(root, "openings", string.Empty);
            var list = new List<AiOpening>(array.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("openings", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, OpeningKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (!seen.Add(id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate opening \"" + id + "\"");
                }

                string style = DomFields.OptionalString(dom, "style", path, null);
                int styleIndex = style == null ? 0 : styles.IndexOf(style) + 1;
                if (style != null && styleIndex == 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, "style"), "style \"" + style + "\" is not in styles[]");
                }

                list.Add(new AiOpening(id, ReadTags(dom, path), ReadSteps(dom, path, trust), DomFields.OptionalString(dom, "doc", path, null), styleIndex));
            }

            return new AiOpeningCatalog(list, styles);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(AiOpeningCatalog value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static AiOpeningCatalog FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked container.</summary>
        public static byte[] ToBinary(AiOpeningCatalog value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked container.</summary>
        public static AiOpeningCatalog FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        private static BJObject StepToDom(AiOpeningStep step)
        {
            var dom = new BJObject();
            var until = new BJObject();
            AddIfSet(until, "huts", step.Huts);
            AddIfSet(until, "trainingBuildings", step.TrainingBuildings);
            AddIfSet(until, "soldiers", step.Soldiers);
            AddIfSet(until, "people", step.People);
            dom.Add("until", until);
            var set = new BJArray(step.Settings.Count);
            for (int i = 0; i < step.Settings.Count; i++)
            {
                var s = new BJObject();
                s.Add("id", step.Settings[i].Id);
                s.Add("value", step.Settings[i].Value);
                set.Add(s);
            }

            dom.Add("set", set);
            return dom;
        }

        private static void AddIfSet(BJObject dom, string key, int value)
        {
            if (value > 0)
            {
                dom.Add(key, value);
            }
        }

        private static List<string> ReadStyles(BJObject root)
        {
            BJArray array = DomFields.OptionalArray(root, "styles", string.Empty);
            var styles = new List<string>(array?.Count ?? 0);
            for (int i = 0; array != null && i < array.Count; i++)
            {
                string path = DomFields.Index("styles", i);
                string name = DomFields.AsString(array[i], path);
                if (name.Length == 0 || styles.Contains(name))
                {
                    throw new ContentFormatException(path, "empty or duplicate style \"" + name + "\"");
                }

                styles.Add(name);
            }

            return styles;
        }

        private static AiOpeningTags ReadTags(BJObject dom, string path)
        {
            BJArray tags = DomFields.OptionalArray(dom, "tags", path);
            int flags = 0;
            for (int t = 0; tags != null && t < tags.Count; t++)
            {
                string tagPath = DomFields.Index(DomFields.Path(path, "tags"), t);
                int index = Array.IndexOf(TagNames, DomFields.AsString(tags[t], tagPath));
                if (index < 0)
                {
                    throw new ContentFormatException(tagPath, "expected " + string.Join(", ", TagNames));
                }

                flags |= 1 << index;
            }

            return (AiOpeningTags)flags;
        }

        private static List<AiOpeningStep> ReadSteps(BJObject dom, string path, ContentTrust trust)
        {
            BJArray steps = DomFields.RequiredArray(dom, "steps", path);
            if (steps.Count == 0)
            {
                throw new ContentFormatException(DomFields.Path(path, "steps"), "an opening needs at least one step");
            }
            var list = new List<AiOpeningStep>(steps.Count);
            for (int s = 0; s < steps.Count; s++)
            {
                string stepPath = DomFields.Index(DomFields.Path(path, "steps"), s);
                BJObject step = DomFields.AsObject(steps[s], stepPath);
                DomFields.CheckKeys(step, stepPath, trust, StepKeys);
                BJObject until = DomFields.OptionalObject(step, "until", stepPath);
                string untilPath = DomFields.Path(stepPath, "until");
                int huts = 0;
                int training = 0;
                int soldiers = 0;
                int people = 0;
                if (until != null)
                {
                    DomFields.CheckKeys(until, untilPath, trust, UntilKeys);
                    huts = DomFields.OptionalInt(until, "huts", untilPath, 0, 0, 1000);
                    training = DomFields.OptionalInt(until, "trainingBuildings", untilPath, 0, 0, 1000);
                    soldiers = DomFields.OptionalInt(until, "soldiers", untilPath, 0, 0, 100000);
                    people = DomFields.OptionalInt(until, "people", untilPath, 0, 0, 100000);
                }

                BJArray set = DomFields.OptionalArray(step, "set", stepPath);
                if (set != null && set.Count > MaxSettings)
                {
                    throw new ContentFormatException(DomFields.Path(stepPath, "set"), "at most " + MaxSettings + " settings per step");
                }
                var settings = new List<AiOpeningSetting>();
                for (int i = 0; set != null && i < set.Count; i++)
                {
                    string setPath = DomFields.Index(DomFields.Path(stepPath, "set"), i);
                    BJObject setting = DomFields.AsObject(set[i], setPath);
                    DomFields.CheckKeys(setting, setPath, trust, SettingKeys);
                    settings.Add(new AiOpeningSetting(DomFields.RequiredString(setting, "id", setPath), DomFields.RequiredInt(setting, "value", setPath)));
                }

                list.Add(new AiOpeningStep(huts, training, soldiers, people, settings));
            }

            return list;
        }
    }
}
