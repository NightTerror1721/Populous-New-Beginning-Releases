using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Events;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Spells
{
    /// <summary>Mana for spells, read only (what presentation, UI and the console see of <see cref="SpellCharging"/>).</summary>
    public interface ISpellChargingView
    {
        /// <inheritdoc cref="SpellCharging.LastIncome"/>
        int LastIncome(TribeId tribe);

        /// <inheritdoc cref="SpellCharging.OptimalIncome"/>
        int OptimalIncome(TribeId tribe);

        /// <inheritdoc cref="SpellCharging.CanPay"/>
        CastRefusal CanPay(TribeId tribe, int spell);

        /// <inheritdoc cref="SpellCharging.HeldMana"/>
        long HeldMana(TribeId tribe);
    }
}
