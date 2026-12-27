using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The <c>economy.visibility</c> section: the fog of war's sight radii and limits. Every key is optional in the file; a
    /// missing one keeps the default. People's radius is per type (<see cref="UnitCombat.SightCells"/>).
    /// </summary>
    public sealed class VisibilityRules : IntRuleSet
    {
        /// <summary>Key names, in order.</summary>
        public static readonly string[] KeyNames =
        {
            "buildingSightCells", "vehicleSightCells", "startRevealCells", "maxSightCells", "heightPerSight", "revealAreaCells",
        };

        /// <summary>The largest radius any source may have, cells.</summary>
        public const int RadiusLimit = 64;

        /// <summary>Rules from values in <see cref="KeyNames"/> order.</summary>
        /// <exception cref="ArgumentException">A radius above <see cref="RadiusLimit"/> or a height per sight of 0.</exception>
        public VisibilityRules(IReadOnlyList<int> values)
            : base("economy.visibility", KeyNames, values)
        {
            if (MaxSightCells < 1 || MaxSightCells > RadiusLimit || BuildingSightCells > MaxSightCells || VehicleSightCells > MaxSightCells
                || StartRevealCells > RadiusLimit || RevealAreaCells > RadiusLimit)
            {
                throw new ArgumentException("economy.visibility: radii must be at most maxSightCells (1 … " + RadiusLimit + ")");
            }

            if (HeightPerSight < 1)
            {
                throw new ArgumentException("economy.visibility: heightPerSight must be 1 or more");
            }
        }

        /// <summary>The defaults (the 1.5's buildings 5, the original's person reveal 5, the 1.5's player disc 10).</summary>
        public static VisibilityRules Original { get; } = new VisibilityRules(new[] { 5, 5, 10, 24, 2048, 5 });

        /// <summary>Sight of a finished or building building, cells.</summary>
        public int BuildingSightCells => Value(0);

        /// <summary>Sight of a vehicle, cells (its riders see from it).</summary>
        public int VehicleSightCells => Value(1);

        /// <summary>Disc each tribe has explored at the start, round its start point.</summary>
        public int StartRevealCells => Value(2);

        /// <summary>No source sees farther, cells (height bonus included).</summary>
        public int MaxSightCells => Value(3);

        /// <summary>The ground height that adds one whole radius (as the drum tower).</summary>
        public int HeightPerSight => Value(4);

        /// <summary>Default radius of the <c>reveal-fog</c> piece.</summary>
        public int RevealAreaCells => Value(5);
    }
}
