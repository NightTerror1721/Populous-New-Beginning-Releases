using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Statuses
{
    /// <summary>
    /// Code-backed kinds of status modifiers (plan F10.4, D14). A new kind is new code (the documented extension point); the
    /// names in content are <c>StatusModifierDefinition.KindNames</c>, in this order.
    /// </summary>
    public enum StatusModifierKind : byte
    {
        /// <summary>Damage dealt, percent.</summary>
        DamagePercent = 0,

        /// <summary>Maximum health, percent.</summary>
        MaxHealthPercent = 1,

        /// <summary>Speed, percent.</summary>
        SpeedPercent = 2,

        /// <summary>Other tribes do not see it (presentation) nor pick it (selectors without <c>seeHidden</c>).</summary>
        HiddenFromOthers = 3,

        /// <summary>Spells with these tags hitting its cell rebound.</summary>
        ReboundTags = 4,

        /// <summary>The unit belongs to the status's source tribe while it lasts.</summary>
        OwnerOverride = 5,

        /// <summary>A ghost: deleted instead of dying, not counted as population.</summary>
        Ghost = 6,

        /// <summary>Spells with these tags do not affect it.</summary>
        ImmuneTags = 7,

        /// <summary>Gives no mana.</summary>
        NoMana = 8,

        /// <summary>How fast the shaman's blast recharges, percent (bloodlust: 800).</summary>
        BlastPercent = 9,

        /// <summary>Damage taken × 100 / percent (bloodlust: 800 = one eighth).</summary>
        Toughness = 10,

        /// <summary>No damage but forced damage (fights) gets through (the shield).</summary>
        SpellShield = 11,

        /// <summary>Preachers cannot take it as a listener (bloodlust).</summary>
        NotPreachable = 12,
    }
}
