using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// What a spell does to its targets, as the AI estimates it (design catalogue <c>spells</c>, facts; plan F15.9a): within
    /// <see cref="RadiusCells"/> of the cast point each enemy person loses <see cref="UnitDamage"/> health (or the first
    /// <see cref="Kills"/> die, or <see cref="Takes"/> are taken over), each enemy building <see cref="BuildingDamage"/>
    /// percent of its value (the one it is cast on, within one cell, <see cref="HitBuildingDamage"/> when higher: a whirlwind
    /// takes that one; those within <see cref="CoreRadiusCells"/> <see cref="CoreBuildingDamage"/> when higher: an earthquake's
    /// fault rarely reaches its rim). The AI casts it on its own only at <see cref="MinTargets"/> people or more. All zero = no
    /// estimate (the AI does not cast it opportunistically).
    /// </summary>
    public readonly struct AiSpellEffect : IEquatable<AiSpellEffect>
    {
        /// <summary>An effect.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A negative number, or a building damage above 100.</exception>
        public AiSpellEffect(int radiusCells, int unitDamage, int kills, int buildingDamage, int takes, int minTargets, int copies = 0,
            int hitBuildingDamage = 0, int coreRadiusCells = 0, int coreBuildingDamage = 0)
        {
            if (radiusCells < 0 || unitDamage < 0 || kills < 0 || takes < 0 || minTargets < 0 || copies < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(radiusCells), "must not be negative");
            }

            if (buildingDamage < 0 || buildingDamage > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(buildingDamage), buildingDamage, "must be 0-100");
            }

            if (hitBuildingDamage < 0 || hitBuildingDamage > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(hitBuildingDamage), hitBuildingDamage, "must be 0-100");
            }

            if (coreRadiusCells < 0 || coreBuildingDamage < 0 || coreBuildingDamage > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(coreBuildingDamage), coreBuildingDamage, "must be 0-100, in a radius not negative");
            }

            RadiusCells = radiusCells;
            UnitDamage = unitDamage;
            Kills = kills;
            BuildingDamage = buildingDamage;
            Takes = takes;
            MinTargets = minTargets;
            Copies = copies;
            HitBuildingDamage = hitBuildingDamage;
            CoreRadiusCells = coreRadiusCells;
            CoreBuildingDamage = coreBuildingDamage;
        }

        /// <summary>Radius round the cast point, in cells (0 = the target cell).</summary>
        public int RadiusCells { get; }

        /// <summary>Health each enemy person in the area loses.</summary>
        public int UnitDamage { get; }

        /// <summary>People in the area it kills outright (the most valuable first), 0 = none.</summary>
        public int Kills { get; }

        /// <summary>Percent of each enemy building's value it destroys.</summary>
        public int BuildingDamage { get; }

        /// <summary>Percent of the value of the enemy building it is cast on (within one cell) it destroys, when above
        /// <see cref="BuildingDamage"/> (0 = as the others).</summary>
        public int HitBuildingDamage { get; }

        /// <summary>Cells round the cast point where buildings lose <see cref="CoreBuildingDamage"/>.</summary>
        public int CoreRadiusCells { get; }

        /// <summary>Percent of the value of the enemy buildings within <see cref="CoreRadiusCells"/> it destroys, when above
        /// <see cref="BuildingDamage"/> (0 = as the others).</summary>
        public int CoreBuildingDamage { get; }

        /// <summary>Enemy people in the area it takes over for a while (hypnotism), 0 = none.</summary>
        public int Takes { get; }

        /// <summary>Fewest enemy people in the area for an opportunistic cast.</summary>
        public int MinTargets { get; }

        /// <summary>Copies of the tribe's best person in the area it makes (ghost army: braves; specialists count half), 0 = none.</summary>
        public int Copies { get; }

        /// <summary>Whether it carries no estimate.</summary>
        public bool IsNone => Equals(default(AiSpellEffect));

        /// <inheritdoc />
        public bool Equals(AiSpellEffect other) =>
            RadiusCells == other.RadiusCells && UnitDamage == other.UnitDamage && Kills == other.Kills && BuildingDamage == other.BuildingDamage
            && Takes == other.Takes && MinTargets == other.MinTargets && Copies == other.Copies && HitBuildingDamage == other.HitBuildingDamage
            && CoreRadiusCells == other.CoreRadiusCells && CoreBuildingDamage == other.CoreBuildingDamage;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is AiSpellEffect other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((((((((((((((((((RadiusCells * 31) + UnitDamage) * 31) + Kills) * 31) + BuildingDamage) * 31) + Takes) * 31) + MinTargets) * 31) + Copies) * 31) + HitBuildingDamage) * 31) + CoreRadiusCells) * 31) + CoreBuildingDamage);
    }
}
