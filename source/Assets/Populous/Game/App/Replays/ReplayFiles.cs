using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BinJson2;
using Populous.Data.Content;
using Populous.Data.Replays;
using UnityEngine;

namespace Populous.App.Replays
{
    /// <summary>
    /// The player's replay files (plan F4.7): <c>persistentDataPath/Replays/&lt;level&gt;-&lt;yyyyMMdd-HHmmss&gt;.bjson</c>,
    /// written atomically (temporary file + rename) and read as untrusted content.
    /// </summary>
    public static class ReplayFiles
    {
        /// <summary>Extension of a replay file.</summary>
        public const string Extension = ".bjson";

        private static readonly BJBackupPolicy NoBackups = new BJBackupPolicy(0);

        /// <summary>The folder of the replays.</summary>
        public static string Folder => Path.Combine(Application.persistentDataPath, "Replays");

        /// <summary>Writes <paramref name="replay"/> under a new name (level id and local time); returns its path.</summary>
        public static string Write(ReplayDocument replay) => Write(Folder, replay, DateTime.Now);

        /// <summary>Writes <paramref name="replay"/> into <paramref name="folder"/>, named after <paramref name="when"/>.</summary>
        public static string Write(string folder, ReplayDocument replay, DateTime when)
        {
            if (replay == null)
            {
                throw new ArgumentNullException(nameof(replay));
            }

            Directory.CreateDirectory(folder);
            string name = replay.Header.LevelId + "-" + when.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string path = Path.Combine(folder, name + Extension);
            for (int n = 2; File.Exists(path); n++)
            {
                path = Path.Combine(folder, name + "-" + n.ToString(CultureInfo.InvariantCulture) + Extension);
            }

            BJFile.WriteAtomic(path, ReplaySerializer.ToBinary(replay), NoBackups);
            return path;
        }

        /// <summary>The replay files, newest first (by write time, then name).</summary>
        public static IReadOnlyList<string> List() => List(Folder);

        /// <summary>The replay files of <paramref name="folder"/>, newest first.</summary>
        public static IReadOnlyList<string> List(string folder)
        {
            var files = new List<string>();
            if (!Directory.Exists(folder))
            {
                return files;
            }

            files.AddRange(Directory.GetFiles(folder, "*" + Extension));
            files.Sort((a, b) =>
            {
                int byTime = File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a));
                return byTime != 0 ? byTime : string.CompareOrdinal(b, a);
            });
            return files;
        }

        /// <summary>Reads a replay file.</summary>
        /// <exception cref="IOException">The file cannot be read.</exception>
        /// <exception cref="ContentFormatException">Not a replay, corrupted or of another version.</exception>
        public static ReplayDocument Read(string path) => ReplaySerializer.FromBinary(File.ReadAllBytes(path), ContentTrust.Untrusted);
    }
}
