namespace Populous.Presentation.Fog
{
    /// <summary>The drawn ground's height at a grid point without the fog's deck (the fog's floor follows it over the edge's slope).</summary>
    public interface IFogGround
    {
        /// <summary>Height in Unity units of grid point (<paramref name="x"/>, <paramref name="z"/>) (wrapped), fog left aside.</summary>
        float GroundUnits(int x, int z);
    }
}
