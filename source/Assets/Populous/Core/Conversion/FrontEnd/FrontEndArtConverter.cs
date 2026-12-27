using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Conversion.Sprites;
using Populous.Formats.Binary;
using Populous.Formats.Graphics;

namespace Populous.Conversion.FrontEnd
{
    /// <summary>
    /// The front end's pictures: backgrounds <c>background-N</c> (<c>febackgN.dat</c> through <c>fepalN.dat</c>), the logo
    /// <c>logo-LANG</c> and its shadow <c>logo-shadow-LANG</c> (levels 0-30 → black at 1 − fade), the cursor-light frames
    /// <c>cursor-light-K</c> (levels 32-63 → white at fade − 1) and the arrow <c>pointer</c>.
    /// </summary>
    public static class FrontEndArtConverter
    {
        /// <summary>Folder of the pictures.</summary>
        public const string Folder = "Resources/Ui/FrontEnd";

        /// <summary>Width of a background.</summary>
        public const int BackgroundWidth = 640;

        /// <summary>Height of a background.</summary>
        public const int BackgroundHeight = 480;

        private const int Backgrounds = 5;

        private static readonly string[] Languages = { "en", "fr", "sp", "ja", "ch", "tc" };

        // Measured fade0 luminance factor by level; between points it is interpolated.
        private static readonly int[] FadeLevels = { 0, 8, 16, 24, 32, 40, 48, 56, 63 };
        private static readonly float[] FadeFactors = { 0.38f, 0.54f, 0.70f, 0.86f, 1.00f, 1.17f, 1.30f, 1.65f, 1.97f };

        /// <summary>The pictures the copy has.</summary>
        /// <exception cref="OriginalFileMissingException">The menus' palette is missing.</exception>
        /// <exception cref="OriginalFormatException">A file is damaged.</exception>
        public static IReadOnlyList<ConvertedImage> Convert(IOriginalFiles files, List<string> notes)
        {
            OriginalPalette palette = FrontEndFiles.Palette(files, FrontEndFiles.MainPalette)
                ?? throw new OriginalFileMissingException(FrontEndFiles.Folder + FrontEndFiles.MainPalette);
            var images = new List<ConvertedImage>();
            for (int n = 0; n < Backgrounds; n++)
            {
                string number = n.ToString(CultureInfo.InvariantCulture);
                string file = FrontEndFiles.Folder + "febackg" + number + ".dat";
                OriginalPalette colours = FrontEndFiles.Palette(files, "fepal" + number + ".dat");
                if (colours != null && files.Exists(file))
                {
                    Add("background-" + number, Background(files.Read(file), file, colours));
                }
                else
                {
                    notes.Add("no " + file + " or its palette");
                }
            }

            foreach (string language in Languages)
            {
                AddFirst("logo-" + language, "felgsp" + language + ".spr", s => SpriteImages.Plain(s, palette));
                AddFirst("logo-shadow-" + language, "felgsd" + language + ".spr", s => Levels(s, false));
            }

            OriginalSpriteBank cursor = FrontEndFiles.Bank(files, "fecursor.spr");
            for (int k = 0; cursor != null && k < cursor.Count; k++)
            {
                Add("cursor-light-" + k.ToString(CultureInfo.InvariantCulture), Levels(cursor[k], true));
            }

            AddFirst("pointer", "fepointe.spr", s => SpriteImages.Plain(s, palette));
            return images;

            void Add(string name, ImageData image) => images.Add(new ConvertedImage(Folder + "/" + name + ".png", image));

            void AddFirst(string name, string file, Func<OriginalSprite, ImageData> convert)
            {
                OriginalSpriteBank bank = FrontEndFiles.Bank(files, file);
                if (bank != null && bank.Count > 0)
                {
                    Add(name, convert(bank[0]));
                }
                else
                {
                    notes.Add("no " + FrontEndFiles.Folder + file);
                }
            }
        }

        /// <summary>Luminance factor of level <paramref name="level"/> (0 … 63).</summary>
        public static float Fade(int level)
        {
            level = Math.Max(0, Math.Min(63, level));
            for (int i = 1; i < FadeLevels.Length; i++)
            {
                if (level <= FadeLevels[i])
                {
                    float t = (level - FadeLevels[i - 1]) / (float)(FadeLevels[i] - FadeLevels[i - 1]);
                    return FadeFactors[i - 1] + ((FadeFactors[i] - FadeFactors[i - 1]) * t);
                }
            }

            return FadeFactors[FadeFactors.Length - 1];
        }

        // A light (white, alpha = fade − 1) or a shadow (black, alpha = 1 − fade).
        private static ImageData Levels(OriginalSprite sprite, bool light)
        {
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

                    float fade = Fade(sprite.IndexAt(x, y));
                    float alpha = Math.Max(0f, Math.Min(1f, light ? fade - 1f : 1f - fade));
                    int o = row + (x * 4);
                    rgba[o] = rgba[o + 1] = rgba[o + 2] = light ? (byte)255 : (byte)0;
                    // The casts cut the product to 32 bits, which Mono may keep wider: 0.3 is on the edge between two bytes.
                    rgba[o + 3] = (byte)Math.Round((double)(float)(alpha * 255f));
                }
            }

            return new ImageData(sprite.Width, sprite.Height, rgba);
        }

        private static ImageData Background(byte[] pixels, string file, OriginalPalette palette)
        {
            const int Pixels = BackgroundWidth * BackgroundHeight;
            if (pixels.Length < Pixels)
            {
                throw new OriginalFormatException(file, pixels.Length, "a background has " + Pixels + " pixels");
            }

            var rgba = new byte[Pixels * 4];
            for (int i = 0; i < Pixels; i++)
            {
                int row = BackgroundHeight - 1 - (i / BackgroundWidth);
                int o = ((row * BackgroundWidth) + (i % BackgroundWidth)) * 4;
                rgba[o] = palette.R(pixels[i]);
                rgba[o + 1] = palette.G(pixels[i]);
                rgba[o + 2] = palette.B(pixels[i]);
                rgba[o + 3] = 255;
            }

            return new ImageData(BackgroundWidth, BackgroundHeight, rgba);
        }
    }
}
