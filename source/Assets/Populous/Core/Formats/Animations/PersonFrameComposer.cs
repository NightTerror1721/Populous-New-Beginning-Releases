using System;
using Populous.Formats.Graphics;

namespace Populous.Formats.Animations
{
    /// <summary>
    /// Draws one frame of a person into a 96 × 96 buffer of palette indices: the elements of the frame in their order, each
    /// drawn when its kind is 0 (body), 1 and its tag is the tribe layer (colours), or the variant's group and its tag the
    /// variant's version (equipment of warriors, preachers…).
    /// </summary>
    /// <remarks>
    /// 0 is transparent. Shadow pixels become <see cref="ShadowPixel"/> where nothing else is drawn: the original darkens
    /// the ground under them, which an image cannot store as an index. People never use the low indices (§5): the few
    /// drawn pixels of index 0 outside the shadows are left transparent.
    /// </remarks>
    public static class PersonFrameComposer
    {
        /// <summary>Side of the buffer.</summary>
        public const int Size = 96;

        /// <summary>Column of the foot point.</summary>
        public const int PivotX = 48;

        /// <summary>Row of the foot point.</summary>
        public const int PivotY = 70;

        /// <summary>Nothing drawn.</summary>
        public const byte Transparent = 0;

        /// <summary>A shadow pixel (drawn as translucent black by the importer).</summary>
        public const byte ShadowPixel = 1;

        /// <summary>No tribe layer: wild people and other neutral looks.</summary>
        public const int NoTribeLayer = -1;

        /// <summary>
        /// Clears <paramref name="target"/> and draws a frame into it. A sprite missing from <paramref name="bank"/> is
        /// taken from <paramref name="fallback"/> (HSPR1 has fewer sprites than HSPR0), and skipped when neither has it.
        /// </summary>
        /// <param name="mirrored">The direction draws the frame flipped (<see cref="OriginalAnimationTables.IsMirrored"/>).</param>
        /// <param name="tribeLayer">0 … 3, or <see cref="NoTribeLayer"/>.</param>
        /// <param name="shadows">Draw the shadow elements.</param>
        /// <returns>Pixels drawn (not transparent).</returns>
        public static int Compose(OriginalAnimationTables tables, OriginalSpriteBank bank, OriginalSpriteBank fallback,
            int frame, bool mirrored, int tribeLayer, PersonVariant variant, bool shadows, Span<byte> target)
        {
            if (tables == null)
            {
                throw new ArgumentNullException(nameof(tables));
            }

            if (bank == null)
            {
                throw new ArgumentNullException(nameof(bank));
            }

            if (target.Length < Size * Size)
            {
                throw new ArgumentException("needs " + (Size * Size) + " bytes", nameof(target));
            }

            target.Slice(0, Size * Size).Clear();
            int drawn = 0;
            int guard = tables.ElementCount;
            for (int index = tables.FirstElement(frame); index != 0 && guard-- > 0; index = tables.Element(index).Next)
            {
                OriginalFrameElement element = tables.Element(index);
                if (!IsDrawn(element, tribeLayer, variant, shadows))
                {
                    continue;
                }

                OriginalSprite sprite = SpriteOf(element.Sprite, bank, fallback);
                if (sprite == null)
                {
                    continue;
                }

                drawn += Draw(sprite, element, mirrored, target);
            }

            return drawn;
        }

        /// <summary>The element selection rule.</summary>
        public static bool IsDrawn(in OriginalFrameElement element, int tribeLayer, PersonVariant variant, bool shadows)
        {
            int kind = element.Kind;
            if (kind == 0)
            {
                return shadows || !element.IsShadow;
            }

            if (kind == 1)
            {
                return tribeLayer != NoTribeLayer && element.Tag == tribeLayer;
            }

            return kind == variant.Group && element.Tag == variant.Version;
        }

        private static OriginalSprite SpriteOf(int index, OriginalSpriteBank bank, OriginalSpriteBank fallback)
        {
            if (bank.Contains(index))
            {
                return bank[index];
            }

            return fallback != null && fallback.Contains(index) ? fallback[index] : null;
        }

        private static int Draw(OriginalSprite sprite, in OriginalFrameElement element, bool mirrored, Span<byte> target)
        {
            int width = sprite.Width;
            int left = PivotX + (mirrored ? -element.OffsetX - width : element.OffsetX);
            int top = PivotY + element.OffsetY;
            bool flip = element.Mirrored ^ mirrored;
            bool shadow = element.IsShadow;
            ReadOnlySpan<byte> pixels = sprite.Pixels;
            ReadOnlySpan<byte> opaque = sprite.Opaque;
            int drawn = 0;
            for (int y = 0; y < sprite.Height; y++)
            {
                int row = top + y;
                if ((uint)row >= Size)
                {
                    continue;
                }

                for (int x = 0; x < width; x++)
                {
                    int column = left + x;
                    int sourceX = flip ? width - 1 - x : x;
                    int source = (y * width) + sourceX;
                    if ((uint)column >= Size || opaque[source] == 0)
                    {
                        continue;
                    }

                    int at = (row * Size) + column;
                    if (shadow)
                    {
                        if (target[at] == Transparent)
                        {
                            target[at] = ShadowPixel;
                            drawn++;
                        }

                        continue;
                    }

                    byte value = pixels[source];
                    if (value == Transparent)
                    {
                        continue;
                    }

                    if (target[at] == Transparent)
                    {
                        drawn++;
                    }

                    target[at] = value;
                }
            }

            return drawn;
        }
    }
}
