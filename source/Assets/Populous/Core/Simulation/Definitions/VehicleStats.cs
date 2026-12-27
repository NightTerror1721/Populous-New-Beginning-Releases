using System.Collections.Generic;
using Populous.Data.Definitions;

namespace Populous.Simulation.Definitions
{
    /// <summary>A vehicle definition ready for the match.</summary>
    public readonly struct VehicleStats
    {
        internal VehicleStats(VehicleDefinition definition, MovementStats movement, int lifeTicks)
        {
            Definition = definition;
            Movement = movement;
            LifeTicks = lifeTicks;
        }

        /// <summary>The definition (seats, reach, cursor, death).</summary>
        public VehicleDefinition Definition { get; }

        /// <summary>"boat", "balloon".</summary>
        public string Id => Definition.Id;

        /// <summary>How it moves.</summary>
        public MovementStats Movement { get; }

        /// <summary>Most riders at once.</summary>
        public int Capacity => Definition.Capacity;

        /// <summary>Its life (health and idle turns, one counter; plan F12, D5).</summary>
        public int Life => Definition.Life;

        /// <summary>Ticks an unused vehicle lasts (<see cref="Life"/> turns).</summary>
        public int LifeTicks { get; }

        /// <summary>Where riders sit, seat 0 first (may be empty: everyone at the centre).</summary>
        public IReadOnlyList<VehicleSeat> Seats => Definition.Seats;

        /// <summary>True for a flying vehicle (air domain): riders board it straight and fly with it.</summary>
        public bool Flies => Movement.Domain == MovementDomain.Air;
    }
}
