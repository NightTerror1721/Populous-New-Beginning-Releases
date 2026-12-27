using System;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>The atlas tiles that mean something to the building styles.</summary>
    internal static class StyleTiles
    {
        /// <summary>Tile of the first new style's roof; each style has the next one.</summary>
        public const int NewRoof = 256;

        /// <summary>Chimney stone: its points keep their shape.</summary>
        public const int Chimney = 224;

        /// <summary>The poles of the temple.</summary>
        public const int TemplePole = 92;

        // Runs of 4 tiles, one an original tribe.
        private static readonly int[] Families = { 16, 32, 40, 44, 56, 104, 112, 154, 186, 226 };

        /// <summary>Thatch.</summary>
        public static bool IsRoof(int tile) => tile >= 24 && tile <= 27;

        /// <summary>The crown on top of a roof.</summary>
        public static bool IsCrown(int tile) => tile >= 226 && tile <= 229;

        /// <summary>Fences: they do not move with the building.</summary>
        public static bool IsFence(int tile) => tile == 21 || tile == 29;

        /// <summary>The tower's windows, platform and tribe marks, which keep their shape.</summary>
        public static bool IsTowerDetail(int tile) => (tile >= 154 && tile <= 157) || tile == 183 || (tile >= 186 && tile <= 189);

        /// <summary>The first tribe's tile of the same family (or the tile itself).</summary>
        public static int OfFirstTribe(int tile)
        {
            int family = Array.FindLastIndex(Families, first => first <= tile);
            return family >= 0 && tile < Families[family] + 4 ? Families[family] : tile;
        }
    }
}
