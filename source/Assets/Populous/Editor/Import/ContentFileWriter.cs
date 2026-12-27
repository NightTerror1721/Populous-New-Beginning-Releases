using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BinJson2;

namespace Populous.Editor.Import
{
    /// <summary>
    /// Writes a batch of generated files all or nothing: every file is built in memory first, then written with
    /// <see cref="BJFile.WriteAtomic"/> (temporary file + rename, no backups), so a failed import or bake never leaves a
    /// half-written content folder.
    /// </summary>
    internal sealed class ContentFileWriter
    {
        private static readonly BJBackupPolicy NoBackups = new BJBackupPolicy(0);
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private readonly List<KeyValuePair<string, byte[]>> _files = new List<KeyValuePair<string, byte[]>>();

        /// <summary>Files queued so far.</summary>
        public int Count => _files.Count;

        /// <summary>Paths queued so far, in order.</summary>
        public IEnumerable<string> Paths
        {
            get
            {
                for (int i = 0; i < _files.Count; i++)
                {
                    yield return _files[i].Key;
                }
            }
        }

        /// <summary>Queues a text file (UTF-8 without BOM).</summary>
        public void AddText(string path, string text) => _files.Add(new KeyValuePair<string, byte[]>(path, Utf8.GetBytes(text)));

        /// <summary>Queues a binary file.</summary>
        public void AddBytes(string path, byte[] data) => _files.Add(new KeyValuePair<string, byte[]>(path, data));

        /// <summary>Writes every queued file; files whose bytes did not change are not rewritten.</summary>
        /// <param name="touchUnchanged">
        /// Give an unchanged file the current time as its write time, so a later "is the output older than its source"
        /// check sees it as fresh (the bake after a branch switch, which changes the sources' times but not their bytes).
        /// </param>
        /// <returns>The paths actually written, in order.</returns>
        public IReadOnlyList<string> Commit(bool touchUnchanged = false)
        {
            var written = new List<string>();
            for (int i = 0; i < _files.Count; i++)
            {
                string path = _files[i].Key;
                byte[] data = _files[i].Value;
                if (File.Exists(path) && SameBytes(File.ReadAllBytes(path), data))
                {
                    if (touchUnchanged)
                    {
                        File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                    }

                    continue;
                }

                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                BJFile.WriteAtomic(path, data, NoBackups);
                written.Add(path);
            }

            _files.Clear();
            return written;
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
