namespace Populous.Data.Definitions
{
    /// <summary>
    /// The art layers of the original's models and sprites: four, one per building style (plan F19.4). Which layer an owner
    /// uses is its building style in the match (<c>MatchTribeLooks.BuildingLayerOf</c>), one rule for the simulation (the
    /// faces a building breaks into) and the view (the faces it draws); neutral uses 0.
    /// </summary>
    public static class OwnerLayer
    {
        /// <summary>Layers in the original's art.</summary>
        public const int Count = 4;
    }
}
