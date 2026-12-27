namespace Populous.AI.Squads
{
    /// <summary>
    /// A wave's march (a clear, stable route with stops to regroup). The squad walks the simulation's path to its target; every
    /// <see cref="StopEveryCells"/> of progress its leading member (the one nearest the target) becomes a stop and the others
    /// close up on it, so a stop is always on the path already walked, never a centre that drifts off it (across water or a
    /// hill). Outside the enemy's reaction range (<see cref="StagingMinCells"/> from the target at the latest,
    /// <see cref="StagingMarginCells"/> beyond their base, out of tower reach) the last stop (staging) holds at least
    /// <see cref="StagingHoldTicks"/>: the shaman catches up and buffs go on before the troops go in.
    /// </summary>
    public static class SquadRoute
    {
        /// <summary>Progress towards the target between two stops, in cells.</summary>
        public const int StopEveryCells = 16;

        /// <summary>Least time the squad holds at the staging stop (5 s).</summary>
        public const int StagingHoldTicks = 240;

        /// <summary>With the staging stop outside the reaction range (attack plan Q4): never nearer the target than this.</summary>
        public const int StagingMinCells = 20;

        /// <summary>Cells beyond the enemy base radius (maxRadius) where the staging stop is made.</summary>
        public const int StagingMarginCells = 4;
    }
}
