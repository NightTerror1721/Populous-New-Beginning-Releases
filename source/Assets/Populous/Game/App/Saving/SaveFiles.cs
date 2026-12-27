using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BinJson2;
using Populous.Data.Content;
using Populous.Data.Saving;

namespace Populous.App.Saving
{
    /// <summary>
    /// The player's save files (plan F17.3 §3.2, D10, A5, A9): one file per save named by the player, in
    /// <c>&lt;root&gt;/skirmish/</c>, <c>levels/</c> or <c>campaigns/&lt;id&gt;/</c> (root = <c>persistentDataPath/Saves</c>).
    /// Written atomically with one backup of the overwritten file; read as untrusted content. Engine-free: the root comes
    /// from the caller.
    /// </summary>
    public static class SaveFiles
    {
        /// <summary>Extension of a save file.</summary>
        public const string Extension = ".psav";

        /// <summary>Longest file name (without extension).</summary>
        public const int MaxNameLength = 64;

        /// <summary>Rotating slots of quick saves and autosaves (A1, A2).</summary>
        public const int RotatingSlots = 3;

        private static readonly BJBackupPolicy OneBackup = new BJBackupPolicy(1);

        /// <summary>The folder of the saves of <paramref name="mode"/> under <paramref name="root"/>.</summary>
        public static string Folder(string root, SaveMode mode, string campaignId = null)
        {
            switch (mode)
            {
                case SaveMode.Skirmish:
                    return Path.Combine(root, "skirmish");
                case SaveMode.Level:
                    return Path.Combine(root, "levels");
                case SaveMode.Campaign:
                    if (string.IsNullOrEmpty(campaignId))
                    {
                        throw new ArgumentException("a campaign save needs the campaign id", nameof(campaignId));
                    }

                    return Path.Combine(root, "campaigns", SafeName(campaignId));
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode), mode, "unknown save mode");
            }
        }

        /// <summary>
        /// <paramref name="name"/> as a file name: characters not allowed on Windows or Linux become <c>_</c>, trimmed, at
        /// most <see cref="MaxNameLength"/> characters, never empty nor a reserved device name.
        /// </summary>
        public static string SafeName(string name)
        {
            var text = new StringBuilder(Math.Min(MaxNameLength, name?.Length ?? 0));
            if (name != null)
            {
                foreach (char c in name)
                {
                    if (text.Length == MaxNameLength)
                    {
                        break;
                    }

                    bool bad = c < 32 || c == '<' || c == '>' || c == ':' || c == '"' || c == '/' || c == '\\' || c == '|' || c == '?' || c == '*';
                    text.Append(bad ? '_' : c);
                }
            }

            string safe = text.ToString().Trim().TrimEnd('.');
            if (safe.Length == 0 || safe == "." || safe == "..")
            {
                return "save";
            }

            string upper = safe.ToUpperInvariant();
            string stem = upper.Split('.')[0];
            if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL"
                || (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(stem[3])))
            {
                return "_" + safe;
            }

            return safe;
        }

        /// <summary>The path of the save named <paramref name="name"/> in <paramref name="folder"/>.</summary>
        public static string PathOf(string folder, string name) => Path.Combine(folder, SafeName(name) + Extension);

        /// <summary>
        /// Writes <paramref name="save"/> as <paramref name="name"/> in <paramref name="folder"/>, atomically, keeping the
        /// overwritten file as a backup. Overwriting keeps the old file's creation time and counts the overwrite (A9).
        /// Returns the path.
        /// </summary>
        public static string Write(string folder, string name, SaveDocument save)
        {
            if (save == null)
            {
                throw new ArgumentNullException(nameof(save));
            }

            Directory.CreateDirectory(folder);
            string path = PathOf(folder, name);
            if (string.IsNullOrEmpty(save.Header.Title))
            {
                save.Header.Title = Path.GetFileNameWithoutExtension(path);
            }

            if (File.Exists(path))
            {
                SaveHeader old = TryReadHeader(path, out _, out _);
                if (old != null)
                {
                    save.Header.CreatedUtcTicks = old.CreatedUtcTicks;
                    save.Header.Overwrites = old.Overwrites + 1;
                }
            }

            BJFile.WriteAtomic(path, SaveSerializer.ToBinary(save), OneBackup);
            return path;
        }

        /// <summary>
        /// The name for the next quick save or autosave: <c>&lt;prefix&gt;-1</c> … <c>-3</c>, the first missing slot or else the
        /// oldest one (A1, A2).
        /// </summary>
        public static string NextRotatingName(string folder, string prefix)
        {
            string best = null;
            DateTime oldest = DateTime.MaxValue;
            for (int i = 1; i <= RotatingSlots; i++)
            {
                string name = prefix + "-" + i.ToString(CultureInfo.InvariantCulture);
                string path = PathOf(folder, name);
                if (!File.Exists(path))
                {
                    return name;
                }

                DateTime written = File.GetLastWriteTimeUtc(path);
                if (written < oldest)
                {
                    oldest = written;
                    best = name;
                }
            }

            return best;
        }

        /// <summary>The saves of <paramref name="folder"/> with their headers, newest first; unreadable files listed with their error.</summary>
        public static IReadOnlyList<SaveEntry> List(string folder)
        {
            var entries = new List<SaveEntry>();
            if (!Directory.Exists(folder))
            {
                return entries;
            }

            foreach (string path in Directory.GetFiles(folder, "*" + Extension))
            {
                var info = new FileInfo(path);
                SaveHeader header = TryReadHeader(path, out int version, out string error);
                entries.Add(new SaveEntry(path, info.Length, info.LastWriteTimeUtc.Ticks, header, version, error));
            }

            entries.Sort((a, b) =>
            {
                int byTime = b.SortTicks.CompareTo(a.SortTicks);
                return byTime != 0 ? byTime : string.CompareOrdinal(a.Path, b.Path);
            });
            return entries;
        }

        /// <summary>Reads a whole save.</summary>
        /// <exception cref="IOException">The file cannot be read.</exception>
        /// <exception cref="ContentFormatException">Not a save, broken or a newer layout.</exception>
        public static SaveDocument Read(string path) => SaveSerializer.FromBinary(File.ReadAllBytes(path));

        /// <summary>Deletes a save and its backup.</summary>
        public static void Delete(string path)
        {
            File.Delete(path);
            File.Delete(BJFile.Backup1Path(path));
            File.Delete(BJFile.Backup2Path(path));
            File.Delete(BJFile.TempPath(path));
        }

        /// <summary>Renames a save (its backup with it) to <paramref name="newName"/>; returns the new path.</summary>
        /// <exception cref="IOException">A save of that name exists.</exception>
        public static string Rename(string path, string newName)
        {
            string target = PathOf(Path.GetDirectoryName(path), newName);
            if (string.Equals(Path.GetFullPath(target), Path.GetFullPath(path), StringComparison.Ordinal))
            {
                return path;
            }

            // A change of case only is the same file on Windows: not "a save of that name exists".
            bool sameFile = string.Equals(Path.GetFullPath(target), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);
            if (!sameFile && File.Exists(target))
            {
                throw new IOException("a save named '" + Path.GetFileNameWithoutExtension(target) + "' exists");
            }

            File.Move(path, target);
            string backup = BJFile.Backup1Path(path);
            if (File.Exists(backup))
            {
                if (!sameFile)
                {
                    File.Delete(BJFile.Backup1Path(target));
                }

                File.Move(backup, BJFile.Backup1Path(target));
            }

            return target;
        }

        private static SaveHeader TryReadHeader(string path, out int version, out string error)
        {
            version = 0;
            error = null;
            try
            {
                return SaveSerializer.ReadHeader(File.ReadAllBytes(path), out version);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ContentFormatException)
            {
                error = e.Message;
                return null;
            }
        }
    }
}
