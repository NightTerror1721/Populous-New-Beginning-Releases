using System;
using System.Collections.Generic;
using System.Text;
using Populous.Conversion;
using Populous.Conversion.Pack;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>
    /// The pictures of one family of a pack as textures, made when asked for and kept, with what Unity's import does to the
    /// project's own: a shade mask is one linear channel, and the clear pixels of a smoothed picture take their neighbours' colour.
    /// </summary>
    internal sealed class PackTextures : IDisposable
    {
        private const string MaskSuffix = ".mask.png";

        private readonly Lazy<PackFamilyReader> _family;
        private readonly Dictionary<string, Texture2D> _made = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private readonly Dictionary<Texture2D, string> _keys = new Dictionary<Texture2D, string>();

        /// <summary>The pictures of the family <paramref name="open"/> reads, on first use.</summary>
        public PackTextures(Func<PackFamilyReader> open)
        {
            _family = new Lazy<PackFamilyReader>(open);
        }

        /// <summary>The family's file.</summary>
        public PackFamilyReader Family => _family.Value;

        /// <summary>The picture <paramref name="key"/>, or null when the pack has none.</summary>
        /// <param name="key">Its key.</param>
        /// <param name="readable">Keeps the pixels for the CPU. The first call for a key decides.</param>
        /// <param name="bleed">Gives the clear pixels the colour of the nearest drawn ones, for pictures that get smoothed.</param>
        public Texture2D Get(string key, bool readable = false, bool bleed = false)
        {
            if (_made.TryGetValue(key, out Texture2D texture))
            {
                return texture;
            }

            if (Family.Contains(key, PackEntryKind.Image))
            {
                ImageData image = Family.Image(key, out ImageUse use);
                texture = key.EndsWith(MaskSuffix, StringComparison.Ordinal) ? Mask(image) : Picture(bleed ? AlphaBleed.Apply(image) : image);
                texture.name = NameOf(key);
                texture.hideFlags = HideFlags.DontSave;
                texture.filterMode = use.Filter == PackImageFilter.Bilinear ? FilterMode.Bilinear : FilterMode.Point;
                texture.wrapModeU = WrapOf(use.WrapU);
                texture.wrapModeV = WrapOf(use.WrapV);
                texture.Apply(false, !readable);
                _keys[texture] = key;
            }

            _made[key] = texture;
            return texture;
        }

        /// <summary>The text <paramref name="key"/> (UTF-8), or null.</summary>
        public string Text(string key) => Family.Contains(key, PackEntryKind.Data) ? Encoding.UTF8.GetString(Family.Data(key)) : null;

        /// <summary>Destroys <paramref name="texture"/> if it was made here; it is made again when asked for.</summary>
        public bool Release(Texture2D texture)
        {
            if (texture == null || !_keys.TryGetValue(texture, out string key))
            {
                return false;
            }

            _keys.Remove(texture);
            _made.Remove(key);
            UnityObjects.Destroy(texture);
            return true;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (Texture2D texture in _keys.Keys)
            {
                UnityObjects.Destroy(texture);
            }

            _keys.Clear();
            _made.Clear();
        }

        /// <summary>The file name of <paramref name="key"/>, without folder and extension.</summary>
        public static string NameOf(string key) => System.IO.Path.GetFileNameWithoutExtension(key);

        private static TextureWrapMode WrapOf(PackImageWrap wrap) => wrap == PackImageWrap.Repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

        private static Texture2D Picture(ImageData image)
        {
            var texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false, false);
            texture.SetPixelData(image.Rgba, 0);
            return texture;
        }

        private static Texture2D Mask(ImageData image)
        {
            var red = new byte[image.Width * image.Height];
            for (int i = 0; i < red.Length; i++)
            {
                red[i] = image.Rgba[i * 4];
            }

            var texture = new Texture2D(image.Width, image.Height, TextureFormat.R8, false, true);
            texture.SetPixelData(red, 0);
            return texture;
        }
    }
}
