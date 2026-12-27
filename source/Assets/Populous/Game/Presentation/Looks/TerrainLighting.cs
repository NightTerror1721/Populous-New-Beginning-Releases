namespace Populous.Presentation.Looks
{
    /// <summary>How the per-vertex light value L (32 = neutral) changes the colour.</summary>
    public enum TerrainLighting
    {
        /// <summary>Ignored (F3.6 – F3.13).</summary>
        None = 0,

        /// <summary>Each texel goes through the world's fade table: index' = fade[L][index] (the software renderer).</summary>
        FadeTable = 1,

        /// <summary>colour × diffuse(L) + specular(L) (the hardware renderer).</summary>
        DiffuseSpecular = 2,
    }
}
