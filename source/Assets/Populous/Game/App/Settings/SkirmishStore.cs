using System;
using System.Collections.Generic;
using System.IO;
using BinJson2;
using Populous.Data.Content;
using Populous.Data.Skirmish;

namespace Populous.App.Settings
{
    /// <summary>
    /// The player's skirmish setups (plan F19.5.7, P4): the last one played (<c>skirmish-last.bjson</c>) and named presets
    /// (<c>skirmish/&lt;name&gt;.bjson</c>) in the player folder, binary <c>populous.skirmish</c>.
    /// </summary>
    public static class SkirmishStore
    {
        /// <summary>File of the last setup.</summary>
        public const string LastFileName = "skirmish-last.bjson";

        /// <summary>Folder of the presets.</summary>
        public const string PresetFolder = "skirmish";

        /// <summary>The last setup's file in <paramref name="folder"/>.</summary>
        public static string LastPath(string folder) => Path.Combine(folder, LastFileName);

        /// <summary>The file of preset <paramref name="name"/> in <paramref name="folder"/>.</summary>
        /// <exception cref="ArgumentException">A name that is empty or not a plain file name.</exception>
        public static string PresetPath(string folder, string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains(".."))
            {
                throw new ArgumentException("not a preset name: " + name, nameof(name));
            }

            return Path.Combine(folder, PresetFolder, name + ".bjson");
        }

        /// <summary>Names of the presets in <paramref name="folder"/>, sorted.</summary>
        public static IReadOnlyList<string> ListPresets(string folder)
        {
            string presets = Path.Combine(folder, PresetFolder);
            var names = new List<string>();
            if (Directory.Exists(presets))
            {
                foreach (string file in Directory.GetFiles(presets, "*.bjson"))
                {
                    names.Add(Path.GetFileNameWithoutExtension(file));
                }
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        /// <summary>The setup in <paramref name="path"/>, or null (missing or unreadable: <paramref name="error"/> says why).</summary>
        public static SkirmishSetup Load(string path, out string error)
        {
            error = null;
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                return SkirmishSerializer.FromBinary(File.ReadAllBytes(path), ContentTrust.Untrusted);
            }
            catch (Exception e) when (e is IOException || e is ContentFormatException || e is UnauthorizedAccessException || e is BJFormatException)
            {
                error = e.Message;
                return null;
            }
        }

        /// <summary>Writes <paramref name="setup"/> to <paramref name="path"/> (through a temporary file).</summary>
        public static void Save(SkirmishSetup setup, string path)
        {
            byte[] bytes = SkirmishSerializer.ToBinary(setup ?? throw new ArgumentNullException(nameof(setup)));
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string temp = path + ".tmp";
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }
        }
    }
}
