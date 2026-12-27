using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Populous.Editor.Import
{
    /// <summary>
    /// The files of one copy of the original against another's (plan F18.5.0), by relative path without letter case: what a
    /// clean, Steam, Epic or CD copy lacks or has different from the one the assets were made from.
    /// </summary>
    internal sealed class InstallComparison
    {
        private InstallComparison()
        {
        }

        /// <summary>Files only the reference has.</summary>
        public List<string> Missing { get; } = new List<string>();

        /// <summary>Files only the other copy has.</summary>
        public List<string> Added { get; } = new List<string>();

        /// <summary>Files both have with other bytes.</summary>
        public List<string> Different { get; } = new List<string>();

        /// <summary>Files both have, byte for byte.</summary>
        public int Same { get; private set; }

        /// <summary>Compares the copy in <paramref name="other"/> with the one in <paramref name="reference"/>.</summary>
        /// <exception cref="DirectoryNotFoundException">One of the folders does not exist.</exception>
        public static InstallComparison Compare(string reference, string other)
        {
            SortedDictionary<string, string> expected = FilesOf(reference);
            SortedDictionary<string, string> found = FilesOf(other);
            var result = new InstallComparison();
            foreach (KeyValuePair<string, string> file in expected)
            {
                if (!found.TryGetValue(file.Key, out string path))
                {
                    result.Missing.Add(file.Key);
                }
                else if (SameBytes(file.Value, path))
                {
                    result.Same++;
                }
                else
                {
                    result.Different.Add(file.Key);
                }
            }

            foreach (string file in found.Keys)
            {
                if (!expected.ContainsKey(file))
                {
                    result.Added.Add(file);
                }
            }

            return result;
        }

        /// <summary>The lists as text, one path per line.</summary>
        public string Report()
        {
            var text = new StringBuilder("# Comparison of two copies of the original\n\n");
            text.Append("- Same: ").Append(Same).Append('\n');
            Section(text, "Different", Different);
            Section(text, "Missing", Missing);
            Section(text, "Added", Added);
            return text.ToString();
        }

        private static void Section(StringBuilder text, string title, List<string> files)
        {
            text.Append("\n## ").Append(title).Append(" (").Append(files.Count).Append(")\n\n");
            foreach (string file in files)
            {
                text.Append("- ").Append(file).Append('\n');
            }
        }

        private static SortedDictionary<string, string> FilesOf(string root)
        {
            var files = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string full = Path.GetFullPath(root);
            foreach (string file in Directory.GetFiles(full, "*", SearchOption.AllDirectories))
            {
                files[Path.GetRelativePath(full, file).Replace(Path.DirectorySeparatorChar, '/')] = file;
            }

            return files;
        }

        private static bool SameBytes(string a, string b)
        {
            using (FileStream first = File.OpenRead(a))
            using (FileStream second = File.OpenRead(b))
            {
                if (first.Length != second.Length)
                {
                    return false;
                }

                var left = new byte[64 * 1024];
                var right = new byte[left.Length];
                int read;
                while ((read = Fill(first, left)) > 0)
                {
                    if (Fill(second, right) != read || !left.AsSpan(0, read).SequenceEqual(right.AsSpan(0, read)))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        private static int Fill(Stream stream, byte[] buffer)
        {
            int total = 0;
            int read;
            while (total < buffer.Length && (read = stream.Read(buffer, total, buffer.Length - total)) > 0)
            {
                total += read;
            }

            return total;
        }
    }
}
