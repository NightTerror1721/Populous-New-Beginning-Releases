namespace Populous.UI.Hud.Rendering
{
    /// <summary>Where <see cref="SurfaceBaker"/> takes the pieces of a surface from: the theme's sprites, by our names.</summary>
    public interface IPieceSource
    {
        /// <summary>Texels per virtual pixel of the pieces (1 Classic, 2 for pieces upscaled by the importer).</summary>
        int Scale { get; }

        /// <summary>Grows when the pieces change (theme switched): every baked surface is stale then.</summary>
        int Version { get; }

        /// <summary>The piece <paramref name="name"/>; false when the theme has none (drawn as nothing).</summary>
        bool TryGet(string name, out PiecePixels piece);
    }
}
