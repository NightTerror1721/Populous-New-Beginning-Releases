using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Spells;

namespace Populous.Presentation.Spells
{
    /// <summary>
    /// The cast-mode pointer's look as the original chooses it: the "no" sign when the pointer is not over ground, the tribe
    /// has no shaman, it cannot pay (availability with mana ≠ 3), the target is out of range (−2) or refused (Land bridge on
    /// water, −3); the walk icon besides when only the range fails — −2 is returned before the payment and the target are
    /// looked at. The original's own-shaman-cell refusal (hint 598) is dropped: her cell can be targeted. Reads the world only
    /// (<see cref="SpellRange"/>, <see cref="SpellCharging.CanPay"/>, <see cref="Casting.RefusesTarget"/>); no allocation; no
    /// engine types.
    /// </summary>
    public static class SpellCursorChooser
    {
        /// <summary>The look for <paramref name="tribe"/> casting <paramref name="spell"/> at <paramref name="ground"/> (none when <paramref name="hasGround"/> is false).</summary>
        public static SpellCursorLook Choose(IWorldView world, TribeId tribe, int spell, bool hasGround, WorldCoord ground)
        {
            if (world == null || (uint)spell >= (uint)world.Definitions.Source.Spells.Count)
            {
                return SpellCursorLook.Pointer;
            }

            if (!hasGround)
            {
                return SpellCursorLook.Invalid;
            }

            EntityId shaman = world.ShamanLife.ShamanOf(tribe);
            if (shaman.IsNone || !world.Entities.Units.TryRead(shaman, out _))
            {
                return SpellCursorLook.Invalid;
            }

            if (!SpellRange.InRange(world, shaman, spell, ground))
            {
                return SpellCursorLook.OutOfRange;
            }

            if (world.SpellCharging.CanPay(tribe, spell) != CastRefusal.None || Casting.RefusesTarget(world, spell, shaman, ground) != CastRefusal.None)
            {
                return SpellCursorLook.Invalid;
            }

            return SpellCursorLook.Valid;
        }
    }
}
