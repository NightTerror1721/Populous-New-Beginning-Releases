using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Combat
{
    /// <summary>The match's fights, read only (what presentation, UI and the console see of <see cref="FightStore"/>).</summary>
    public interface IFightStoreView
    {
        /// <inheritdoc cref="FightStore.Capacity"/>
        int Capacity { get; }

        /// <inheritdoc cref="FightStore.ActiveCount"/>
        int ActiveCount { get; }

        /// <inheritdoc cref="FightStore.IsActive"/>
        bool IsActive(int fight);

        /// <inheritdoc cref="FightStore.Get"/>
        ref readonly Fight Get(int fight);

        /// <inheritdoc cref="FightStore.TryGet"/>
        bool TryGet(int fight, out Fight value);

        /// <inheritdoc cref="FightStore.Slot"/>
        ref readonly FighterSlot Slot(int fight, int slot);

        /// <inheritdoc cref="FightStore.FightOf"/>
        int FightOf(EntityId unit);

        /// <inheritdoc cref="FightStore.SlotOf"/>
        int SlotOf(int fight, EntityId unit);
    }
}
