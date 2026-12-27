using System;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>The recipe of a new building style: a sibling of the original's four, with its own roofs and proportions.</summary>
    internal sealed class BuildingStyle
    {
        private BuildingStyle(int number)
        {
            Number = number;
        }

        /// <summary>The four new styles (5 … 8).</summary>
        public static readonly BuildingStyle[] All =
        {
            // Bell roofs with a twist, wide eaves.
            new BuildingStyle(5)
            {
                TowerLayer = 3,
                Roof = new RoofShape { Height = 1.0, Bell = 0.4, Flare = 0.16, Drop = 0.08, Twist = 0.5 },
                HutRoof = new RoofShape { Height = 1.0, Bell = 0.4, Flare = 0.12, Drop = 0.05, Twist = 0.0 },
            },

            // Sturdy: a wider, lower main body, the smaller parts pushed out and lower.
            new BuildingStyle(6)
            {
                TowerLayer = 0,
                Roof = new RoofShape { Height = 1.0, Bell = 0.15 },
                HutRoof = new RoofShape { Height = 1.0, Bell = 0.15 },
                Rings = new RingShape { EaveRadius = 1.04, EaveRise = 0, TopRadius = 1.3, TopRise = -0.12, ApexRise = -0.06, BodyHeight = 0.96, BodyRadius = 1.03 },
                Temple = new RingShape { EaveRadius = 1.1, EaveRise = -40, TopRadius = 1.7, TopRise = -170, ApexRise = -230, BodyHeight = 0.9, BodyRadius = 1.04 },
                Edit = (main, part) => part == main ? new BodyEdit(1.05, 0.96) : Away(part, main, 0.06, -0.02, 1.04),
            },

            // Rearranged: the smaller parts swung round the main one; steep, pointed roofs.
            new BuildingStyle(7)
            {
                TowerLayer = 1,
                Roof = new RoofShape { Height = 1.0, Sweep = 0.06 },
                HutRoof = new RoofShape { Height = 1.0, Sweep = 0.06 },
                Rings = new RingShape { EaveRadius = 1.05, EaveRise = -0.03, TopRadius = 0.7, TopRise = 0.12, ApexRise = 0.16 },
                Temple = new RingShape { EaveRadius = 1.12, EaveRise = -60, TopRadius = 0.6, TopRise = 110, ApexRise = 200, PoleRadius = 1.08 },
                Edit = (main, part) => part == main ? new BodyEdit(0.97, 1.0) : new BodyEdit(1.0, 1.0, orbit: 0.12),
            },

            // Slender: a narrower, taller main body, the smaller parts tucked in and raised.
            new BuildingStyle(8)
            {
                TowerLayer = 2,
                Roof = new RoofShape { Height = 1.06 },
                HutRoof = new RoofShape { Height = 1.06 },
                Rings = new RingShape { EaveRadius = 0.95, TopRise = 0.08, BodyHeight = 1.06, BodyRadius = 0.97 },
                Temple = new RingShape { EaveRadius = 0.95, TopRise = 60, ApexRise = 60, BodyHeight = 1.12, BodyRadius = 0.94, PoleRadius = 0.96 },
                Edit = (main, part) => part == main ? new BodyEdit(0.95, 1.05) : Away(part, main, -0.04, 0.04, 0.95),
            },
        };

        /// <summary>5 … 8.</summary>
        public int Number { get; }

        /// <summary>The original style whose tower it starts from (the other buildings start from the mean of the four).</summary>
        public int TowerLayer { get; private set; }

        /// <summary>Its roofs.</summary>
        public RoofShape Roof { get; private set; }

        /// <summary>The huts' roofs.</summary>
        public RoofShape HutRoof { get; private set; }

        /// <summary>Its eaves, crowns and walls, or null.</summary>
        public RingShape Rings { get; private set; }

        /// <summary>The temple's, or null to treat it as the other buildings.</summary>
        public RingShape Temple { get; private set; }

        /// <summary>What it does to a part, given the main one; or null.</summary>
        public Func<RoofPart, RoofPart, BodyEdit> Edit { get; private set; }

        // A part moved away from the main one by some cells (less than 0: closer).
        private static BodyEdit Away(RoofPart part, RoofPart main, double cells, double rise, double width)
        {
            double dx = part.X - main.X, dz = part.Z - main.Z;
            double length = Math.Sqrt((dx * dx) + (dz * dz));
            return length < 1 ? new BodyEdit(width, 1.0, 0, rise, 0) : new BodyEdit(width, 1.0, dx / length * cells, rise, dz / length * cells);
        }
    }
}
