using Populous.Data.Definitions;

namespace Populous.Simulation.Definitions
{
    /// <summary>A unit definition in simulation units: converted once, when the match is created (ARCHITECTURE §3.1).</summary>
    public readonly struct UnitStats
    {
        internal UnitStats(string id, UnitRole role, int life, int speedRawPerTick, int meleeDamage, bool selectable, int woodCarry = 0,
            int chopTurns = 0, int populationWeight = 0, UnitCombat combat = null)
        {
            Combat = combat ?? UnitCombat.None;
            PopulationWeight = populationWeight;
            WoodCarry = woodCarry;
            ChopTurns = chopTurns;
            Selectable = selectable;
            Id = id;
            Role = role;
            Life = life;
            SpeedRawPerTick = speedRawPerTick;
            MeleeDamage = meleeDamage;
        }

        /// <summary>The definition's id ("brave").</summary>
        public string Id { get; }

        /// <summary>Behaviour family.</summary>
        public UnitRole Role { get; }

        /// <summary>Health points at full life.</summary>
        public int Life { get; }

        /// <summary>Speed in world sub-units (1/256 unit, the raw unit of a coordinate) per tick.</summary>
        public int SpeedRawPerTick { get; }

        /// <summary>Damage of one melee blow; 0 when it does not fight in melee.</summary>
        public int MeleeDamage { get; }

        /// <summary>Wood units per trip; 0 = cannot gather (plan F8, D19).</summary>
        public int WoodCarry { get; }

        /// <summary>Turns to chop a load.</summary>
        public int ChopTurns { get; }

        /// <summary>Whether its owner can select it (plan F6, D4).</summary>
        public bool Selectable { get; }

        /// <summary>What the unit adds to its tribe's growth count (<see cref="UnitDefinition.PopulationWeight"/>).</summary>
        public int PopulationWeight { get; }

        /// <summary>Its combat numbers (plan F11.2).</summary>
        public UnitCombat Combat { get; }
    }
}
