using System;
using System.Collections.Generic;
using Populous.Assets;
using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>
    /// The World View's icons (the names of <c>HfxSprites.WorldView</c>, imported to <c>Resources/Ui/WorldView</c>; Presentation may
    /// not reference Formats, so the list is repeated here and a test keeps both equal): a fixed index per
    /// name for the markers, and their pictures as one texture array (<see cref="Slice"/> pixels a side, the sprite in the
    /// bottom-left corner) with each sprite's size, for the markers' shader.
    /// </summary>
    public static class GlobeIcons
    {
        /// <summary>Side of a slice of the original icons' array, pixels.</summary>
        public const int Slice = 32;

        /// <summary>How much larger the smoothed icons are than the originals (the importer's scale).</summary>
        public const int SmoothScale = 4;

        /// <summary>The Resources folder of the smoothed PNGs (the modern globe).</summary>
        public const string ResourcesFolder = "Ui/WorldView/";

        /// <summary>The Resources folder of the original PNGs (the classic globe).</summary>
        public const string ClassicFolder = "Ui/WorldView/Classic/";

        private static readonly string[] Names = BuildNames();
        private static readonly Dictionary<string, int> Indices = BuildIndices();

        /// <summary>Icons.</summary>
        public static int Count => Names.Length;

        /// <summary>The icon's name at <paramref name="index"/>.</summary>
        public static string NameOf(int index) => Names[index];

        /// <summary>The index of icon <paramref name="name"/>, or −1.</summary>
        public static int IndexOf(string name) => name != null && Indices.TryGetValue(name, out int i) ? i : -1;

        /// <summary>The fight's crossed swords.</summary>
        public static int Fight => Indices["fight"];

        /// <summary>
        /// The icons as an RGBA32 texture array and each one's size in pixels (xy) and share of the slice (zw); null when the
        /// PNGs are not imported (the markers then fall back to plain squares).
        /// </summary>
        /// <param name="sprites">Where the icons come from.</param>
        /// <param name="smooth">The smoothed icons (mipmapped, filtered) or the original pixels (point).</param>
        public static Texture2DArray Load(IGameSprites sprites, bool smooth, out Vector4[] sizes)
        {
            sizes = new Vector4[Count];
            int scale = smooth ? SmoothScale : 1;
            int slice = Slice * scale;
            var array = new Texture2DArray(slice, slice, Count, TextureFormat.RGBA32, smooth, false)
            {
                name = smooth ? "World View icons (smooth)" : "World View icons",
                filterMode = smooth ? FilterMode.Trilinear : FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };

            bool any = false;
            for (int i = 0; i < Count; i++)
            {
                var pixels = new Color32[slice * slice];
                Texture2D sprite = sprites.Texture((smooth ? ResourcesFolder : ClassicFolder) + Names[i]);
                if (sprite != null && sprite.isReadable)
                {
                    any = true;
                    int w = Math.Min(slice, sprite.width), h = Math.Min(slice, sprite.height);
                    Color32[] source = sprite.GetPixels32();
                    for (int y = 0; y < h; y++)
                    {
                        Array.Copy(source, y * sprite.width, pixels, y * slice, w);
                    }

                    // xy: the size on screen in the original's pixels; zw: the share of the slice.
                    sizes[i] = new Vector4(w / (float)scale, h / (float)scale, w / (float)slice, h / (float)slice);
                    sprites.Release(sprite); // copied into the array
                }

                array.SetPixels32(pixels, i, 0);
            }

            if (!any)
            {
                UnityEngine.Object.DestroyImmediate(array);
                return null;
            }

            array.Apply(smooth, true);
            return array;
        }

        private static string[] BuildNames()
        {
            var names = new List<string>
            {
                "tower", "tower-brave", "tower-warrior", "tower-preacher", "tower-spy", "tower-firewarrior", "tower-shaman", "temple",
                "spy-training", "warrior-training", "firewarrior-training", "boathouse", "balloon-hut", "guard-post",
                "vault-of-knowledge", "prison", "building", "totem-pole", "obelisk", "stone-head", "fight",
            };
            for (int i = 0; i < 8; i++)
            {
                names.Add("boat-" + i);
                names.Add("balloon-" + i);
            }

            for (int i = 0; i < 4; i++)
            {
                names.Add("hut-" + i);
            }

            for (int i = 0; i < 5; i++)
            {
                names.Add("hut-2-" + i);
            }

            for (int i = 0; i < 6; i++)
            {
                names.Add("hut-3-" + i);
            }

            names.Sort(StringComparer.Ordinal);
            return names.ToArray();
        }

        private static Dictionary<string, int> BuildIndices()
        {
            var indices = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Names.Length; i++)
            {
                indices[Names[i]] = i;
            }

            return indices;
        }
    }
}
