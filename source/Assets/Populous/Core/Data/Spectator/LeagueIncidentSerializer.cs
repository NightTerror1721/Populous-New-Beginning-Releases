using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Spectator
{
    /// <summary>
    /// <c>incidents.json</c> of an AI league game (plan F19.7 P16) ⇄ <see cref="LeagueIncidentFile"/>:
    /// <c>{ "format": "populous-league-incidents", "version": 1, "game", "incidents": [ { "tick", "kind", "group",
    /// "severity", "tribe", "x", "z", "value", "detail" } ] }</c>; x / z are cells (-1 = nowhere); group, value and detail
    /// are read past (the report has them).
    /// </summary>
    public static class LeagueIncidentSerializer
    {
        /// <summary>Format name in the header.</summary>
        public const string Format = "populous-league-incidents";

        /// <summary>Layout version.</summary>
        public const int FormatVersion = 1;

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "game", "incidents" };

        private static readonly string[] IncidentKeys = { "tick", "kind", "group", "severity", "tribe", "x", "z", "value", "detail" };

        /// <summary>Reads the file's text.</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static LeagueIncidentFile FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>Reads the file's DOM.</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static LeagueIncidentFile FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            var kinds = new List<string>();
            var kindIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            var incidents = new List<LeagueIncident>();
            BJArray array = DomFields.OptionalArray(root, "incidents", string.Empty);
            for (int i = 0; array != null && i < array.Count; i++)
            {
                string path = DomFields.Index("incidents", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, IncidentKeys);
                string kind = DomFields.RequiredString(dom, "kind", path);
                if (!kindIndex.TryGetValue(kind, out int k))
                {
                    k = kinds.Count;
                    kindIndex.Add(kind, k);
                    kinds.Add(kind);
                }

                long tick = DomFields.RequiredLong(dom, "tick", path);
                if (tick < 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, "tick"), "a tick is 0 or more");
                }

                incidents.Add(new LeagueIncident(tick, k,
                    DomFields.RequiredInt(dom, "severity", path, 0, LeagueIncident.MaxSeverity),
                    DomFields.OptionalInt(dom, "tribe", path, 0, 0, 255),
                    DomFields.OptionalInt(dom, "x", path, -1, -1, int.MaxValue),
                    DomFields.OptionalInt(dom, "z", path, -1, -1, int.MaxValue)));
            }

            return new LeagueIncidentFile(DomFields.OptionalString(root, "game", string.Empty, string.Empty), kinds, incidents);
        }
    }
}
