namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// A building's own turn, like <see cref="Behaviours.UnitTurn"/> for units: each building runs on the tick where (tick +
    /// <see cref="Entities.BuildingData.TurnSeed"/>) is a multiple of the ticks per turn, so the buildings' work spreads over
    /// the turn's ticks instead of all landing on one. The original runs every building once a game turn; the spread changes
    /// only which tick of that turn.
    /// </summary>
    public static class BuildingTurn
    {
        /// <summary>True on the building's turn tick.</summary>
        public static bool IsTurnTick(long tick, byte seed, int ticksPerTurn) => ((tick + seed) % ticksPerTurn) == 0;

        /// <summary>
        /// The building's own turn number, offset by its seed so periodic work (every 4, 16 … turns) is spread too; read on its
        /// turn tick.
        /// </summary>
        public static long Own(long tick, byte seed, int ticksPerTurn) => ((tick + seed) / ticksPerTurn) + seed;

        /// <summary>True every <paramref name="period"/> own turns (any period, at least 1).</summary>
        public static bool Every(long own, int period) => own % (period < 1 ? 1 : period) == 0;
    }
}
