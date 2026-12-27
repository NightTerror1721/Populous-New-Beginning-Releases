using System;
using Populous.Data.Definitions;
using Populous.Data.Timing;

namespace Populous.Simulation.Definitions
{
    /// <summary>
    /// A movement profile ready for the ticks (plan F7, §3.4, D34): linear rates in raw units (1/256 unit) per tick,
    /// angle amounts and per-turn factors kept per turn (evaluated once per turn and spread over its ticks with
    /// <see cref="TurnSpread"/>), durations in ticks. One per unit and vehicle definition, built once at load.
    /// </summary>
    public sealed class MovementStats
    {
        internal MovementStats(MovementProfile profile, int layerIndex, int baseSpeedUnitsPerTurn, int walkableHeightStep, in TickConverter converter,
            ArrivalRule arrival = ArrivalRule.SharedCell)
        {
            Arrival = arrival;
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            LayerIndex = layerIndex;
            TicksPerTurn = Math.Max(1, converter.TicksPerUnit);
            BaseSpeedPerTurn = baseSpeedUnitsPerTurn;
            BaseSpeed = converter.SpeedToSubUnitsPerTick(baseSpeedUnitsPerTurn);
            MinMovingSpeed = converter.SpeedToSubUnitsPerTick(profile.MinMovingSpeed);
            StopSpeed = converter.SpeedToSubUnitsPerTick(profile.StopSpeed);
            MaxHeightStep = profile.MaxHeightStep == 0 ? walkableHeightStep : profile.MaxHeightStep;
            if (profile.Slope != null)
            {
                SlopeMinStep = converter.SpeedToSubUnitsPerTick(profile.Slope.MinStep);
            }
        }

        /// <summary>The data this was built from (per-turn values).</summary>
        public MovementProfile Profile { get; }

        /// <summary>How the mover arrives (F7.11).</summary>
        public ArrivalRule Arrival { get; }

        /// <summary>Land, sea or air.</summary>
        public MovementDomain Domain => Profile.Domain;

        /// <summary>Index of the navigation layer, or −1 for air.</summary>
        public int LayerIndex { get; }

        /// <summary>Ticks per original turn (4 at 48 ticks per second).</summary>
        public int TicksPerTurn { get; }

        /// <summary>Base speed in world units per turn (the original's value; flight look-ahead uses it, §3.4).</summary>
        public int BaseSpeedPerTurn { get; }

        /// <summary>Base speed, raw units per tick.</summary>
        public int BaseSpeed { get; }

        /// <summary>Speed an accelerating mover starts from, raw per tick.</summary>
        public int MinMovingSpeed { get; }

        /// <summary>Speed under which a braking mover stops, raw per tick.</summary>
        public int StopSpeed { get; }

        /// <summary>Smallest slope step, raw per tick (land).</summary>
        public int SlopeMinStep { get; }

        /// <summary>Largest height step a land mover walks.</summary>
        public int MaxHeightStep { get; }
    }
}
