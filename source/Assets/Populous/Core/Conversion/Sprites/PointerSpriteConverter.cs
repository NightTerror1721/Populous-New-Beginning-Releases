using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Formats.Graphics;

namespace Populous.Conversion.Sprites
{
    /// <summary>The game pointer, the order icons, the selected count's digits and the selection's marks (<see cref="PointerSprites"/>).</summary>
    public static class PointerSpriteConverter
    {
        /// <summary>Folder of the marks.</summary>
        public const string Folder = "Art/Interface";

        /// <summary>Folder of the pointer, its icons and digits.</summary>
        public const string CursorFolder = Folder + "/Cursor";

        // The part of the sparkle's 100 × 100 cell all its frames fit in, from the top left.
        private const int SparkleLeft = 33, SparkleTop = 54, SparkleSize = 31;

        /// <summary>The pictures; <paramref name="notes"/> gets the sprites the banks lack.</summary>
        /// <exception cref="OriginalFileMissingException">A bank or the palette is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public static IReadOnlyList<ConvertedImage> Convert(IOriginalFiles files, List<string> notes)
        {
            OriginalSpriteBank pointer = SpriteImages.ReadBank(files, SpellUiSprites.PointerBank);
            OriginalSpriteBank hfx = SpriteImages.ReadBank(files, SpellUiSprites.HfxBank);
            OriginalSpriteBank digits = SpriteImages.ReadBank(files, PointerSprites.DigitBank);
            OriginalPalette palette = SpriteImages.ReadPalette(files);
            Func<OriginalSprite, ImageData> plain = s => SpriteImages.Plain(s, palette);
            var images = new List<ConvertedImage>();
            Add(CursorFolder + "/pointer-arrow", pointer, PointerSprites.Arrow, plain);
            for (int number = 2; number <= PointerSprites.LastQueueNumber; number++)
            {
                Add(Numbered(CursorFolder + "/pointer-queue", number), pointer, PointerSprites.FirstQueueArrow + number - 2, plain);
            }

            foreach (KeyValuePair<string, (int First, int Frames)> order in PointerSprites.Orders)
            {
                for (int i = 0; i < order.Value.Frames; i++)
                {
                    Add(Numbered(CursorFolder + "/" + order.Key, i), pointer, order.Value.First + i, plain);
                }
            }

            for (int digit = 0; digit < 10; digit++)
            {
                Add(Numbered(CursorFolder + "/count-digit", digit), digits, PointerSprites.FirstDigit + digit, plain);
            }

            Add(CursorFolder + "/order-invalid", hfx, PointerSprites.Invalid, plain);
            Add(Folder + "/selected-star", hfx, PointerSprites.Star, plain);
            for (int i = 0; i < PointerSprites.SparkleFrames; i++)
            {
                Add(Numbered(Folder + "/destination-sparkle", i), hfx, PointerSprites.FirstSparkle + i, Sparkle);
            }

            return images;

            void Add(string name, OriginalSpriteBank bank, int index, Func<OriginalSprite, ImageData> convert)
            {
                if (SpriteImages.Has(bank, index))
                {
                    images.Add(new ConvertedImage(name + ".png", convert(bank[index])));
                }
                else
                {
                    notes.Add(bank.SourceName + " has no sprite " + index + " (" + name + ")");
                }
            }
        }

        /// <summary>
        /// A frame of the sparkle: a warm grey as light and as solid as the place of its index in the ramp, so it looks the same
        /// in every world (the original draws it with the world's own palette).
        /// </summary>
        private static ImageData Sparkle(OriginalSprite sprite)
        {
            const int Span = PointerSprites.SparkleRampLast - PointerSprites.SparkleRampFirst;
            var rgba = new byte[SparkleSize * SparkleSize * 4];
            for (int y = 0; y < SparkleSize; y++)
            {
                int row = (SparkleSize - 1 - y) * SparkleSize * 4; // bottom-up
                for (int x = 0; x < SparkleSize; x++)
                {
                    int fromX = SparkleLeft + x, fromY = SparkleTop + y;
                    if (fromX >= sprite.Width || fromY >= sprite.Height || !sprite.IsOpaque(fromX, fromY))
                    {
                        continue;
                    }

                    int step = Math.Max(0, Math.Min(Span, sprite.IndexAt(fromX, fromY) - PointerSprites.SparkleRampFirst));
                    int grey = 140 + Rounded(step * 100, Span);
                    int o = row + (x * 4);
                    rgba[o] = rgba[o + 1] = (byte)grey;
                    rgba[o + 2] = (byte)(grey * 97 / 100);
                    rgba[o + 3] = (byte)(140 + Rounded(step * 115, Span));
                }
            }

            return new ImageData(SparkleSize, SparkleSize, rgba);
        }

        private static int Rounded(int value, int by) => ((value * 2) + by) / (by * 2);

        private static string Numbered(string name, int number) => name + "-" + number.ToString(CultureInfo.InvariantCulture);
    }
}
