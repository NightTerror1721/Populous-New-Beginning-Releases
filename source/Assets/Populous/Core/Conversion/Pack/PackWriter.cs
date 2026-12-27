using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Conversion.Models;

namespace Populous.Conversion.Pack
{
    /// <summary>Collects the entries of one family and makes its file, a BinJson2 container.</summary>
    public sealed class PackWriter : IPackWriter
    {
        private readonly BJArray _entries = new BJArray();
        private readonly HashSet<string> _keys = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Entries so far.</summary>
        public int Count => _entries.Count;

        /// <inheritdoc/>
        public void Image(string key, ImageData image, in ImageUse use)
        {
            BJObject entry = Add(key, PackEntryKind.Image, (image ?? throw new ArgumentNullException(nameof(image))).Rgba);
            entry.Add("width", image.Width);
            entry.Add("height", image.Height);
            entry.Add("filter", (int)use.Filter);
            entry.Add("wrapU", (int)use.WrapU);
            entry.Add("wrapV", (int)use.WrapV);
            entry.Add("ppu", use.PixelsPerUnit);
        }

        /// <inheritdoc/>
        public void Mesh(string key, MeshData mesh) =>
            Add(key, PackEntryKind.Mesh, PackMeshCodec.Write(mesh ?? throw new ArgumentNullException(nameof(mesh))));

        /// <inheritdoc/>
        public void Sound(string key, SoundData sound)
        {
            if (sound == null)
            {
                throw new ArgumentNullException(nameof(sound));
            }

            var bytes = new byte[sound.Samples.Length * 2];
            for (int i = 0; i < sound.Samples.Length; i++)
            {
                bytes[i * 2] = (byte)sound.Samples[i];
                bytes[(i * 2) + 1] = (byte)(sound.Samples[i] >> 8);
            }

            BJObject entry = Add(key, PackEntryKind.Sound, bytes);
            entry.Add("channels", sound.Channels);
            entry.Add("frequency", sound.Frequency);
        }

        /// <inheritdoc/>
        public void Data(string key, byte[] bytes) => Add(key, PackEntryKind.Data, bytes ?? throw new ArgumentNullException(nameof(bytes)));

        /// <summary>The family's file.</summary>
        public byte[] ToFile()
        {
            using (var sections = new BJSectionsWriter())
            {
                sections.Add(PackFormat.EntriesSection, PackFormat.FamilyVersion, BJValue.FromArray(_entries));

                // The entries are compressed one by one already.
                return BJContainer.Encode(sections, new BJEncodeOptions(PackFormat.FamilyKind, PackFormat.FamilyVersion, BJCompression.None));
            }
        }

        private BJObject Add(string key, PackEntryKind kind, byte[] bytes)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("an entry needs a key", nameof(key));
            }

            if (!_keys.Add(key))
            {
                throw new ArgumentException("two entries are called " + key, nameof(key));
            }

            var entry = new BJObject
            {
                { "key", key },
                { "kind", (int)kind },
                { "length", bytes.Length },
                { "bytes", BJValue.FromBinary(PackCompression.Compress(bytes)) },
            };
            _entries.Add(BJValue.FromObject(entry));
            return entry;
        }
    }
}
