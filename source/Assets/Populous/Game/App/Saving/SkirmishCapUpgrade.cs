using Populous.Data.Levels;
using Populous.Simulation;
using Populous.Simulation.Matches;
using Populous.Simulation.Tribes;

namespace Populous.App.Saving
{
    /// <summary>
    /// Skirmishes saved before 0.1.6: one set up without a people cap was played with the game's own 200, because its level said
    /// nothing about it. Loaded now, its tribes have no cap, as they were set up. The level of a skirmish made since always says
    /// its cap (<see cref="LevelTribeRules.NoPopulationCap"/> included), so those are left as they are.
    /// </summary>
    internal static class SkirmishCapUpgrade
    {
        /// <summary>Lifts the cap nobody chose from the tribes of <paramref name="match"/>, just loaded.</summary>
        internal static void Apply(Match match)
        {
            if (match.Setup.Skirmish == null)
            {
                return;
            }

            TribeEconomy tribes = ((World)match.View).Tribes;
            foreach (LevelTribe tribe in match.Setup.Level.Tribes)
            {
                if (tribe.Rules?.MaxPopulation == null && tribes[tribe.Id].MaxPopulation == tribes.Rules.PeoplePerTribeCap)
                {
                    tribes.SetMaxPopulation(tribe.Id, LevelTribeRules.NoPopulationCap);
                }
            }
        }
    }
}
