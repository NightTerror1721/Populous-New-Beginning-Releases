using Populous.Core.Identity;

namespace Populous.Simulation.Tribes
{
    /// <summary>Where a tribe's mana income goes (plan F10.9): the spells' charges or the pool.</summary>
    public interface IManaIncome
    {
        /// <summary>Income (or a loss, when negative) of <paramref name="tribe"/>.</summary>
        void Receive(TribeId tribe, int amount);

        /// <summary>
        /// Mana that is not income (the start mana, a trickle of slow mana) shared out the same way: the charge-rate bar keeps
        /// the last income. <paramref name="atOnce"/>: mana given whole (the start mana, <c>give-mana</c>), which the charge
        /// bars show at once instead of gliding (<c>mana.given</c>); false for a trickle of slow mana.
        /// </summary>
        void Distribute(TribeId tribe, int amount, bool atOnce);
    }
}
