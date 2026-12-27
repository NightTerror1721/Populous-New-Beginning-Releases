using Populous.Core.Identity;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Movement
{
    /// <summary>One pool of movers (units or vehicles), read only (what presentation and the console see of <see cref="IMoverPool"/>).</summary>
    public interface IMoverPoolView
    {
        /// <summary>The kind of entity in this pool.</summary>
        EntityKind Kind { get; }

        /// <summary>One past the highest slot ever used.</summary>
        int HighWater { get; }

        /// <summary>True when <paramref name="slot"/> holds a live mover.</summary>
        bool IsAliveSlot(int slot);

        /// <summary>The id of the mover in <paramref name="slot"/>.</summary>
        EntityId IdAt(int slot);

        /// <summary>Movement state of the mover in <paramref name="slot"/>.</summary>
        ref readonly MoverState Mover(int slot);

        /// <summary>Transform of the mover in <paramref name="slot"/>.</summary>
        ref readonly EntityTransform Transform(int slot);

        /// <summary>How the mover in <paramref name="slot"/> moves.</summary>
        MovementStats Stats(int slot);

        /// <summary>Tribe of the mover in <paramref name="slot"/>.</summary>
        TribeId Owner(int slot);

        /// <summary>
        /// The phase of the mover's turn (finding C): its turn starts on the ticks where (tick + phase) % ticks per turn is 0.
        /// A unit's is its <see cref="Entities.UnitData.TurnSeed"/>, the same its activities, statuses, falls and death use
        /// (<see cref="Behaviours.UnitTurn"/>); a vehicle's is its slot.
        /// </summary>
        int TurnPhase(int slot);
    }
}
