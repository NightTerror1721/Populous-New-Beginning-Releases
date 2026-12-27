using System;
using System.Collections.Generic;
using System.IO;
using Populous.Data.Content;

namespace Populous.Conversion.Pack
{
    /// <summary>A finished pack on disk.</summary>
    public sealed class PackReader
    {
        private readonly string _folder;

        private PackReader(string folder, PackManifest manifest)
        {
            _folder = folder;
            Manifest = manifest;
        }

        /// <summary>What it says of itself.</summary>
        public PackManifest Manifest { get; }

        /// <summary>
        /// The pack of converter <paramref name="converter"/> under <paramref name="root"/>, or null when there is none, or none
        /// that can be read: an unfinished one has no manifest.
        /// </summary>
        public static PackReader Open(string root, int converter = PackFormat.Converter)
        {
            string folder = PackFormat.FolderOf(root, converter);
            string file = Path.Combine(folder, PackFormat.ManifestFile);
            if (!File.Exists(file))
            {
                return null;
            }

            try
            {
                PackManifest manifest = PackManifest.FromJson(File.ReadAllText(file));
                return manifest.Converter == converter ? new PackReader(folder, manifest) : null;
            }
            catch (ContentFormatException)
            {
                return null;
            }
        }

        /// <summary>The families whose file is missing or is not the one the manifest names. Reads every file.</summary>
        public IReadOnlyList<string> FindDamaged()
        {
            var damaged = new List<string>();
            foreach (PackFamily family in Manifest.Families)
            {
                if (!IsWhole(family))
                {
                    damaged.Add(family.Id);
                }
            }

            return damaged;
        }

        /// <summary>Opens the family <paramref name="id"/>.</summary>
        /// <exception cref="KeyNotFoundException">The pack has none.</exception>
        /// <exception cref="IOException">Its file cannot be read.</exception>
        /// <exception cref="ContentFormatException">Its file is damaged.</exception>
        public PackFamilyReader Read(string id)
        {
            PackFamily family = Manifest.Find(id) ?? throw new KeyNotFoundException("the pack has no family \"" + id + "\"");
            return new PackFamilyReader(File.ReadAllBytes(Path.Combine(_folder, family.File)));
        }

        private bool IsWhole(PackFamily family)
        {
            string path = Path.Combine(_folder, family.File);
            return File.Exists(path) && string.Equals(PackFormat.HashOf(File.ReadAllBytes(path)), family.Hash, StringComparison.Ordinal);
        }
    }
}
