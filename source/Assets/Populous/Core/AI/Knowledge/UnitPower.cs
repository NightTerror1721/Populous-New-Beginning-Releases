namespace Populous.AI.Knowledge
{
    /// <summary>
    /// What one unit of a definition can do in a fight (plan F15.3, design module <c>valuation</c>, part Power): damage per
    /// second against people and against buildings, health and reach. Estimates from the combat numbers, not a simulation.
    /// </summary>
    public readonly struct UnitPower
    {
        /// <summary>A power.</summary>
        public UnitPower(int dpsUnits, int dpsBuildings, int health, int rangeCells)
        {
            DpsUnits = dpsUnits;
            DpsBuildings = dpsBuildings;
            Health = health;
            RangeCells = rangeCells;
        }

        /// <summary>Damage per second against people.</summary>
        public int DpsUnits { get; }

        /// <summary>Damage per second against buildings.</summary>
        public int DpsBuildings { get; }

        /// <summary>Health.</summary>
        public int Health { get; }

        /// <summary>Reach in cells (0 = melee).</summary>
        public int RangeCells { get; }
    }
}
