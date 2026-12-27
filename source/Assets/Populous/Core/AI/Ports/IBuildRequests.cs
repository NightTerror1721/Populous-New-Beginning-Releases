namespace Populous.AI.Ports
{
    /// <summary>What other managers ask of the Construction manager.</summary>
    public interface IBuildRequests
    {
        /// <summary>Asks for one <paramref name="building"/> (definition index) until <paramref name="untilTick"/>.</summary>
        void Request(int building, long untilTick);

        /// <summary>The building that last found no legal spot (−1: none); Terrain may flatten for it.</summary>
        int NoSpotBuilding { get; }

        /// <summary>When that happened.</summary>
        long NoSpotTick { get; }

        /// <summary>
        /// True while the tribe grows first (<c>calmTrainingHuts</c>): no enemy has come at it yet and it has fewer huts than that.
        /// Training keeps the army to <c>calmSoldierShare</c> meanwhile.
        /// </summary>
        bool GrowingFirst { get; }
    }
}
