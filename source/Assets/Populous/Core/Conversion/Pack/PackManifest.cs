using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Conversion.Pack
{
    /// <summary>A pack's <c>pack.json</c>: what made it, from which copy, and its families with their hashes.</summary>
    public sealed class PackManifest
    {
        private const string Format = "populous.original-pack";
        private const int Version = 1;

        /// <summary>A manifest.</summary>
        public PackManifest(int converter, PackSource source, IReadOnlyList<PackFamily> families)
        {
            Converter = converter;
            Source = source;
            Families = families ?? throw new ArgumentNullException(nameof(families));
        }

        /// <summary>The <see cref="PackFormat.Converter"/> that made it.</summary>
        public int Converter { get; }

        /// <summary>The copy.</summary>
        public PackSource Source { get; }

        /// <summary>The families, in the order they were made.</summary>
        public IReadOnlyList<PackFamily> Families { get; }

        /// <summary>The family <paramref name="id"/>, or null.</summary>
        public PackFamily Find(string id)
        {
            for (int i = 0; i < Families.Count; i++)
            {
                if (string.Equals(Families[i].Id, id, StringComparison.Ordinal))
                {
                    return Families[i];
                }
            }

            return null;
        }

        /// <summary>The file's text.</summary>
        public string ToJson()
        {
            var families = new BJArray(Families.Count);
            for (int i = 0; i < Families.Count; i++)
            {
                families.Add(BJValue.FromObject(new BJObject { { "id", Families[i].Id }, { "file", Families[i].File }, { "hash", Families[i].Hash } }));
            }

            return ContentJson.Write(new BJObject
            {
                { "format", Format },
                { "version", Version },
                { "converter", Converter },
                { "source", BJValue.FromObject(new BJObject { { "edition", Source.Edition }, { "patched", Source.Patched } }) },
                { "families", BJValue.FromArray(families) },
            });
        }

        /// <summary>Reads a manifest.</summary>
        /// <exception cref="ContentFormatException">It is not one, or a later version of the game wrote it.</exception>
        public static PackManifest FromJson(string json)
        {
            BJObject root = ContentJson.Read(json, ContentTrust.Untrusted);
            if (root.GetString("format") != Format || root.GetInt32("version") != Version)
            {
                throw new ContentFormatException("format", "not a " + Format + " of version " + Version);
            }

            if (!root.TryGetInt32("converter", out int converter) || !root.TryGetObject("source", out BJObject source)
                || !source.TryGetString("edition", out string edition) || !source.TryGetBool("patched", out bool patched)
                || !root.TryGetArray("families", out BJArray list))
            {
                throw new ContentFormatException(string.Empty, "a pack needs converter, source and families");
            }

            var families = new List<PackFamily>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                if (!list[i].TryGetObject(out BJObject family) || !family.TryGetString("id", out string id)
                    || !family.TryGetString("file", out string file) || !family.TryGetString("hash", out string hash) || !IsFileName(file))
                {
                    throw new ContentFormatException("families[" + i + "]", "a family needs an id, a file of the pack's folder and a hash");
                }

                families.Add(new PackFamily(id, file, hash));
            }

            return new PackManifest(converter, new PackSource(edition, patched), families);
        }

        // Inside the pack's folder, never outside it.
        private static bool IsFileName(string file) => file.Length > 0 && file.IndexOf('/') < 0 && file.IndexOf('\\') < 0 && file.IndexOf(':') < 0 && file[0] != '.';
    }
}
