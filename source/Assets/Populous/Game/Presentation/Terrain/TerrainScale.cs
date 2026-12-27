namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// Simulation → Unity units (plan F3, Q4): one Unity unit per cell side (512 world units), and the original's vertical
    /// scale, one height unit = 1/256 of a cell, so the highest point (1,024) stands four cells tall. Data, so a later option
    /// can exaggerate or flatten the relief without touching the mesh code.
    /// </summary>
    public readonly struct TerrainScale
    {
        /// <summary>Unity units per cell side.</summary>
        public const float UnitsPerCell = 1f;

        /// <summary>Height units per cell in the original's render space.</summary>
        public const int OriginalHeightsPerCell = 256;

        /// <summary>A scale where one height unit is <paramref name="unitsPerHeight"/> Unity units.</summary>
        public TerrainScale(float unitsPerHeight)
        {
            UnitsPerHeight = unitsPerHeight;
        }

        /// <summary>The original's scale.</summary>
        public static TerrainScale Original => new TerrainScale(UnitsPerCell / OriginalHeightsPerCell);

        /// <summary>Unity units per height unit.</summary>
        public float UnitsPerHeight { get; }

        /// <summary>Unity Y of a height.</summary>
        public float HeightToUnits(int height) => height * UnitsPerHeight;
    }
}
