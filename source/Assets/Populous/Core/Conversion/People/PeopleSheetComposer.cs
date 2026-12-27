using System;
using System.Collections.Generic;
using Populous.Formats.Animations;
using Populous.Formats.Graphics;

namespace Populous.Conversion.People
{
    /// <summary>
    /// Composes every frame of a clip for each variant with <see cref="PersonFrameComposer"/>, and cuts the 96 × 96 frames to
    /// the union of their drawn pixels so every variant has the same cell and foot point. A tribe-coloured clip is drawn
    /// once, as tribe 1 (layer 0, HSPR0: the body is drawn in the blue ramp and every tribe's overlay sits on the same
    /// pixels), and its blue-ramp pixels go to the mask; a shaman is drawn per design d: layer (d − 1) mod 4, from HSPR0
    /// for 1-4 and HSPR1 for 5-8 (the 1.5's redrawn shamans), masked on that design's own ramp.
    /// </summary>
    public static class PeopleSheetComposer
    {
        private const int Size = PersonFrameComposer.Size;

        /// <summary>Shaman designs.</summary>
        public const int Designs = 8;

        /// <summary>The variants of a clip: the shaman designs 1-8, else the one sheet (0).</summary>
        public static int[] VariantsOf(PeopleClipSource source)
        {
            if (!source.PerDesign)
            {
                return new[] { 0 };
            }

            var designs = new int[Designs];
            for (int i = 0; i < designs.Length; i++)
            {
                designs[i] = i + 1;
            }

            return designs;
        }

        /// <summary>Tribe layer a variant is drawn with: design (d − 1) mod 4, layer 0 for a tribe-coloured clip, none for neutral.</summary>
        public static int LayerOf(PeopleClipSource source, int variant) =>
            !source.PerTribeSheet ? PersonFrameComposer.NoTribeLayer
            : variant == 0 ? 0
            : (variant - 1) % OriginalPersonAnimations.TribeLayers;

        /// <summary>Sprite bank of a variant: HSPR1 (1) for shaman designs 5-8, else HSPR0 (0).</summary>
        public static int BankOf(int variant) => variant > OriginalPersonAnimations.TribeLayers ? 1 : 0;

        /// <summary>Mask byte of a palette index in a variant's drawing (0 for a neutral clip or a non-tribe pixel).</summary>
        public static byte MaskOf(PeopleClipSource source, int variant, byte index)
        {
            if (!source.PerTribeSheet || index == PersonFrameComposer.Transparent || index == PersonFrameComposer.ShadowPixel)
            {
                return 0;
            }

            int layer = LayerOf(source, variant);
            return BankOf(variant) == 0
                ? TribeShadeMask.Encode(layer, TribeShadeMask.ShadeOf(index, layer))
                : TribeShadeMask.Encode(TribeShadeMask.OriginalRamps + layer, TribeShadeMask.ShadeOfModern(index, layer));
        }

        /// <summary>Composes a clip. <paramref name="banks"/>[0] = HSPR0, [1] = HSPR1 (the second falls back to the first).</summary>
        public static ComposedClip Compose(PeopleClipSource source, OriginalAnimationTables tables, IReadOnlyList<OriginalSpriteBank> banks)
        {
            int[] owners = VariantsOf(source);
            const int directions = OriginalAnimationTables.Directions;
            int frames = 1;
            int shortDirections = 0;
            foreach (int owner in owners)
            {
                int animation = source.AnimationFor(Math.Max(0, LayerOf(source, owner)));
                for (int direction = 0; direction < directions; direction++)
                {
                    frames = Math.Max(frames, tables.FramesPerDirection(animation, direction));
                }
            }

            // Compose every frame once, keeping the bounds of all of them.
            var composed = new Dictionary<int, byte[][]>();
            int minX = Size, minY = Size, maxX = -1, maxY = -1, low = 0;
            foreach (int owner in owners)
            {
                int layer = LayerOf(source, owner);
                int animation = source.AnimationFor(Math.Max(0, layer));
                OriginalSpriteBank bank = banks[Math.Min(BankOf(owner), banks.Count - 1)];
                OriginalSpriteBank fallback = banks[0];
                var cells = new byte[directions * frames][];
                for (int direction = 0; direction < directions; direction++)
                {
                    int loop = tables.FramesPerDirection(animation, direction);
                    if (loop < frames && owner == owners[0])
                    {
                        shortDirections++;
                    }

                    bool mirrored = tables.IsMirrored(animation, direction);
                    for (int step = 0; step < frames; step++)
                    {
                        var buffer = new byte[Size * Size];
                        int frame = tables.FrameAt(animation, direction, step % loop);
                        PersonFrameComposer.Compose(tables, bank, fallback, frame, mirrored, layer, source.Variant, true, buffer);
                        for (int i = 0; i < buffer.Length; i++)
                        {
                            byte value = buffer[i];
                            if (value == PersonFrameComposer.Transparent)
                            {
                                continue;
                            }

                            if (value != PersonFrameComposer.ShadowPixel && value < 128)
                            {
                                low++;
                            }

                            int x = i % Size;
                            int y = i / Size;
                            minX = Math.Min(minX, x);
                            minY = Math.Min(minY, y);
                            maxX = Math.Max(maxX, x);
                            maxY = Math.Max(maxY, y);
                        }

                        cells[(direction * frames) + step] = buffer;
                    }
                }

                composed[owner] = cells;
            }

            bool empty = maxX < 0;
            if (empty)
            {
                minX = PersonFrameComposer.PivotX;
                minY = PersonFrameComposer.PivotY - 1;
                maxX = minX;
                maxY = minY;
            }

            int cellWidth = maxX - minX + 1;
            int cellHeight = maxY - minY + 1;

            // The foot point may lie outside the drawn pixels (a person in the air): grow the cell to include it.
            int pivotX = PersonFrameComposer.PivotX - minX;
            int pivotY = PersonFrameComposer.PivotY - minY;
            if (pivotX < 0)
            {
                cellWidth -= pivotX;
                minX = PersonFrameComposer.PivotX;
                pivotX = 0;
            }

            if (pivotX > cellWidth)
            {
                cellWidth = pivotX;
            }

            if (pivotY < 0)
            {
                cellHeight -= pivotY;
                minY = PersonFrameComposer.PivotY;
                pivotY = 0;
            }

            if (pivotY > cellHeight)
            {
                cellHeight = pivotY;
            }

            var result = new ComposedClip(source, frames, cellWidth, cellHeight, pivotX, pivotY)
            {
                IsEmpty = empty,
                LowIndexPixels = low,
                ShortDirections = shortDirections,
            };

            foreach (KeyValuePair<int, byte[][]> pair in composed)
            {
                byte[] sheet = Cut(pair.Value, frames, minX, minY, cellWidth, cellHeight);
                result.Sheets[pair.Key] = sheet;
                if (source.PerTribeSheet)
                {
                    var mask = new byte[sheet.Length];
                    for (int i = 0; i < sheet.Length; i++)
                    {
                        mask[i] = MaskOf(source, pair.Key, sheet[i]);
                        result.MaskedPixels += mask[i] != 0 ? 1 : 0;
                    }

                    result.Masks[pair.Key] = mask;
                }
            }

            return result;
        }

        private static byte[] Cut(byte[][] cells, int frames, int minX, int minY, int cellWidth, int cellHeight)
        {
            int sheetWidth = frames * cellWidth;
            var sheet = new byte[sheetWidth * OriginalAnimationTables.Directions * cellHeight];
            for (int direction = 0; direction < OriginalAnimationTables.Directions; direction++)
            {
                for (int step = 0; step < frames; step++)
                {
                    byte[] cell = cells[(direction * frames) + step];
                    for (int y = 0; y < cellHeight; y++)
                    {
                        int sourceY = minY + y;
                        if (sourceY >= Size)
                        {
                            continue;
                        }

                        int target = (((direction * cellHeight) + y) * sheetWidth) + (step * cellWidth);
                        for (int x = 0; x < cellWidth; x++)
                        {
                            int sourceX = minX + x;
                            if (sourceX < Size)
                            {
                                sheet[target + x] = cell[(sourceY * Size) + sourceX];
                            }
                        }
                    }
                }
            }

            return sheet;
        }

        /// <summary>RGBA of a mask, rows from the bottom: the mask byte in red, opaque (imported as one red channel).</summary>
        public static byte[] MaskToRgbaBottomUp(byte[] mask, int width, int height)
        {
            var rgba = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                int sourceRow = y * width;
                int targetRow = (height - 1 - y) * width;
                for (int x = 0; x < width; x++)
                {
                    int at = (targetRow + x) * 4;
                    rgba[at] = mask[sourceRow + x];
                    rgba[at + 3] = 255;
                }
            }

            return rgba;
        }

        /// <summary>
        /// RGBA of an indexed sheet, rows from the bottom (what <c>Texture2D.LoadRawTextureData</c> expects): palette colours,
        /// shadows as translucent black, transparent elsewhere.
        /// </summary>
        public static byte[] ToRgbaBottomUp(byte[] indexed, int width, int height, OriginalPalette palette, byte shadowAlpha)
        {
            var rgba = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                int sourceRow = y * width;
                int targetRow = (height - 1 - y) * width;
                for (int x = 0; x < width; x++)
                {
                    byte value = indexed[sourceRow + x];
                    int at = (targetRow + x) * 4;
                    if (value == PersonFrameComposer.Transparent)
                    {
                        continue;
                    }

                    if (value == PersonFrameComposer.ShadowPixel)
                    {
                        rgba[at + 3] = shadowAlpha;
                        continue;
                    }

                    rgba[at] = palette.R(value);
                    rgba[at + 1] = palette.G(value);
                    rgba[at + 2] = palette.B(value);
                    rgba[at + 3] = 255;
                }
            }

            return rgba;
        }
    }
}
