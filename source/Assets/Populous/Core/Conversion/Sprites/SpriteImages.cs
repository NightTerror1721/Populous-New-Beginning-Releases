using System;
using Populous.Formats.Graphics;

namespace Populous.Conversion.Sprites
{
    /// <summary>Sprites of the original as pictures: index 0 clear, the rest through the palette, a tint table or a ramp. Pure.</summary>
    public static class SpriteImages
    {
        /// <summary>The palette of the sprite banks in <c>data</c>.</summary>
        public const string PaletteFile = "data/pal0-0.dat";

        /// <summary>The original's folder of the sprite banks.</summary>
        public const string DataFolder = "data/";

        /// <summary>The palette of <see cref="PaletteFile"/>.</summary>
        public static OriginalPalette ReadPalette(IOriginalFiles files) => WorldGraphicsReader.ReadPalette(files.Read(PaletteFile), "pal0-0.dat");

        /// <summary>The sprite bank <paramref name="name"/> of <c>data</c>.</summary>
        public static OriginalSpriteBank ReadBank(IOriginalFiles files, string name) => SpriteBankReader.Read(files.Read(DataFolder + name), name);

        /// <summary>The table for negative tint offsets (<c>ghost0-0.dat</c>), or null when the copy lacks it or it is damaged.</summary>
        public static byte[] ReadGhostTable(IOriginalFiles files)
        {
            const string Path = DataFolder + OriginalEffectSprites.GhostTable;
            byte[] table = files.Exists(Path) ? files.Read(Path) : null;
            return table != null && table.Length == TintTables.TableBytes ? table : null;
        }

        /// <summary>True when <paramref name="bank"/> has a drawable sprite at <paramref name="index"/>.</summary>
        public static bool Has(OriginalSpriteBank bank, int index) => bank.Contains(index) && bank[index].Width > 0 && bank[index].Height > 0;

        /// <summary>The sprite in its palette colours, opaque.</summary>
        public static ImageData Plain(OriginalSprite sprite, OriginalPalette palette) =>
            Blended(sprite, palette, EffectSpriteBlend.Opaque, 0, null, null);

        /// <summary>The sprite as the 1.5's hardware renderer decodes it for <paramref name="blend"/>.</summary>
        /// <param name="sprite">The sprite.</param>
        /// <param name="palette">Its palette.</param>
        /// <param name="blend">How it is drawn over the screen.</param>
        /// <param name="variant">Tint variant (<see cref="EffectSpriteBlend.Tinted"/> only).</param>
        /// <param name="tint">A table of <see cref="TintTables"/> (tinted only).</param>
        /// <param name="ghost">The table for negative offsets, may be null.</param>
        public static ImageData Blended(OriginalSprite sprite, OriginalPalette palette, EffectSpriteBlend blend, int variant, byte[] tint, byte[] ghost)
        {
            bool tinted = blend == EffectSpriteBlend.Tinted;
            bool anyHigh = tinted && OriginalEffectSprites.HasHighIndex(sprite);
            var rgba = new byte[sprite.Width * sprite.Height * 4];
            for (int y = 0; y < sprite.Height; y++)
            {
                int row = (sprite.Height - 1 - y) * sprite.Width * 4; // bottom-up
                for (int x = 0; x < sprite.Width; x++)
                {
                    if (!sprite.IsOpaque(x, y))
                    {
                        continue;
                    }

                    byte colour = blend == EffectSpriteBlend.Mask ? (byte)OriginalEffectSprites.CircleColour : sprite.IndexAt(x, y);
                    byte alpha = blend == EffectSpriteBlend.Ghost ? OriginalEffectSprites.GhostAlpha : (byte)255;
                    if (tinted)
                    {
                        OriginalEffectSprites.DecodeTinted(colour, variant, anyHigh, tint, ghost, out colour, out alpha);
                    }

                    int o = row + (x * 4);
                    rgba[o] = palette.R(colour);
                    rgba[o + 1] = palette.G(colour);
                    rgba[o + 2] = palette.B(colour);
                    rgba[o + 3] = alpha;
                }
            }

            return new ImageData(sprite.Width, sprite.Height, rgba);
        }

        /// <summary>A chimney smoke sprite: its indices are blend strengths (the smoke ramp), given as white with that strength as alpha.</summary>
        public static ImageData Smoke(OriginalSprite sprite)
        {
            const int Span = HfxSprites.SmokeRampLast - HfxSprites.SmokeRampFirst + 1;
            var rgba = new byte[sprite.Width * sprite.Height * 4];
            for (int y = 0; y < sprite.Height; y++)
            {
                int row = (sprite.Height - 1 - y) * sprite.Width * 4;
                for (int x = 0; x < sprite.Width; x++)
                {
                    if (!sprite.IsOpaque(x, y))
                    {
                        continue;
                    }

                    int strength = Math.Max(0, Math.Min(Span, sprite.IndexAt(x, y) - HfxSprites.SmokeRampFirst + 1));
                    int o = row + (x * 4);
                    rgba[o] = rgba[o + 1] = rgba[o + 2] = 255;
                    rgba[o + 3] = (byte)(255 * strength / Span);
                }
            }

            return new ImageData(sprite.Width, sprite.Height, rgba);
        }

        /// <summary>
        /// Scale2x (EPX): each pixel becomes 2 × 2, a corner taking a neighbour's colour where two neighbours agree and the
        /// opposite ones differ, so diagonals stay clean and flat areas stay flat.
        /// </summary>
        public static ImageData Scale2x(ImageData image)
        {
            byte[] rgba = image.Rgba;
            int width = image.Width, height = image.Height;
            var output = new byte[width * height * 16];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int p = Pixel(image, x, y);
                    int a = Pixel(image, x, y - 1);
                    int b = Pixel(image, x + 1, y);
                    int c = Pixel(image, x - 1, y);
                    int d = Pixel(image, x, y + 1);
                    int e0 = p, e1 = p, e2 = p, e3 = p;
                    if (!Same(rgba, a, d) && !Same(rgba, c, b))
                    {
                        e0 = Same(rgba, c, a) ? a : p;
                        e1 = Same(rgba, a, b) ? b : p;
                        e2 = Same(rgba, d, c) ? c : p;
                        e3 = Same(rgba, b, d) ? d : p;
                    }

                    int o = ((y * 2 * width * 2) + (x * 2)) * 4;
                    Buffer.BlockCopy(rgba, e0, output, o, 4);
                    Buffer.BlockCopy(rgba, e1, output, o + 4, 4);
                    Buffer.BlockCopy(rgba, e2, output, o + (width * 8), 4);
                    Buffer.BlockCopy(rgba, e3, output, o + (width * 8) + 4, 4);
                }
            }

            return new ImageData(width * 2, height * 2, output);
        }

        // Byte offset of a pixel, clamped to the picture (edges repeat).
        private static int Pixel(ImageData image, int x, int y)
        {
            x = Math.Max(0, Math.Min(image.Width - 1, x));
            y = Math.Max(0, Math.Min(image.Height - 1, y));
            return ((y * image.Width) + x) * 4;
        }

        private static bool Same(byte[] rgba, int i, int j) =>
            rgba[i] == rgba[j] && rgba[i + 1] == rgba[j + 1] && rgba[i + 2] == rgba[j + 2] && rgba[i + 3] == rgba[j + 3];
    }
}
