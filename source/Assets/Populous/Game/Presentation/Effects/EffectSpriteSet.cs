using System;
using System.Collections.Generic;
using Populous.Assets;
using UnityEngine;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// The effect strips imported from the original (plan F10.3) under <c>Resources/Fx/Effects</c>: the manifest
    /// <c>effect-sprites.json</c> and one PNG per frame (<c>id-NN</c>). Missing strips are reported by <see cref="Missing"/>.
    /// </summary>
    public sealed class EffectSpriteSet : IDisposable
    {
        /// <summary>Resources folder of the strips.</summary>
        public const string ResourceFolder = "Fx/Effects";

        /// <summary>Name of the manifest (without extension).</summary>
        public const string ManifestName = "effect-sprites";

        /// <summary>
        /// The strips imported once per tribe slot with the 1.5's tint (<c>family-1</c> … <c>family-8</c>; flat colour, the
        /// alpha carries the shape): the shield's three layers and the announcements' sparkles.
        /// </summary>
        public static readonly string[] TintedFamilies = { "shield", "shield-layer-1", "shield-layer-2", "announce-sparkle", "announce-spark" };

        /// <summary>The shade a colour that is not classic tints those strips with (the 1.5's blue and red ones are shade 5).</summary>
        public const int TintShade = 5;

        private readonly Dictionary<string, EffectStrip> _strips = new Dictionary<string, EffectStrip>(StringComparer.Ordinal);
        private readonly Dictionary<string, EffectStrip> _imported = new Dictionary<string, EffectStrip>(StringComparer.Ordinal);
        private readonly Dictionary<string, EffectStrip> _tinted = new Dictionary<string, EffectStrip>(StringComparer.Ordinal);

        /// <summary>Strips loaded.</summary>
        public int Count => _strips.Count;

        /// <summary>Strips named by the manifest whose frames are not there.</summary>
        public List<string> Missing { get; } = new List<string>();

        /// <summary>The frame file name of strip <paramref name="id"/>, frame <paramref name="frame"/>.</summary>
        public static string FrameName(string id, int frame) => id + "-" + frame.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Loads the strips of <paramref name="sprites"/> (an empty set when it has no manifest).</summary>
        public static EffectSpriteSet Load(IGameSprites sprites)
        {
            var set = new EffectSpriteSet();
            string manifest = sprites.Text(ResourceFolder + "/" + ManifestName);
            if (manifest == null)
            {
                return set;
            }

            ManifestDto dto = JsonUtility.FromJson<ManifestDto>(manifest);
            foreach (StripDto strip in dto?.strips ?? Array.Empty<StripDto>())
            {
                var frames = new Texture2D[Math.Max(1, strip.frames)];
                bool complete = true;
                for (int f = 0; f < frames.Length; f++)
                {
                    frames[f] = sprites.Texture(ResourceFolder + "/" + FrameName(strip.id, f));
                    complete &= frames[f] != null;
                }

                if (!complete)
                {
                    set.Missing.Add(strip.id);
                    continue;
                }

                set._strips[strip.id] = new EffectStrip(strip.id, frames, ParseBlend(strip.blend), strip.loops, strip.anchor);
            }

            return set;
        }

        /// <summary>Adds a strip (tests and generated looks).</summary>
        public void Add(EffectStrip strip) => _strips[strip.Id] = strip;

        /// <summary>The source strip of a tinted family (read on the CPU: its frames are imported readable).</summary>
        public static string TintSource(string family) => family + "-1";

        /// <summary>
        /// Gives each tribe's tinted strips (<see cref="TintedFamilies"/>) the colour of <paramref name="palette"/> (plan F19.4.5,
        /// Q4 b): a classic colour shows the 1.5's own strip of that colour's tribe; any other colour a copy of
        /// <see cref="TintSource"/> in its shade <see cref="TintShade"/> (made once per colour). Null restores the imported strips.
        /// A source that is not readable keeps the imported strip.
        /// </summary>
        public void ApplyPalette(Populous.Data.Appearance.TribePalette palette)
        {
            foreach (string family in TintedFamilies)
            {
                for (int raw = 1; raw <= Populous.Core.Identity.TribeId.MaxTribes; raw++)
                {
                    string id = family + "-" + raw.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (!Imported(id, out EffectStrip own))
                    {
                        continue;
                    }

                    _strips[id] = palette != null ? Tinted(family, own, palette, Populous.Core.Identity.TribeId.FromRaw(raw)) : own;
                }
            }
        }

        private bool Imported(string id, out EffectStrip strip)
        {
            if (_imported.TryGetValue(id, out strip))
            {
                return true;
            }

            if (!_strips.TryGetValue(id, out strip))
            {
                return false;
            }

            _imported[id] = strip;
            return true;
        }

        private EffectStrip Tinted(string family, EffectStrip own, Populous.Data.Appearance.TribePalette palette, Populous.Core.Identity.TribeId tribe)
        {
            int classic = palette.ClassicIndex(tribe);
            if (classic >= 0)
            {
                string classicId = family + "-" + (classic + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                return Imported(classicId, out EffectStrip strip) ? strip : own;
            }

            if (!palette.TryShade(tribe, TintShade, out uint rgb) || !Imported(TintSource(family), out EffectStrip source))
            {
                return own;
            }

            string key = family + "#" + rgb.ToString("X6", System.Globalization.CultureInfo.InvariantCulture);
            if (_tinted.TryGetValue(key, out EffectStrip made))
            {
                return made ?? own;
            }

            made = Recolour(source, key, new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
            _tinted[key] = made;
            return made ?? own;
        }

        // A copy of a flat-colour strip in another colour (alpha kept), or null when its frames cannot be read.
        private static EffectStrip Recolour(EffectStrip source, string id, Color32 colour)
        {
            var frames = new Texture2D[source.Frames.Length];
            for (int f = 0; f < frames.Length; f++)
            {
                Texture2D from = source.Frames[f];
                if (from == null || !from.isReadable)
                {
                    for (int k = 0; k < f; k++)
                    {
                        UnityEngine.Object.Destroy(frames[k]);
                    }

                    return null;
                }

                Color32[] texels = from.GetPixels32();
                for (int i = 0; i < texels.Length; i++)
                {
                    texels[i] = new Color32(colour.r, colour.g, colour.b, texels[i].a);
                }

                var copy = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false)
                {
                    name = from.name + " " + id,
                    filterMode = from.filterMode,
                    wrapMode = from.wrapMode,
                    hideFlags = HideFlags.DontSave,
                };
                copy.SetPixels32(texels);
                copy.Apply(false, false);
                frames[f] = copy;
            }

            return new EffectStrip(id, frames, source.Blend, source.Loops, source.Anchor);
        }

        /// <summary>
        /// Destroys the recoloured copies made by <see cref="ApplyPalette"/> (the imported frames belong to the resources) and
        /// restores the imported strips. First release: each match made ~240 copies that outlived its scene.
        /// </summary>
        public void Dispose()
        {
            foreach (EffectStrip made in _tinted.Values)
            {
                if (made == null)
                {
                    continue;
                }

                foreach (Texture2D frame in made.Frames)
                {
                    if (frame == null)
                    {
                        continue;
                    }

                    if (Application.isPlaying)
                    {
                        UnityEngine.Object.Destroy(frame);
                    }
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(frame); // edit-mode tests
                    }
                }
            }

            _tinted.Clear();
            foreach (KeyValuePair<string, EffectStrip> own in _imported)
            {
                _strips[own.Key] = own.Value;
            }
        }

        /// <summary>A strip by name.</summary>
        public bool TryGet(string id, out EffectStrip strip) => _strips.TryGetValue(id ?? string.Empty, out strip);

        private static EffectBlend ParseBlend(string blend) =>
            blend == "ghost" ? EffectBlend.Ghost : blend == "tinted" ? EffectBlend.Tinted : EffectBlend.Opaque; // "mask": opaque white

        [Serializable]
        private sealed class ManifestDto
        {
            public StripDto[] strips;
        }

        [Serializable]
        private sealed class StripDto
        {
            public string id;
            public int frames;
            public string blend;
            public bool loops;
            public int width;
            public int height;
            public int anchor;
        }
    }
}
