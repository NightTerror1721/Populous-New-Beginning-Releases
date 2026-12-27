using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Skirmish
{
    /// <summary>
    /// The quick start-possession choices of the skirmish screen (plan F19.6 §9.3, <c>Content/Generation/start-presets.json</c>,
    /// moddable, in screen order). Format <c>populous.skirmish.startpresets</c> v1 (FourCC <c>PSTP</c>): <c>presets[]</c> of
    /// <c>{ id, units? { kind: n }, buildings? { kind: n } }</c>; the id <c>map</c> = the map's own possessions.
    /// </summary>
    public sealed class StartPresets
    {
        /// <summary>Format version.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.skirmish.startpresets";

        /// <summary>Binary container kind.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PSTP");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "presets" };
        private static readonly string[] PresetKeys = { "id", "units", "buildings" };
        private readonly StartPossessions[] _presets;

        /// <summary>Presets in screen order.</summary>
        /// <exception cref="ArgumentException">None, a duplicate id or the reserved id <c>custom</c>.</exception>
        public StartPresets(IReadOnlyList<StartPossessions> presets)
        {
            if (presets == null || presets.Count == 0)
            {
                throw new ArgumentException("start presets need at least one", nameof(presets));
            }

            _presets = new StartPossessions[presets.Count];
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < presets.Count; i++)
            {
                StartPossessions p = presets[i] ?? throw new ArgumentException("null preset", nameof(presets));
                if (p.Preset == StartPossessions.CustomId || !seen.Add(p.Preset))
                {
                    throw new ArgumentException("preset id \"" + p.Preset + "\" reserved or repeated", nameof(presets));
                }

                _presets[i] = p;
            }
        }

        /// <summary>
        /// The shipped presets (plan §9.3): map; classic 8 braves + hut; small 6 braves; medium 10 braves + hut; village 12 braves,
        /// 3 huts, a tower; army 10 braves, 6 warriors, 4 firewarriors, 2 preachers, 2 huts and the three training buildings.
        /// </summary>
        public static StartPresets Default { get; } = new StartPresets(new[]
        {
            StartPossessions.Map,
            StartPossessions.Of("classic", new[] { ("brave", 8) }, new[] { ("hut", 1) }),
            StartPossessions.Of("small", new[] { ("brave", 6) }, null),
            StartPossessions.Of("medium", new[] { ("brave", 10) }, new[] { ("hut", 1) }),
            StartPossessions.Of("village", new[] { ("brave", 12) }, new[] { ("hut", 3), ("tower", 1) }),
            StartPossessions.Of("army", new[] { ("brave", 10), ("warrior", 6), ("firewarrior", 4), ("preacher", 2) },
                new[] { ("hut", 2), ("warrior-training", 1), ("firewarrior-training", 1), ("temple", 1) }),
        });

        /// <summary>The presets.</summary>
        public IReadOnlyList<StartPossessions> All => _presets;

        /// <summary>The preset <paramref name="id"/>, or null.</summary>
        public StartPossessions Find(string id)
        {
            for (int i = 0; i < _presets.Length; i++)
            {
                if (string.Equals(_presets[i].Preset, id, StringComparison.Ordinal))
                {
                    return _presets[i];
                }
            }

            return null;
        }

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(StartPresets value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var presets = new BJArray(value._presets.Length);
            foreach (StartPossessions p in value._presets)
            {
                presets.Add(PossessionsToDom(p));
            }

            root.Add("presets", presets);
            return root;
        }

        /// <summary>The DOM of one set of possessions: <c>{ id, units, buildings }</c> (counts &gt; 0 only; no counts for map).</summary>
        public static BJObject PossessionsToDom(StartPossessions p)
        {
            var dom = new BJObject();
            dom.Add("id", p.Preset);
            if (!p.MapDefault)
            {
                var units = new BJObject();
                for (int k = 0; k < StartPossessions.UnitKinds.Count; k++)
                {
                    if (p.UnitAt(k) > 0)
                    {
                        units.Add(StartPossessions.UnitKinds[k], p.UnitAt(k));
                    }
                }

                var buildings = new BJObject();
                for (int k = 0; k < StartPossessions.BuildingKinds.Count; k++)
                {
                    if (p.BuildingAt(k) > 0)
                    {
                        buildings.Add(StartPossessions.BuildingKinds[k], p.BuildingAt(k));
                    }
                }

                dom.Add("units", units);
                dom.Add("buildings", buildings);
            }

            return dom;
        }

        /// <summary>Reads one set of possessions written by <see cref="PossessionsToDom"/>.</summary>
        /// <exception cref="ContentFormatException">Malformed content.</exception>
        public static StartPossessions PossessionsFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, PresetKeys);
            string id = DomFields.RequiredString(dom, "id", path);
            if (id == StartPossessions.MapId)
            {
                return StartPossessions.Map;
            }

            try
            {
                return StartPossessions.Of(id, Counts(dom, "units", path), Counts(dom, "buildings", path));
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(path, e.Message);
            }
        }

        /// <summary>Reads presets from their DOM.</summary>
        /// <exception cref="ContentFormatException">Malformed content.</exception>
        public static StartPresets FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "presets", string.Empty);
            var presets = new List<StartPossessions>(array.Count);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("presets", i);
                presets.Add(PossessionsFromDom(DomFields.AsObject(array[i], path), path, trust));
            }

            try
            {
                return new StartPresets(presets);
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException("presets", e.Message);
            }
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(StartPresets value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static StartPresets FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked container.</summary>
        public static byte[] ToBinary(StartPresets value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked container.</summary>
        public static StartPresets FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        private static List<(string, int)> Counts(BJObject dom, string key, string path)
        {
            var list = new List<(string, int)>();
            BJObject counts = DomFields.OptionalObject(dom, key, path);
            if (counts == null)
            {
                return list;
            }

            foreach (KeyValuePair<string, BJValue> pair in counts)
            {
                list.Add((pair.Key, DomFields.AsInt(pair.Value, DomFields.Path(DomFields.Path(path, key), pair.Key))));
            }

            return list;
        }
    }
}
