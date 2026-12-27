using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Construction stage from wood: in points (units × 100), stage = clamp((wood × 4 − 1) / (cost − 1), 0, 3); all the wood in
    /// = 4, complete.
    /// </summary>
    public static class BuildingStages
    {
        /// <summary>The stage that means complete.</summary>
        public const int Complete = 4;

        /// <summary>Stage 0 … 3, or <see cref="Complete"/>.</summary>
        public static int StageOf(int woodUnits, int costUnits, int pointsPerUnit)
        {
            if (woodUnits >= costUnits)
            {
                return Complete;
            }

            long wood = (long)woodUnits * pointsPerUnit;
            long cost = (long)costUnits * pointsPerUnit;
            if (cost <= 1)
            {
                return 0;
            }

            long stage = ((wood * 4) - 1) / (cost - 1);
            return stage < 0 ? 0 : stage > 3 ? 3 : (int)stage;
        }

        /// <summary>
        /// The stage a building's look shows: <see cref="Complete"/> (every face) while it is active, even when damage took
        /// wood from it; its <see cref="BuildingData.Stage"/> otherwise.
        /// </summary>
        public static int Shown(in BuildingData building) =>
            building.Phase == BuildingPhase.Active ? Complete : building.Stage;
    }
}
