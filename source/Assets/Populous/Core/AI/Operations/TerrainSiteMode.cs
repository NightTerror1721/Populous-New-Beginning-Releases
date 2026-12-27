namespace Populous.AI.Operations
{
    /// <summary>How a <see cref="TerrainSite"/> is kept (plan F15.9b).</summary>
    public enum TerrainSiteMode : byte
    {
        /// <summary>Cast again whenever its work is undone (a bridge eroded).</summary>
        Keep = 0,

        /// <summary>Spent after the first cast that worked.</summary>
        Once = 1,
    }
}
