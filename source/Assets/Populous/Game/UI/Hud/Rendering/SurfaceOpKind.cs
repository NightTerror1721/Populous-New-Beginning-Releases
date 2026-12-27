namespace Populous.UI.Hud.Rendering
{
    /// <summary>A drawing step of a <see cref="SurfaceRecipe"/>.</summary>
    public enum SurfaceOpKind : byte
    {
        /// <summary>One colour over the rectangle.</summary>
        Fill = 0,

        /// <summary>A piece repeated from the rectangle's top-left corner, clipped to it.</summary>
        Tile = 1,

        /// <summary>
        /// A 9-slice drawn as the original does: pieces <c>name-0</c> … <c>name-8</c> (TL, T, TR, L, C, R, BL, B, BR); centre
        /// and edges repeated (not stretched), corners last (<c>NineSlice</c>); a missing centre leaves the inside alone.
        /// </summary>
        Nine = 2,

        /// <summary>A piece once at the rectangle's top-left corner, clipped to it.</summary>
        Piece = 3,
    }
}
