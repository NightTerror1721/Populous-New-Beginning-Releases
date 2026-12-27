using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Updates
{
    /// <summary>
    /// Reads <c>version.json</c>. It comes from the network and every published game reads the same one for ever, so: untrusted
    /// limits, fields it does not know are ignored, and the page is only ever one of ours.
    /// </summary>
    public static class VersionInfoReader
    {
        /// <summary>The layout this build reads.</summary>
        public const int Schema = 1;

        /// <summary>The public repository: every page opened is in it.</summary>
        public const string Repository = "https://github.com/NightTerror1721/Populous-New-Beginning-Releases/";

        /// <summary>The page when the file names none, or one that is not ours.</summary>
        public const string LatestPage = Repository + "releases/latest";

        /// <summary>Most notes kept of a language.</summary>
        public const int MaxNotes = 20;

        /// <summary>Longest note, characters.</summary>
        public const int MaxNoteLength = 300;

        /// <summary>The information in <paramref name="json"/>.</summary>
        /// <exception cref="ContentFormatException">Not a version file this build understands.</exception>
        public static VersionInfo Read(string json)
        {
            BJObject root = ContentJson.Read(json, ContentTrust.Untrusted);
            DomFields.RequiredInt(root, "schema", string.Empty, 1, Schema);
            GameVersion latest = Version(DomFields.RequiredString(root, "latest", string.Empty), "latest");
            string important = DomFields.OptionalString(root, "importantBelow", string.Empty, null);
            string page = DomFields.OptionalString(root, "page", string.Empty, null);
            return new VersionInfo(latest, IsOurs(page) ? page : LatestPage,
                important == null ? (GameVersion?)null : Version(important, "importantBelow"), ReadNotes(root));
        }

        /// <summary>True when <paramref name="page"/> is a plain address inside <see cref="Repository"/>.</summary>
        public static bool IsOurs(string page)
        {
            if (page == null || !page.StartsWith(Repository, StringComparison.Ordinal) || page.Contains(".."))
            {
                return false;
            }

            for (int i = Repository.Length; i < page.Length; i++)
            {
                char c = page[i];
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '-' || c == '_' || c == '/'))
                {
                    return false; // no escapes, queries or anything a browser or the system would read its own way
                }
            }

            return true;
        }

        private static GameVersion Version(string text, string path) =>
            GameVersion.TryParse(text, out GameVersion version) ? version : throw new ContentFormatException(path, "\"" + text + "\" is not a version");

        private static Dictionary<string, IReadOnlyList<string>> ReadNotes(BJObject root)
        {
            var notes = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            BJObject dom = DomFields.OptionalObject(root, "notes", string.Empty);
            for (int i = 0; dom != null && i < dom.Count; i++)
            {
                string language = dom.KeyAt(i);
                BJArray lines = DomFields.RequiredArray(dom, language, "notes");
                var list = new List<string>();
                for (int n = 0; n < lines.Count && n < MaxNotes; n++)
                {
                    string line = DomFields.AsString(lines[n], DomFields.Index("notes." + language, n));
                    list.Add(line.Length > MaxNoteLength ? line.Substring(0, MaxNoteLength) + "…" : line);
                }

                notes[language] = list;
            }

            return notes;
        }
    }
}
