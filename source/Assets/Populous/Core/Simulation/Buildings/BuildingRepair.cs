using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Repair (plan F9.11, D15): a finished building that damage took wood from is a site again for its builders and the wood
    /// carriers until its wood is back at its cost; the site loop puts it back at full stage.
    /// </summary>
    public static class BuildingRepair
    {
        /// <summary>True for a plan, a building under construction or a damaged finished building missing wood.</summary>
        public static bool IsSite(MatchDefinitions definitions, in BuildingData building)
        {
            if (building.OnFire)
            {
                return false; // burning (state 4): its builders are sent away and nobody brings wood
            }

            switch (building.Phase)
            {
                case BuildingPhase.Plan:
                case BuildingPhase.Construction:
                    return true;
                case BuildingPhase.Active:
                    return building.Wood < definitions.Building(building.Definition).WoodCost;
                default:
                    return false;
            }
        }
    }
}
