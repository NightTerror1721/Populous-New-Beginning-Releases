using System;
using System.Collections.Generic;
using Populous.Data.Appearance;
using Populous.Formats.Graphics;
using Populous.Formats.Models;

namespace Populous.Conversion.Models
{
    /// <summary>
    /// One world model atlas (512 × 1,024 RGBA, rows bottom-up as Unity textures want them) from a BL320 or BL321 page
    /// (256 × 1,024 palette indices, rows from the top) and the world's palette: the page on the left with index 0 at
    /// alpha 0 (faces in modes 4 and 7 skip it; the others draw its colour), and the palette's 256 colours as 16 × 16
    /// blocks on the right, top 256 rows (see <see cref="ModelGeometry"/>). Under them, the sprites of the scenery drawn
    /// as sprites (<see cref="ModelImportPlan.Sprites"/>) through the same palette, alpha 0 where they draw nothing; and
    /// from row 512 the flame frames of tile 92 as the 1.5 draws mode 0x20: texel 0 at alpha 0, any other texel t the
    /// tint of the world's al table at full strength (palette[al[(t | 15) · 256]]) with alpha (t &amp; 15) · 17.
    /// </summary>
    public static class ModelAtlasComposer
    {
        /// <summary>Width of a BL320 page.</summary>
        public const int PageWidth = 256;

        /// <summary>Height of a BL320 page.</summary>
        public const int PageHeight = 1024;

        /// <summary>The RGBA atlas.</summary>
        /// <exception cref="ArgumentException">The page is not 256 × 1,024 bytes.</exception>
        public static byte[] Compose(byte[] page, OriginalPalette palette) => Compose(page, palette, null, null);

        /// <summary>The RGBA atlas with the sprites of <paramref name="slots"/> taken from <paramref name="effects"/>.</summary>
        /// <exception cref="ArgumentException">The page is not 256 × 1,024 bytes, or a slot is outside the sprite area.</exception>
        public static byte[] Compose(byte[] page, OriginalPalette palette, IReadOnlyList<ModelImportPlan.SpriteSlot> slots, OriginalSpriteBank effects) =>
            Compose(page, palette, slots, effects, null, null);

        /// <summary>
        /// The RGBA atlas with the sprites and the blended frames of <paramref name="flameTiles"/> (tiles of the page, frame 0
        /// first) through <paramref name="blendTable"/> (the world's 65,536-byte al table; null writes the frames opaque, in
        /// their palette colours, so a world without the table still animates).
        /// </summary>
        /// <exception cref="ArgumentException">A wrong page or table size, a slot outside the sprite area, or too many frames.</exception>
        public static byte[] Compose(byte[] page, OriginalPalette palette, IReadOnlyList<ModelImportPlan.SpriteSlot> slots, OriginalSpriteBank effects,
            IReadOnlyList<int> flameTiles, byte[] blendTable)
        {
            if (page == null || page.Length != PageWidth * PageHeight)
            {
                throw new ArgumentException("a BL320 page is " + (PageWidth * PageHeight) + " bytes, got " + (page?.Length ?? 0));
            }

            if (palette == null)
            {
                throw new ArgumentNullException(nameof(palette));
            }

            const int width = ModelGeometry.AtlasWidth;
            const int height = ModelGeometry.AtlasHeight;
            var rgba = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                int row = (height - 1 - y) * width * 4; // bottom-up
                for (int x = 0; x < width; x++)
                {
                    int o = row + (x * 4);
                    int index;
                    byte alpha = 255;
                    if (x < PageWidth)
                    {
                        index = page[(y * PageWidth) + x];
                        if (index == 0)
                        {
                            alpha = 0;
                        }
                    }
                    else if (y < 16 * ModelGeometry.ColourBlock)
                    {
                        index = (((y / ModelGeometry.ColourBlock) * 16) + ((x - ModelGeometry.ColoursLeft) / ModelGeometry.ColourBlock)) & 0xFF;
                    }
                    else
                    {
                        index = 0;
                        alpha = 0; // the sprite area: empty until a sprite is written
                    }

                    rgba[o] = palette.R(index);
                    rgba[o + 1] = palette.G(index);
                    rgba[o + 2] = palette.B(index);
                    rgba[o + 3] = alpha;
                }
            }

            if (slots != null && effects != null)
            {
                foreach (ModelImportPlan.SpriteSlot slot in slots)
                {
                    Blit(rgba, slot, effects[slot.Sprite], palette);
                }
            }

            if (flameTiles != null && flameTiles.Count > 0)
            {
                WriteFlames(rgba, page, palette, flameTiles, blendTable);
            }

            WriteHighlights(rgba, page, palette, blendTable);
            WriteStyleTiles(rgba);

            return rgba;
        }

        // The roof tile of each new building style (5-8), made from the world's own roof tiles so it fits its colours:
        // (structure tile, colour tile, colour tint ×, colour tint +). Tools/BuildingStyles/styles.py draws the same.
        private static readonly (int Structure, int Colours, float[] Times, float[] Plus)[] StyleTileRecipes =
        {
            (25, 26, new[] { 1.12f, 1.02f, 0.80f }, new[] { 6f, 3f, 0f }),    // 5: golden straw
            (24, 26, new[] { 0.70f, 0.62f, 0.60f }, new[] { 0f, 0f, 0f }),    // 6: dark bark shingles
            (24, 27, new[] { 1.10f, 1.10f, 1.05f }, new[] { 25f, 25f, 22f }), // 7: pale dry grass
            (25, 145, new[] { 1f, 1f, 1f }, new[] { 0f, 0f, 0f }),            // 8: mossy thatch
        };

        /// <summary>
        /// Writes the new building styles' roof tiles (<see cref="BuildingStyleModels.FirstStyleTile"/> + s at
        /// <see cref="ModelGeometry.StyleTilesLeft"/>, <see cref="ModelGeometry.StyleTilesTop"/>) into a composed atlas: each
        /// the texels of a page roof tile, ranked by luminance, recoloured with the colours of another tile (tinted) at the same
        /// rank, so the tile keeps its thatch pattern in the other tile's palette.
        /// </summary>
        internal static void WriteStyleTiles(byte[] rgba)
        {
            const int size = ModelGeometry.TileSize;
            for (int s = 0; s < StyleTileRecipes.Length && s < BuildingStyleModels.StyleTiles; s++)
            {
                (int structure, int colours, float[] times, float[] plus) = StyleTileRecipes[s];
                float[] source = ReadTile(rgba, (structure % ModelGeometry.TilesPerRow) * size, (structure / ModelGeometry.TilesPerRow) * size);
                float[] palette = ReadTile(rgba, (colours % ModelGeometry.TilesPerRow) * size, (colours / ModelGeometry.TilesPerRow) * size);
                var targets = new List<(float Lum, int Pixel)>();
                var shades = new List<(float Lum, float R, float G, float B)>();
                for (int p = 0; p < size * size; p++)
                {
                    if (source[(p * 4) + 3] > 0)
                    {
                        targets.Add((Luminance(source, p), p));
                    }

                    if (palette[(p * 4) + 3] > 0)
                    {
                        float r = Clamp((palette[p * 4] * times[0]) + plus[0]);
                        float g = Clamp((palette[(p * 4) + 1] * times[1]) + plus[1]);
                        float b = Clamp((palette[(p * 4) + 2] * times[2]) + plus[2]);
                        shades.Add(((r * 0.3f) + (g * 0.59f) + (b * 0.11f), r, g, b));
                    }
                }

                if (targets.Count > 0 && shades.Count > 0)
                {
                    // Stable sorts: equal luminances keep their order.
                    List<(float Lum, int Pixel)> ranked = StableSort(targets, t => t.Lum);
                    List<(float Lum, float R, float G, float B)> sorted = StableSort(shades, t => t.Lum);
                    for (int rank = 0; rank < ranked.Count; rank++)
                    {
                        int pick = (int)((long)rank * (sorted.Count - 1) / Math.Max(1, ranked.Count - 1));
                        int p = ranked[rank].Pixel;
                        source[p * 4] = sorted[pick].R;
                        source[(p * 4) + 1] = sorted[pick].G;
                        source[(p * 4) + 2] = sorted[pick].B;
                    }
                }

                WriteTile(rgba, source, ModelGeometry.StyleTilesLeft + ((s % ModelGeometry.TilesPerRow) * size),
                    ModelGeometry.StyleTilesTop + ((s / ModelGeometry.TilesPerRow) * size));
            }
        }

        private static float Luminance(float[] tile, int p) => (tile[p * 4] * 0.3f) + (tile[(p * 4) + 1] * 0.59f) + (tile[(p * 4) + 2] * 0.11f);

        private static float Clamp(float value) => value < 0f ? 0f : value > 255f ? 255f : value;

        private static List<T> StableSort<T>(List<T> items, Func<T, float> key)
        {
            var order = new List<(float Key, int Index)>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                order.Add((key(items[i]), i));
            }

            order.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Index.CompareTo(b.Index));
            var sorted = new List<T>(items.Count);
            foreach ((float _, int index) in order)
            {
                sorted.Add(items[index]);
            }

            return sorted;
        }

        // A 32 × 32 tile of the atlas (left, top from the top) as RGBA floats, rows from the top.
        private static float[] ReadTile(byte[] rgba, int left, int top)
        {
            const int size = ModelGeometry.TileSize;
            var tile = new float[size * size * 4];
            for (int y = 0; y < size; y++)
            {
                int row = (ModelGeometry.AtlasHeight - 1 - (top + y)) * ModelGeometry.AtlasWidth * 4; // bottom-up
                for (int x = 0; x < size; x++)
                {
                    for (int c = 0; c < 4; c++)
                    {
                        tile[(((y * size) + x) * 4) + c] = rgba[row + ((left + x) * 4) + c];
                    }
                }
            }

            return tile;
        }

        private static void WriteTile(byte[] rgba, float[] tile, int left, int top)
        {
            const int size = ModelGeometry.TileSize;
            for (int y = 0; y < size; y++)
            {
                int row = (ModelGeometry.AtlasHeight - 1 - (top + y)) * ModelGeometry.AtlasWidth * 4;
                for (int x = 0; x < size; x++)
                {
                    for (int c = 0; c < 4; c++)
                    {
                        rgba[row + ((left + x) * 4) + c] = (byte)Clamp(tile[(((y * size) + x) * 4) + c]);
                    }
                }
            }
        }

        /// <summary>
        /// The shade mask of an atlas (plan F19.4.3), same size and row order as <see cref="Compose(byte[], OriginalPalette)"/>,
        /// as RGBA with the <see cref="TribeShadeMask"/> byte in red: page texels and palette blocks on any of the original's
        /// four tribe ramps (each building style's tiles are drawn in its own tribe's ramp); the sprite, flame and highlight
        /// areas are never tribe-coloured (0). The four-layer tribe tiles are completed by <see cref="MaskTribeTileShades"/>.
        /// </summary>
        /// <exception cref="ArgumentException">The page is not 256 × 1,024 bytes.</exception>
        public static byte[] ComposeMask(byte[] page)
        {
            if (page == null || page.Length != PageWidth * PageHeight)
            {
                throw new ArgumentException("a BL320 page is " + (PageWidth * PageHeight) + " bytes, got " + (page?.Length ?? 0));
            }

            const int width = ModelGeometry.AtlasWidth;
            const int height = ModelGeometry.AtlasHeight;
            var rgba = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                int row = (height - 1 - y) * width * 4; // bottom-up
                for (int x = 0; x < width; x++)
                {
                    int index;
                    if (x < PageWidth)
                    {
                        index = page[(y * PageWidth) + x];
                    }
                    else if (y < 16 * ModelGeometry.ColourBlock)
                    {
                        index = (((y / ModelGeometry.ColourBlock) * 16) + ((x - ModelGeometry.ColoursLeft) / ModelGeometry.ColourBlock)) & 0xFF;
                    }
                    else
                    {
                        index = 0;
                    }

                    int o = row + (x * 4);
                    int shade = TribeShadeMask.ShadeOfAny(index, out int ramp);
                    rgba[o] = TribeShadeMask.Encode(ramp, shade);
                    rgba[o + 3] = 255;
                }
            }

            MaskTribeTileShades(rgba, page);
            return rgba;
        }

        /// <summary>
        /// Completes the mask of the four-layer tribe tiles (<see cref="OriginalTileFlags.TribeTileBases"/>: boat sails, balloon
        /// cloth, banners): each layer is the same drawing in its tribe's colours, but some of their pixels use palette colours off
        /// the tribe's 8-shade ramp (the blue sail's 172, the yellow one's orange 148-155). A pixel that differs between the layers
        /// is a tribe pixel: where its own index is on no ramp it takes the shade another layer has at that point (the first one
        /// that is on its ramp), with its own layer as the ramp, so a recoloured tribe paints the whole sail.
        /// </summary>
        private static void MaskTribeTileShades(byte[] rgba, byte[] page)
        {
            const int width = ModelGeometry.AtlasWidth;
            const int height = ModelGeometry.AtlasHeight;
            const int tilesPerRow = PageWidth / ModelGeometry.TileSize;
            const int layers = TribeShadeMask.OriginalRamps;
            Span<int> indices = stackalloc int[layers];
            Span<int> offsets = stackalloc int[layers];
            foreach (int first in OriginalTileFlags.TribeTileBases)
            {
                for (int y = 0; y < ModelGeometry.TileSize; y++)
                {
                    for (int x = 0; x < ModelGeometry.TileSize; x++)
                    {
                        bool differ = false;
                        int known = 0;
                        for (int layer = 0; layer < layers; layer++)
                        {
                            int tile = first + layer;
                            int px = ((tile % tilesPerRow) * ModelGeometry.TileSize) + x;
                            int py = ((tile / tilesPerRow) * ModelGeometry.TileSize) + y;
                            indices[layer] = page[(py * PageWidth) + px];
                            offsets[layer] = ((height - 1 - py) * width * 4) + (px * 4); // bottom-up
                            differ |= indices[layer] != indices[0];
                            if (known == 0)
                            {
                                known = rgba[offsets[layer]];
                            }
                        }

                        if (!differ || known == 0)
                        {
                            continue;
                        }

                        int shade = TribeShadeMask.ShadeOfByte((byte)known);
                        for (int layer = 0; layer < layers; layer++)
                        {
                            if (rgba[offsets[layer]] == 0)
                            {
                                rgba[offsets[layer]] = TribeShadeMask.Encode(layer, shade);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>Most flame frames the area holds (8 a row, rows of 32 down to the highlight tiles).</summary>
        public const int MaxFlameFrames = ModelGeometry.FlameColumns * ((WorldModelAtlas.HighlightTop - ModelGeometry.FlameTop) / ModelGeometry.TileSize);

        /// <summary>Bytes of an al table.</summary>
        public const int BlendTableBytes = 256 * 256;

        private static void WriteFlames(byte[] rgba, byte[] page, OriginalPalette palette, IReadOnlyList<int> tiles, byte[] blend)
        {
            if (blend != null && blend.Length != BlendTableBytes)
            {
                throw new ArgumentException("an al table is " + BlendTableBytes + " bytes, got " + blend.Length);
            }

            if (tiles.Count > MaxFlameFrames)
            {
                throw new ArgumentException(tiles.Count + " flame frames do not fit (at most " + MaxFlameFrames + ")");
            }

            for (int frame = 0; frame < tiles.Count; frame++)
            {
                WriteBlendedTile(rgba, page, palette, blend, tiles[frame] & 0xFF,
                    ModelGeometry.FlameLeft + ((frame % ModelGeometry.FlameColumns) * ModelGeometry.TileSize),
                    ModelGeometry.FlameTop + ((frame / ModelGeometry.FlameColumns) * ModelGeometry.TileSize));
            }
        }

        // The plan-highlight tiles (WorldModelAtlas.HighlightTop): decoded like the flames (the 1.5's overlay tile conversion).
        private static void WriteHighlights(byte[] rgba, byte[] page, OriginalPalette palette, byte[] blend)
        {
            if (blend != null && blend.Length != BlendTableBytes)
            {
                throw new ArgumentException("an al table is " + BlendTableBytes + " bytes, got " + blend.Length);
            }

            for (int slot = 0; slot < WorldModelAtlas.HighlightSlots; slot++)
            {
                WriteBlendedTile(rgba, page, palette, blend, WorldModelAtlas.HighlightTileOf(slot),
                    WorldModelAtlas.HighlightLeft + ((slot % WorldModelAtlas.HighlightColumns) * ModelGeometry.TileSize),
                    WorldModelAtlas.HighlightTop + ((slot / WorldModelAtlas.HighlightColumns) * ModelGeometry.TileSize));
            }
        }

        private static void WriteBlendedTile(byte[] rgba, byte[] page, OriginalPalette palette, byte[] blend, int tile, int left, int top)
        {
            const int size = ModelGeometry.TileSize;
            const int width = ModelGeometry.AtlasWidth;
            const int height = ModelGeometry.AtlasHeight;
            int sourceX = (tile % ModelGeometry.TilesPerRow) * size;
            int sourceY = (tile / ModelGeometry.TilesPerRow) * size;
            for (int y = 0; y < size; y++)
            {
                int row = (height - 1 - (top + y)) * width * 4; // bottom-up
                for (int x = 0; x < size; x++)
                {
                    int texel = page[((sourceY + y) * PageWidth) + sourceX + x];
                    int o = row + ((left + x) * 4);
                    if (texel == 0)
                    {
                        rgba[o] = 0;
                        rgba[o + 1] = 0;
                        rgba[o + 2] = 0;
                        rgba[o + 3] = 0;
                        continue;
                    }

                    // The al table mixes the tint of the high nibble into the screen by the low nibble's strength:
                    // the 1.5 turns that into the tint's colour at alpha = strength · 17.
                    int tint = blend != null ? blend[(texel | 0x0F) << 8] : texel;
                    rgba[o] = palette.R(tint);
                    rgba[o + 1] = palette.G(tint);
                    rgba[o + 2] = palette.B(tint);
                    rgba[o + 3] = blend != null ? (byte)((texel & 0x0F) * 17) : (byte)255;
                }
            }
        }

        // A sprite's drawn pixels into its slot, with the palette's colour and alpha 255 (the original's opaque blit).
        private static void Blit(byte[] rgba, ModelImportPlan.SpriteSlot slot, OriginalSprite sprite, OriginalPalette palette)
        {
            const int width = ModelGeometry.AtlasWidth;
            const int height = ModelGeometry.AtlasHeight;
            if (slot.X < ModelImportPlan.SpritesLeft || slot.Y < ModelImportPlan.SpritesTop
                || slot.X + sprite.Width > width || slot.Y + sprite.Height > ModelGeometry.FlameTop)
            {
                throw new ArgumentException("sprite " + slot.Sprite + " at (" + slot.X + ", " + slot.Y + ") is outside the atlas's sprite area");
            }

            for (int sy = 0; sy < sprite.Height; sy++)
            {
                int row = (height - 1 - (slot.Y + sy)) * width * 4; // bottom-up
                for (int sx = 0; sx < sprite.Width; sx++)
                {
                    if (!sprite.IsOpaque(sx, sy))
                    {
                        continue;
                    }

                    int index = sprite.IndexAt(sx, sy);
                    int o = row + ((slot.X + sx) * 4);
                    rgba[o] = palette.R(index);
                    rgba[o + 1] = palette.G(index);
                    rgba[o + 2] = palette.B(index);
                    rgba[o + 3] = 255;
                }
            }
        }
    }
}
