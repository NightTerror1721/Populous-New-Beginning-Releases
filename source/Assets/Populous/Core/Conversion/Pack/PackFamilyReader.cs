using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Conversion.Models;
using Populous.Data.Content;

namespace Populous.Conversion.Pack
{
    /// <summary>The entries of one family file. It keeps them compressed and expands one each time it is asked for.</summary>
    public sealed class PackFamilyReader
    {
        private readonly Dictionary<string, BJObject> _entries = new Dictionary<string, BJObject>(StringComparer.Ordinal);
        private readonly List<string> _keys = new List<string>();

        /// <summary>Opens a family's file.</summary>
        /// <exception cref="ContentFormatException">It is not one, or it is damaged.</exception>
        public PackFamilyReader(byte[] file)
        {
            try
            {
                using (BJDocument document = BJContainer.Decode(file, ContentLimits.For(ContentTrust.Official), null, PackFormat.FamilyKind))
                {
                    if (!document.TryGetSection(PackFormat.EntriesSection, out BJSectionInfo section) || section.Version != PackFormat.FamilyVersion)
                    {
                        throw new ContentFormatException(PackFormat.EntriesSection, "missing, or of another version");
                    }

                    BJArray entries = document.ReadSection(PackFormat.EntriesSection).AsArray();
                    for (int i = 0; i < entries.Count; i++)
                    {
                        BJObject entry = entries[i].AsObject();
                        string key = entry["key"].AsString();
                        _entries.Add(key, entry);
                        _keys.Add(key);
                    }
                }
            }
            catch (Exception e) when (e is BJFormatException || e is InvalidOperationException || e is KeyNotFoundException || e is ArgumentException)
            {
                throw new ContentFormatException(string.Empty, "invalid family file: " + e.Message, e);
            }
        }

        /// <summary>Every key, in the order they were written.</summary>
        public IReadOnlyList<string> Keys => _keys;

        /// <summary>True when there is an entry <paramref name="key"/> of kind <paramref name="kind"/>.</summary>
        public bool Contains(string key, PackEntryKind kind) => _entries.TryGetValue(key, out BJObject entry) && KindOf(entry) == kind;

        /// <summary>The kind of entry <paramref name="key"/>.</summary>
        /// <exception cref="KeyNotFoundException">There is none.</exception>
        public PackEntryKind KindOf(string key) =>
            KindOf(_entries.TryGetValue(key, out BJObject entry) ? entry : throw new KeyNotFoundException("the pack has no \"" + key + "\""));

        /// <summary>The picture <paramref name="key"/> and its use.</summary>
        /// <exception cref="KeyNotFoundException">There is none.</exception>
        /// <exception cref="ContentFormatException">It is damaged.</exception>
        public ImageData Image(string key, out ImageUse use)
        {
            BJObject entry = Entry(key, PackEntryKind.Image);
            try
            {
                use = UseOf(entry);
                return new ImageData(entry.GetInt32("width"), entry.GetInt32("height"), BytesOf(key, entry));
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(key, e.Message, e);
            }
        }

        /// <summary>The use of picture <paramref name="key"/>, without expanding it.</summary>
        /// <exception cref="KeyNotFoundException">There is none.</exception>
        /// <exception cref="ContentFormatException">It is damaged.</exception>
        public ImageUse UseOf(string key)
        {
            BJObject entry = Entry(key, PackEntryKind.Image);
            try
            {
                return UseOf(entry);
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(key, e.Message, e);
            }
        }

        /// <summary>The mesh <paramref name="key"/>.</summary>
        /// <exception cref="KeyNotFoundException">There is none.</exception>
        /// <exception cref="ContentFormatException">It is damaged.</exception>
        public MeshData Mesh(string key) => PackMeshCodec.Read(BytesOf(key, Entry(key, PackEntryKind.Mesh)), key);

        /// <summary>The sound <paramref name="key"/>.</summary>
        /// <exception cref="KeyNotFoundException">There is none.</exception>
        /// <exception cref="ContentFormatException">It is damaged.</exception>
        public SoundData Sound(string key)
        {
            BJObject entry = Entry(key, PackEntryKind.Sound);
            byte[] bytes = BytesOf(key, entry);
            var samples = new short[bytes.Length / 2];
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = (short)(bytes[i * 2] | (bytes[(i * 2) + 1] << 8));
            }

            try
            {
                return new SoundData(entry.GetInt32("channels"), entry.GetInt32("frequency"), samples);
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(key, e.Message, e);
            }
        }

        /// <summary>The bytes <paramref name="key"/>.</summary>
        /// <exception cref="KeyNotFoundException">There is none.</exception>
        /// <exception cref="ContentFormatException">They are damaged.</exception>
        public byte[] Data(string key) => BytesOf(key, Entry(key, PackEntryKind.Data));

        private static PackEntryKind KindOf(BJObject entry) => (PackEntryKind)entry.GetInt32("kind", -1);

        private static ImageUse UseOf(BJObject entry) => new ImageUse((PackImageFilter)entry.GetInt32("filter"),
            (PackImageWrap)entry.GetInt32("wrapU"), (PackImageWrap)entry.GetInt32("wrapV"), entry.GetInt32("ppu"));

        private static byte[] BytesOf(string key, BJObject entry)
        {
            int length = entry.GetInt32("length", -1);
            if (length < 0 || length > ContentLimits.For(ContentTrust.Official).MaxBinaryBytes || !entry.TryGetValue("bytes", out BJValue bytes) || !bytes.IsBinary)
            {
                throw new ContentFormatException(key, "needs its bytes and their length");
            }

            return PackCompression.Expand(bytes.AsBinary().ToArray(), length, key);
        }

        private BJObject Entry(string key, PackEntryKind kind) =>
            Contains(key, kind) ? _entries[key] : throw new KeyNotFoundException("the pack has no " + kind + " \"" + key + "\"");
    }
}
