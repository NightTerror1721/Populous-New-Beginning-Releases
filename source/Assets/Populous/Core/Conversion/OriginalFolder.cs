using System;
using System.Collections.Generic;
using System.IO;

namespace Populous.Conversion
{
    /// <summary>
    /// <see cref="IOriginalFiles"/> over a folder on disk. Each folder is listed once, the first time it is asked for, so a
    /// read costs a dictionary lookup even where the file system minds letter case (Linux).
    /// </summary>
    public sealed class OriginalFolder : IOriginalFiles
    {
        private readonly string _root;

        // Relative folder → file name → path on disk; both ignore case.
        private readonly Dictionary<string, SortedDictionary<string, string>> _folders =
            new Dictionary<string, SortedDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The copy whose root folder is <paramref name="root"/>.</summary>
        public OriginalFolder(string root)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
        }

        /// <inheritdoc/>
        public bool Exists(string path) => Find(path) != null;

        /// <inheritdoc/>
        public byte[] Read(string path) => File.ReadAllBytes(Find(path) ?? throw new OriginalFileMissingException(path));

        /// <inheritdoc/>
        public IReadOnlyList<string> List(string folder)
        {
            var paths = new List<string>();
            foreach (string name in FilesOf(folder).Keys)
            {
                paths.Add(folder.Length == 0 ? name : folder + "/" + name);
            }

            return paths;
        }

        private string Find(string path)
        {
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            int slash = path.LastIndexOf('/');
            string folder = slash < 0 ? string.Empty : path.Substring(0, slash);
            return FilesOf(folder).TryGetValue(path.Substring(slash + 1), out string found) ? found : null;
        }

        private SortedDictionary<string, string> FilesOf(string folder)
        {
            if (_folders.TryGetValue(folder, out SortedDictionary<string, string> files))
            {
                return files;
            }

            files = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string onDisk = FolderOnDisk(folder);
            if (onDisk != null)
            {
                foreach (string file in Directory.GetFiles(onDisk))
                {
                    files[Path.GetFileName(file)] = file;
                }
            }

            _folders[folder] = files;
            return files;
        }

        private string FolderOnDisk(string folder)
        {
            string current = Directory.Exists(_root) ? _root : null;
            foreach (string part in folder.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (part == "." || part == "..")
                {
                    throw new ArgumentException("a path inside the copy, not " + folder, nameof(folder));
                }

                if (current == null)
                {
                    return null;
                }

                string next = null;
                foreach (string candidate in Directory.GetDirectories(current))
                {
                    if (string.Equals(Path.GetFileName(candidate), part, StringComparison.OrdinalIgnoreCase))
                    {
                        next = candidate;
                        break;
                    }
                }

                current = next;
            }

            return current;
        }
    }
}
