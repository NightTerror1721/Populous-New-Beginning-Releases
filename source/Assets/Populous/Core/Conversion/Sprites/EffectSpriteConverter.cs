using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Populous.Formats.Graphics;

namespace Populous.Conversion.Sprites
{
    /// <summary>
    /// Every effect strip and fixed sprite of <see cref="OriginalEffectSprites"/> (plan F10.3) from <c>data/hfx0-0.dat</c>, the
    /// shield's strips (one tint a tribe) and the manifest the effect views read: frames, blend, loop, size and anchor.
    /// </summary>
    public sealed class EffectSpriteConverter
    {
        /// <summary>Folder of the frames.</summary>
        public const string Folder = "Resources/Fx/Effects";

        /// <summary>The manifest's path.</summary>
        public const string ManifestPath = Folder + "/effect-sprites.json";

        private const int FixedAnchor = 32;

        private readonly List<ConvertedImage> _images = new List<ConvertedImage>();
        private readonly List<string> _notes = new List<string>();
        private readonly StringBuilder _entries = new StringBuilder();
        private readonly OriginalPalette _palette;
        private readonly byte[] _tint = TintTables.TableOf(0);
        private readonly byte[] _ghost;

        private EffectSpriteConverter(IOriginalFiles files)
        {
            OriginalSpriteBank bank = SpriteImages.ReadBank(files, OriginalEffectSprites.Bank);
            _palette = SpriteImages.ReadPalette(files);
            _ghost = SpriteImages.ReadGhostTable(files);
            foreach (OriginalEffectStrip strip in OriginalEffectSprites.Strips)
            {
                AddStrip(bank, strip.Id, strip.Frames, strip.SpriteOf, strip.Blend, strip.Variant, strip.Loops, strip.Anchor);
            }

            foreach (KeyValuePair<string, int> sprite in OriginalEffectSprites.Fixed)
            {
                bool tinted = OriginalEffectSprites.TintedFixed.TryGetValue(sprite.Key, out int variant);
                if (SpriteImages.Has(bank, sprite.Value))
                {
                    AddStrip(bank, sprite.Key, 1, _ => sprite.Value, tinted ? EffectSpriteBlend.Tinted : EffectSpriteBlend.Opaque, variant, true, FixedAnchor);
                }
                else
                {
                    _notes.Add(bank.SourceName + " has no sprite " + sprite.Value + " (" + sprite.Key + ")");
                }
            }

            AddShields(files, bank);
            Manifest = "{\n  \"strips\": [\n" + _entries + "\n  ]\n}\n";
        }

        /// <summary>The frames.</summary>
        public IReadOnlyList<ConvertedImage> Images => _images;

        /// <summary>The manifest (JSON).</summary>
        public string Manifest { get; }

        /// <summary>Sprites the banks lack.</summary>
        public IReadOnlyList<string> Notes => _notes;

        /// <summary>Converts a copy's effects.</summary>
        /// <exception cref="OriginalFileMissingException">The bank or the palette is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public static EffectSpriteConverter Read(IOriginalFiles files) =>
            new EffectSpriteConverter(files ?? throw new ArgumentNullException(nameof(files)));

        // The shield: effect-bank sprites, one tinted strip a tribe; tribes 5-8 from the second bank when it has them. Anchor
        // 0: the 1.5 blits it with its top at the raised point (x − w/2, y unchanged).
        private void AddShields(IOriginalFiles files, OriginalSpriteBank first)
        {
            string secondName = OriginalEffectSprites.ShieldBanks[1];
            OriginalSpriteBank second = files.Exists(SpriteImages.DataFolder + secondName) ? SpriteImages.ReadBank(files, secondName) : null;
            if (second != null && !second.Contains(OriginalEffectSprites.ShieldSprites[0]))
            {
                second = null;
            }

            for (int tribe = 1; tribe <= OriginalEffectSprites.TribeColourBytes.Count; tribe++)
            {
                OriginalSpriteBank bank = tribe > 4 && second != null ? second : first;
                for (int layer = 0; layer < OriginalEffectSprites.ShieldLayers; layer++)
                {
                    int offset = layer * OriginalEffectSprites.ShieldLayerSpriteStep;
                    AddStrip(bank, OriginalEffectSprites.ShieldStrip(layer, tribe), OriginalEffectSprites.ShieldSprites.Count,
                        f => OriginalEffectSprites.ShieldSprites[f] + offset, EffectSpriteBlend.Tinted, OriginalEffectSprites.TribeTintVariant(tribe), true, 0);
                }
            }
        }

        private void AddStrip(OriginalSpriteBank bank, string id, int frames, Func<int, int> spriteOf, EffectSpriteBlend blend, int variant, bool loops,
            int anchor)
        {
            int width = 0;
            int height = 0;
            for (int f = 0; f < frames; f++)
            {
                int index = spriteOf(f);
                if (!SpriteImages.Has(bank, index))
                {
                    _notes.Add(bank.SourceName + " has no sprite " + index + " (" + id + ")");
                    continue;
                }

                OriginalSprite sprite = bank[index];
                _images.Add(new ConvertedImage(Folder + "/" + id + "-" + f.ToString("D2", CultureInfo.InvariantCulture) + ".png",
                    SpriteImages.Blended(sprite, _palette, blend, variant, _tint, _ghost)));
                width = Math.Max(width, sprite.Width);
                height = Math.Max(height, sprite.Height);
            }

            _entries.Append(_entries.Length == 0 ? string.Empty : ",\n").Append("    { \"id\": \"").Append(id).Append("\", \"frames\": ").Append(Text(frames))
                .Append(", \"blend\": \"").Append(blend.ToString().ToLowerInvariant()).Append("\", \"loops\": ").Append(loops ? "true" : "false")
                .Append(", \"width\": ").Append(Text(width)).Append(", \"height\": ").Append(Text(height)).Append(", \"anchor\": ").Append(Text(anchor))
                .Append(" }");
        }

        private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
