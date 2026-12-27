namespace Populous.Presentation.Fog
{
    /// <summary>How the black fog sinks the land: what the terrain picker needs to meet the land where it is drawn.</summary>
    public interface IFogLift
    {
        /// <summary>The black fog applies (else every point keeps its height).</summary>
        bool BlackOn { get; }

        /// <summary>How much of its height grid point (<paramref name="x"/>, <paramref name="z"/>) (wrapped) keeps, 0 … 1.</summary>
        float PointLift(int x, int z);
    }
}
