namespace Populous.AI.MapAnalysis
{
    /// <summary>A way a terrain spell could change how the map connects.</summary>
    public enum TerrainLinkKind
    {
        /// <summary>A land bridge cast from one land mass reaches another.</summary>
        LandBridge = 0,

        /// <summary>A choke narrow enough for erosion to cut its land mass in two.</summary>
        FragileNeck = 1,

        /// <summary>
        /// A land-raising spell (volcano: its cone rises out of the sea, land about 11 cells round the point) cast from the
        /// shore into open water towards a land mass out of land bridge reach (wide seas, tower-only straits): the new land
        /// joins the caster's land mass up to past <see cref="TerrainLink.Target"/> (within its plain range), and the crossing
        /// goes on from there. <see cref="TerrainLink.To"/> is the land mass it heads for and
        /// <see cref="TerrainLink.GapCells"/> the whole water to it.
        /// </summary>
        RaiseStep = 2,
    }
}
