using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Populous.Editor.Build
{
    /// <summary>
    /// What <see cref="ShareableStaging"/> changes in the project, written before it changes it: if the editor closes half-way, the
    /// next start puts everything back.
    /// </summary>
    [Serializable]
    internal sealed class StagingJournal
    {
        /// <summary>Its folder, which also keeps the files before they were edited.</summary>
        public const string Folder = "Library/PopulousShareable/";

        private const string FilePath = Folder + "journal.json";

        /// <summary>Assets moved away: where they belong.</summary>
        public List<string> From = new List<string>();

        /// <summary>Where each of <see cref="From"/> is meanwhile.</summary>
        public List<string> To = new List<string>();

        /// <summary>Files edited in place; the copy of number n is <see cref="CopyOf"/>.</summary>
        public List<string> Edited = new List<string>();

        /// <summary>The files of <see cref="Edited"/> in it are not assets.</summary>
        public const string SettingsFolder = "ProjectSettings/";

        /// <summary>The project's identity.</summary>
        public GameIdentity Identity;

        /// <summary>True when there is one: the project is not as it should be.</summary>
        public static bool Exists => File.Exists(FilePath);

        /// <summary>Reads it.</summary>
        public static StagingJournal Read() => JsonUtility.FromJson<StagingJournal>(File.ReadAllText(FilePath));

        /// <summary>Writes it.</summary>
        public void Write()
        {
            Directory.CreateDirectory(Folder);
            string part = FilePath + ".part";
            File.WriteAllText(part, JsonUtility.ToJson(this, true));
            if (File.Exists(FilePath))
            {
                File.Replace(part, FilePath, null); // never a moment without a journal
            }
            else
            {
                File.Move(part, FilePath);
            }
        }

        /// <summary>Keeps a copy of <paramref name="path"/>, which is about to change.</summary>
        public void Keep(string path)
        {
            Directory.CreateDirectory(Folder);
            File.Copy(path, CopyOf(Edited.Count), true);
            Edited.Add(path);
            Write();
        }

        /// <summary>Forgets it: the project is as it was.</summary>
        public static void Delete() => Directory.Delete(Folder, true);

        /// <summary>The copy of <see cref="Edited"/> number <paramref name="index"/>.</summary>
        public static string CopyOf(int index) => Folder + "edited-" + index;
    }
}
