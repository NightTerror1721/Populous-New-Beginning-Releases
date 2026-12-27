using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Tribes
{
    /// <summary>Every tribe's mana, population, housing and plans, read only (what presentation, UI and the console see of <see cref="TribeEconomy"/>).</summary>
    public interface ITribeEconomyView
    {
        /// <inheritdoc cref="TribeEconomy.Rules"/>
        GameRules Rules { get; }

        /// <inheritdoc cref="TribeEconomy.BaseHousing"/>
        int BaseHousing { get; }

        /// <summary>The economy of <paramref name="tribe"/>.</summary>
        ref readonly TribeEconomyState this[TribeId tribe] { get; }

        /// <inheritdoc cref="TribeEconomy.VehicleUseOf"/>
        VehicleUse VehicleUseOf(TribeId tribe, VehicleRules rules);

        /// <inheritdoc cref="TribeEconomy.PeopleCap"/>
        int PeopleCap(TribeId tribe);

        /// <inheritdoc cref="TribeEconomy.CanGrow"/>
        bool CanGrow(TribeId tribe);

        /// <inheritdoc cref="TribeEconomy.IsStanding"/>
        bool IsStanding(TribeId tribe);

        /// <inheritdoc cref="TribeEconomy.IsAvailable"/>
        bool IsAvailable(TribeId tribe, DefinitionIndex building);

        /// <inheritdoc cref="TribeEconomy.IsDiscoverable"/>
        bool IsDiscoverable(DefinitionIndex building);

        /// <inheritdoc cref="TribeEconomy.IsPermanent"/>
        bool IsPermanent(TribeId tribe, DefinitionIndex building);

        /// <inheritdoc cref="TribeEconomy.UsesOf"/>
        int UsesOf(TribeId tribe, DefinitionIndex building);

        /// <inheritdoc cref="TribeEconomy.PendingManaCount"/>
        int PendingManaCount { get; }

        /// <inheritdoc cref="TribeEconomy.PendingMana"/>
        long PendingMana(TribeId tribe);

        /// <inheritdoc cref="TribeEconomy.PendingManaDelay"/>
        int PendingManaDelay(TribeId tribe);

        /// <inheritdoc cref="TribeEconomy.IsManaFlowing"/>
        bool IsManaFlowing(TribeId tribe);

        /// <inheritdoc cref="TribeEconomy.CountOf"/>
        int CountOf(TribeId tribe, DefinitionIndex unit);
    }
}
