using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Populous.Data.Content;
using Populous.Data.Definitions;

namespace Populous.Editor.Build
{
    /// <summary>
    /// The last check of the shareable build (plan F18.5.8): what is inside it, against <see cref="ProvenanceMap"/>. It does not
    /// trust the steps that left the original's files out; one hit and the build is deleted.
    /// </summary>
    internal sealed class ProvenanceGate
    {
        /// <summary>Folder of the string tables' bundles, under the streaming assets: their names come with the packed files.</summary>
        public const string BundleFolder = "aa";

        private const string MetaExtension = ".meta";

        // Kinds that can carry the original's work: one of these without a source is a hit, a scene's own settings are not.
        private static readonly HashSet<string> Works = new HashSet<string>(StringComparer.Ordinal)
        {
            "Texture2D", "Texture2DArray", "Cubemap", "Sprite", "Mesh", "AudioClip", "VideoClip", "TextAsset", "Font",
        };

        private readonly ProvenanceMap _map;
        private readonly string _root;
        private Dictionary<string, string> _bannedByHash;

        /// <summary>The gate for the project in <paramref name="root"/>, the folder that holds <c>Assets</c>.</summary>
        public ProvenanceGate(ProvenanceMap map, string root)
        {
            _map = map;
            _root = root;
        }

        /// <summary>
        /// What must not be in a build that holds <paramref name="packed"/> and, as files, <paramref name="streaming"/>. Empty: it may
        /// be shared.
        /// </summary>
        public List<string> Check(IEnumerable<PackedFile> packed, string streaming)
        {
            var hits = new SortedSet<string>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CheckCommunity(hits);
            foreach (PackedFile file in packed)
            {
                if (file.Path.Length == 0)
                {
                    if (Works.Contains(file.Type))
                    {
                        hits.Add("a " + file.Type + " without a source");
                    }
                }
                else if (seen.Add(file.Path))
                {
                    CheckSource(file.Path, hits);
                }
            }

            if (Directory.Exists(streaming))
            {
                CheckStreaming(streaming, hits);
            }

            return new List<string>(hits);
        }

        private void CheckSource(string path, ISet<string> hits)
        {
            if (_map.IsBanned(path))
            {
                hits.Add(path + ": " + (_map.TryFind(path, out Provenance from) ? from.ToString() : "no rule"));
            }
            else if (_map.Of(path) != Provenance.Community)
            {
                CheckCopy(path, Path.Combine(_root, path), hits);
            }
        }

        private void CheckStreaming(string folder, ISet<string> hits)
        {
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(folder.Length).Replace('\\', '/').TrimStart('/');
                if (relative.StartsWith(BundleFolder + "/", StringComparison.Ordinal))
                {
                    continue;
                }

                CheckSource(ShareableContent.SourceOf(relative), hits);
                CheckCopy(relative, file, hits);
                if (ShareableContent.IsDefinitions(relative)
                    && !PlaceholderGeometry.IsStripped(DefinitionsSerializer.FromBinary(File.ReadAllBytes(file), ContentTrust.Official)))
                {
                    hits.Add(relative + ": it holds the shapes of the original's models");
                }
            }
        }

        // The same bytes as a banned file, under a name that is not.
        private void CheckCopy(string name, string file, ISet<string> hits)
        {
            if (File.Exists(file) && new FileInfo(file).Length > 0 && BannedByHash().TryGetValue(HashOf(file), out string banned))
            {
                hits.Add(name + ": a copy of " + banned);
            }
        }

        private void CheckCommunity(ISet<string> hits)
        {
            foreach (KeyValuePair<string, string> listed in _map.Hashes)
            {
                string file = Path.Combine(_root, listed.Key);
                if (File.Exists(file) && !string.Equals(HashOf(file), listed.Value, StringComparison.OrdinalIgnoreCase))
                {
                    hits.Add(listed.Key + ": not the file its authors gave leave for");
                }
            }
        }

        private Dictionary<string, string> BannedByHash()
        {
            if (_bannedByHash != null)
            {
                return _bannedByHash;
            }

            _bannedByHash = new Dictionary<string, string>(StringComparer.Ordinal);
            string assets = Path.Combine(_root, "Assets");
            foreach (string file in Directory.GetFiles(assets, "*", SearchOption.AllDirectories))
            {
                string path = "Assets" + file.Substring(assets.Length).Replace('\\', '/');
                if (!path.EndsWith(MetaExtension, StringComparison.Ordinal) && _map.IsBanned(path) && new FileInfo(file).Length > 0)
                {
                    _bannedByHash[HashOf(file)] = path;
                }
            }

            return _bannedByHash;
        }

        /// <summary>SHA-256 of a file, in lower case.</summary>
        public static string HashOf(string file)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(file))
            {
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
            }
        }
    }
}
