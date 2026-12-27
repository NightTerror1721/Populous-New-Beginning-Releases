using System;

namespace Populous.Formats.Models
{
    /// <summary>
    /// Which BL320 tiles are tribe tiles: when an object has <see cref="OriginalModel.TribeTileFlag"/>, a face on such a tile
    /// is drawn with tile + tribe (0 … 3), so tribes 0-3 are four tiles side by side. 0x02 marks tile 92, which each thing
    /// draws with its own frame of the flame animation of <c>ANIBL0-0.DAT</c> (record 1; <see cref="OriginalAnimatedTiles"/>).
    /// </summary>
    public static class OriginalTileFlags
    {
        /// <summary>Tiles in a BL320 page.</summary>
        public const int TileCount = 256;

        private static readonly int[] TribeBaseTiles = { 162, 170, 178, 186, 194, 202, 210, 218, 226, 251 };

        /// <summary>The only tile whose frame follows the thing: the flames of temples, fire huts, vaults and fires.</summary>
        public const int PerThingAnimatedTile = 92;

        /// <summary>True when faces on <paramref name="tile"/> show the thing's own animation frame.</summary>
        public static bool IsPerThingAnimated(int tile) => tile == PerThingAnimatedTile;

        /// <summary>The first tile (layer 0) of every group of four tribe tiles.</summary>
        public static ReadOnlySpan<int> TribeTileBases => TribeBaseTiles;

        /// <summary>True when faces on <paramref name="tile"/> follow the owner (in objects that allow it).</summary>
        public static bool IsTribeTile(int tile) => Array.IndexOf(TribeBaseTiles, tile) >= 0;

        /// <summary>
        /// True when the game turns on the tribe-tile flag of an object at load: objects 30, 62, 69, 143 and 144 of every bank
        /// but bank 1.
        /// </summary>
        public static bool IsForcedTribeObject(int bank, int number) =>
            bank != 1 && (number == 30 || number == 62 || number == 69 || number == 143 || number == 144);
    }
}
