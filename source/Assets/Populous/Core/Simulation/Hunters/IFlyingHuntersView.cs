using Populous.Core.Identity;

namespace Populous.Simulation.Hunters
{
    /// <summary>The flying hunters (the Angel of Death), read only (what presentation sees of <see cref="FlyingHunters"/>).</summary>
    public interface IFlyingHuntersView
    {
        /// <summary>Hunters alive.</summary>
        int Count { get; }

        /// <summary>Slots a view scans (<see cref="Read"/>).</summary>
        int SlotCount { get; }

        /// <summary>True when <paramref name="unit"/> is a hunter.</summary>
        bool IsHunter(EntityId unit);

        /// <summary>A copy of the state of <paramref name="unit"/>; false when it is no hunter.</summary>
        bool TryGet(EntityId unit, out HunterState state);

        /// <summary>The state in slot <paramref name="slot"/> (none when <see cref="HunterState.Unit"/> is none).</summary>
        ref readonly HunterState Read(int slot);
    }
}
