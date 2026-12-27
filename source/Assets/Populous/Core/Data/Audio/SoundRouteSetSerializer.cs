using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Audio
{
    /// <summary>
    /// <see cref="SoundRouteSet"/> ⇄ BinJson2 DOM ⇄ JSON (<c>Content/Audio/routes.json</c>) or the baked <c>.bjson</c>. Format
    /// <c>populous.audio.routes</c> (kind "PART"), version 1 (plan F14.5).
    /// </summary>
    public static class SoundRouteSetSerializer
    {
        /// <summary>Version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.audio.routes";

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PART");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "routes" };

        private static readonly string[] RouteKeys = { "event", "rule", "sound", "at", "buildings", "viewerOnly", "sounds", "numbers" };

        private static readonly string[] Fields = { "a", "b", "c", "d", "none" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(SoundRouteSet value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var routes = new BJArray(value.Routes.Count);
            foreach (SoundRoute route in value.Routes)
            {
                var dom = new BJObject();
                if (route.Event != null)
                {
                    dom.Add("event", route.Event);
                }

                dom.Add("rule", route.Rule);
                if (route.Sound != null)
                {
                    dom.Add("sound", route.Sound);
                }

                dom.Add("at", route.At);
                if (route.Buildings != null)
                {
                    var buildings = new BJArray(route.Buildings.Count);
                    foreach (string id in route.Buildings)
                    {
                        buildings.Add(id);
                    }

                    dom.Add("buildings", buildings);
                }

                if (route.ViewerOnly)
                {
                    dom.Add("viewerOnly", true);
                }

                if (route.Sounds.Count > 0)
                {
                    var sounds = new BJObject();
                    foreach (KeyValuePair<string, string> pair in route.Sounds)
                    {
                        sounds.Add(pair.Key, pair.Value);
                    }

                    dom.Add("sounds", sounds);
                }

                if (route.Numbers.Count > 0)
                {
                    var numbers = new BJObject();
                    foreach (KeyValuePair<string, int> pair in route.Numbers)
                    {
                        numbers.Add(pair.Key, pair.Value);
                    }

                    dom.Add("numbers", numbers);
                }

                routes.Add(dom);
            }

            root.Add("routes", routes);
            return root;
        }

        /// <summary>Reads the rules.</summary>
        /// <exception cref="ContentFormatException">A field is missing or wrong.</exception>
        public static SoundRouteSet FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "routes", string.Empty);
            var routes = new List<SoundRoute>(array.Count);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("routes", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, RouteKeys);
                var route = new SoundRoute
                {
                    Event = DomFields.OptionalString(dom, "event", path, null),
                    Rule = DomFields.OptionalString(dom, "rule", path, SoundRoute.PlayRule),
                    Sound = DomFields.OptionalString(dom, "sound", path, null),
                    At = DomFields.OptionalString(dom, "at", path, "a"),
                    ViewerOnly = DomFields.OptionalBool(dom, "viewerOnly", path, false),
                };
                if (Array.IndexOf(Fields, route.At) < 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, "at"), "expected a, b, c, d or none");
                }

                if (route.Rule == SoundRoute.PlayRule && (route.Sound == null || route.Event == null))
                {
                    throw new ContentFormatException(path, "the play rule needs an event and a sound");
                }

                BJArray buildings = DomFields.OptionalArray(dom, "buildings", path);
                if (buildings != null)
                {
                    var ids = new string[buildings.Count];
                    for (int b = 0; b < ids.Length; b++)
                    {
                        ids[b] = DomFields.AsString(buildings[b], DomFields.Index(DomFields.Path(path, "buildings"), b));
                    }

                    route.Buildings = ids;
                }

                BJObject sounds = DomFields.OptionalObject(dom, "sounds", path);
                if (sounds != null)
                {
                    var map = new Dictionary<string, string>(sounds.Count, StringComparer.Ordinal);
                    for (int s = 0; s < sounds.Count; s++)
                    {
                        map[sounds.KeyAt(s)] = DomFields.AsString(sounds.ValueAt(s), DomFields.Path(DomFields.Path(path, "sounds"), sounds.KeyAt(s)));
                    }

                    route.Sounds = map;
                }

                BJObject numbers = DomFields.OptionalObject(dom, "numbers", path);
                if (numbers != null)
                {
                    var map = new Dictionary<string, int>(numbers.Count, StringComparer.Ordinal);
                    for (int n = 0; n < numbers.Count; n++)
                    {
                        map[numbers.KeyAt(n)] = DomFields.AsInt(numbers.ValueAt(n), DomFields.Path(DomFields.Path(path, "numbers"), numbers.KeyAt(n)));
                    }

                    route.Numbers = map;
                }

                routes.Add(route);
            }

            return new SoundRouteSet(routes);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(SoundRouteSet value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static SoundRouteSet FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked file.</summary>
        public static byte[] ToBinary(SoundRouteSet value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked file.</summary>
        public static SoundRouteSet FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) => FromDom(ContentContainer.Decode(file, Kind, trust), trust);
    }
}
