using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Populous.Core.Hashing;

namespace Populous.App.Saving
{
    /// <summary>
    /// Fingerprint of the content a match runs with (plan F17.3 Q3/Q4): xxHash32 over the name, length and bytes of every
    /// rules file, in name order. A save made with other rules still loads (converted), without checking its hashes
    /// (<see cref="SaveEnvironment.IsSameBuild"/>).
    /// </summary>
    public static class ContentFingerprint
    {
        /// <summary>The fingerprint of <paramref name="files"/> (paths relative to <paramref name="root"/>, files or folders), 8 hex digits.</summary>
        public static string Of(string root, IReadOnlyList<string> files)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            var paths = new List<string>();
            for (int i = 0; i < files.Count; i++)
            {
                string path = Path.Combine(root, files[i]);
                if (Directory.Exists(path))
                {
                    foreach (string file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                    {
                        if (!file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                        {
                            paths.Add(file);
                        }
                    }
                }
                else if (File.Exists(path))
                {
                    paths.Add(path);
                }
            }

            var named = new List<KeyValuePair<string, byte[]>>(paths.Count);
            for (int i = 0; i < paths.Count; i++)
            {
                string name = Path.GetRelativePath(root, paths[i]).Replace('\\', '/');
                named.Add(new KeyValuePair<string, byte[]>(name, File.ReadAllBytes(paths[i])));
            }

            return Of(named);
        }

        /// <summary>The fingerprint of named file contents (any order), 8 hex digits.</summary>
        public static string Of(IReadOnlyList<KeyValuePair<string, byte[]>> files)
        {
            var sorted = new List<KeyValuePair<string, byte[]>>(files);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            var hasher = new StateHasher(0x5341_5645);
            for (int i = 0; i < sorted.Count; i++)
            {
                byte[] name = Encoding.UTF8.GetBytes(sorted[i].Key);
                hasher.Add(name.Length);
                hasher.Add(new ReadOnlySpan<byte>(name));
                byte[] bytes = sorted[i].Value ?? Array.Empty<byte>();
                hasher.Add(bytes.Length);
                hasher.Add(new ReadOnlySpan<byte>(bytes));
            }

            return hasher.Finish().ToString("x8");
        }
    }
}
