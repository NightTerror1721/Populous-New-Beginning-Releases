using System;
using System.Collections.Generic;
using Populous.Data.Worlds;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// The model texture of one world (art set 0 = the original's BL320 page; since plan F19.4.3 the only one, tribe colours
    /// come from <see cref="Mask"/>; older manifests may list the 1.5's BL321 as art set 1, which is no longer drawn): a
    /// 512 × 1,024 image whose left half is the page of 256 tiles of 32 × 32 and whose right half holds the flat palette
    /// colours (16 × 16 blocks, index i at column i % 16, row i / 16 from the top), and below them the flame frames and the
    /// highlight tiles (from <see cref="HighlightTop"/>): texel 0 transparent, any other texel t the colour of the world's al
    /// table palette[al[(t | 15) · 256]] at alpha (t &amp; 15) · 17, as the 1.5 converts overlay tiles for its hardware path.
    /// </summary>
    public sealed class WorldModelAtlas
    {
        /// <summary>Left edge (pixels) of the highlight tiles: the page's plan-highlight tiles decoded like the 1.5 draws them.</summary>
        public const int HighlightLeft = 256;

        /// <summary>Top edge (pixels, from the top) of the highlight tiles; slot s at column s % 8, row s / 8.</summary>
        public const int HighlightTop = 768;

        /// <summary>Highlight slots per row.</summary>
        public const int HighlightColumns = 8;

        /// <summary>First page tile of the highlight run (slots 0 … 31 = tiles 0x30 … 0x4f).</summary>
        public const int HighlightFirstTile = 0x30;

        /// <summary>Page tiles in the run.</summary>
        public const int HighlightRunTiles = 32;

        /// <summary>The door arrow tile (slot 32).</summary>
        public const int HighlightArrowTile = 0xf2;

        /// <summary>The selection box's floor tile (slot 33; the original's box triangles use page tile 0x0f).</summary>
        public const int SelectionTile = 0x0f;

        /// <summary>The slot of <see cref="SelectionTile"/>.</summary>
        public const int SelectionSlot = HighlightRunTiles + 1;

        /// <summary>Highlight slots.</summary>
        public const int HighlightSlots = HighlightRunTiles + 2;

        private readonly string[] _artSets;

        /// <summary>The page tile of highlight slot <paramref name="slot"/>.</summary>
        public static int HighlightTileOf(int slot) =>
            slot < HighlightRunTiles ? HighlightFirstTile + slot : slot == SelectionSlot ? SelectionTile : HighlightArrowTile;

        /// <summary>The highlight slot of a page tile, or −1 when it has none.</summary>
        public static int HighlightSlotOf(int tile) =>
            tile == HighlightArrowTile ? HighlightRunTiles
            : tile == SelectionTile ? SelectionSlot
            : tile >= HighlightFirstTile && tile < HighlightFirstTile + HighlightRunTiles ? tile - HighlightFirstTile
            : -1;

        /// <summary>An atlas.</summary>
        /// <exception cref="ArgumentException">Invalid world id, no art set, or an empty path.</exception>
        public WorldModelAtlas(string worldId, IReadOnlyList<string> artSets, string mask = null)
        {
            WorldId = WorldIds.IsValid(worldId) ? worldId : throw new ArgumentException("invalid world id \"" + worldId + "\"");
            if (artSets == null || artSets.Count == 0)
            {
                throw new ArgumentException("world " + worldId + " has no model atlas");
            }

            _artSets = new string[artSets.Count];
            for (int i = 0; i < artSets.Count; i++)
            {
                _artSets[i] = string.IsNullOrEmpty(artSets[i]) ? throw new ArgumentException("world " + worldId + ": art set " + i + " has no path") : artSets[i];
            }

            if (mask != null && mask.Length == 0)
            {
                throw new ArgumentException("world " + worldId + ": the mask path is empty");
            }

            Mask = mask;
        }

        /// <summary>"original/golden-plains".</summary>
        public string WorldId { get; }

        /// <summary>
        /// The shade mask of art set 0 (same size; <c>Populous.Formats.Graphics.TribeShadeMask</c> bytes in red), or null:
        /// nothing is recoloured.
        /// </summary>
        public string Mask { get; }

        /// <summary>Texture path per art set.</summary>
        public IReadOnlyList<string> ArtSets => _artSets;

        /// <summary>The texture of an art set, or of art set 0 when the world has no such set.</summary>
        public string For(int artSet) => artSet >= 0 && artSet < _artSets.Length ? _artSets[artSet] : _artSets[0];
    }
}
