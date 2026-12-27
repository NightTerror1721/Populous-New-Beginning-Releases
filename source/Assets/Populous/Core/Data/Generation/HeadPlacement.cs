namespace Populous.Data.Generation
{
    /// <summary>Where stone heads go (plan F19.6 §3.3 stage 11).</summary>
    public enum HeadPlacement : byte
    {
        /// <summary>Equidistant from several starts.</summary>
        Contested = 0,

        /// <summary>On the highest ground.</summary>
        Heights = 1,

        /// <summary>One set per tribe at the same distance from each start.</summary>
        OnePerTribe = 2,

        /// <summary>At the map centre (caldera, peninsulas).</summary>
        Centre = 3,
    }
}
