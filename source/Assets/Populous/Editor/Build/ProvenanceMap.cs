using System;
using System.Collections.Generic;
using System.IO;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Editor.Build
{
    /// <summary>
    /// <c>Assets/Populous/provenance.json</c>: where each folder or file of the project comes from. The rule of the nearest folder
    /// above a path is its rule; with none, it is taken for the original's.
    /// </summary>
    internal sealed class ProvenanceMap
    {
        /// <summary>Project path of the file.</summary>
        public const string AssetPath = "Assets/Populous/provenance.json";

        private const string Format = "populous.provenance";
        private const int Version = 1;

        // No letter case: Unity writes the names inside its bundles in lower case.
        private readonly Dictionary<string, Provenance> _rules = new Dictionary<string, Provenance>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private ProvenanceMap()
        {
        }

        /// <summary>The paths with a rule.</summary>
        public IReadOnlyCollection<string> Paths => _rules.Keys;

        /// <summary>SHA-256 of each file of <see cref="Provenance.Community"/>, by path.</summary>
        public IReadOnlyDictionary<string, string> Hashes => _hashes;

        /// <summary>Reads the project's.</summary>
        public static ProvenanceMap Load() => FromJson(File.ReadAllText(AssetPath));

        /// <summary>Reads one.</summary>
        /// <exception cref="ContentFormatException">Malformed, two rules for a path, or a community rule that is not a file with its hash.</exception>
        public static ProvenanceMap FromJson(string json)
        {
            BJObject root = ContentJson.Read(json, ContentTrust.Official);
            if (root.GetString("format") != Format || root.GetInt32("version") != Version || !root.TryGetArray("rules", out BJArray rules))
            {
                throw new ContentFormatException("format", "not a " + Format + " of version " + Version);
            }

            var map = new ProvenanceMap();
            for (int i = 0; i < rules.Count; i++)
            {
                string at = "rules[" + i + "]";
                if (!rules[i].TryGetObject(out BJObject rule) || !rule.TryGetString("path", out string path) || !rule.TryGetString("from", out string from)
                    || !TryParse(from, out Provenance provenance))
                {
                    throw new ContentFormatException(at, "a rule needs a path and from: ours, original, derived, community or third-party");
                }

                bool hasHash = rule.TryGetString("sha256", out string hash);
                if (hasHash != (provenance == Provenance.Community))
                {
                    throw new ContentFormatException(at, path + ": community files, and only they, need their sha256");
                }

                if (!map._rules.TryAdd(path, provenance))
                {
                    throw new ContentFormatException(at, path + " has two rules");
                }

                if (hasHash)
                {
                    map._hashes.Add(path, hash);
                }
            }

            return map;
        }

        /// <summary>Where <paramref name="path"/> (project-relative) comes from.</summary>
        public Provenance Of(string path) => TryFind(path, out Provenance found) ? found : Provenance.Original;

        /// <summary>The rule that covers <paramref name="path"/>; false when there is none.</summary>
        public bool TryFind(string path, out Provenance found)
        {
            path = path.Replace('\\', '/');
            while (!_rules.TryGetValue(path, out found))
            {
                int slash = path.LastIndexOf('/');
                if (slash < 0)
                {
                    return false;
                }

                path = path.Substring(0, slash);
            }

            return true;
        }

        /// <summary>True when the shareable build must not hold <paramref name="path"/>.</summary>
        public bool IsBanned(string path) => Of(path) is Provenance.Original or Provenance.Derived;

        private static bool TryParse(string text, out Provenance provenance)
        {
            switch (text)
            {
                case "ours":
                    provenance = Provenance.Ours;
                    return true;
                case "original":
                    provenance = Provenance.Original;
                    return true;
                case "derived":
                    provenance = Provenance.Derived;
                    return true;
                case "community":
                    provenance = Provenance.Community;
                    return true;
                case "third-party":
                    provenance = Provenance.ThirdParty;
                    return true;
                default:
                    provenance = default;
                    return false;
            }
        }
    }
}
