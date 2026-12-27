using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The numbers of casting, charging and the shaman's life (plan F10.8–F10.11): <c>spellRules</c> in the definitions. The
    /// original's: the cast pose lasts 8 turns from the trance's start and the shot leaves after 6 of them (spell state 3), the
    /// range is checked every 4th turn on the way, shots start 0x60 above the shaman or at the absolute height 0xa80 + 0x60
    /// from the sky, bonus charges up to 15, ×4/3 range on a drum tower, rebound 4,096 away, rebirth after 467 turns, 25 % of
    /// the mana lost at her death and 25 % of that to the killer. Every tribe charges its spells one by one (the original's
    /// computer mana pool is gone).
    /// </summary>
    public sealed class SpellRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "tranceTurns", "castPoseTurns", "casterShotHeight", "skyShotHeight", "maxBonusCharges", "towerRangePercent", "reboundDistance",
            "rebirthTurns", "manaLostPercent", "manaToKillerPercent", "lives", "playerCanMoveSite", "launchHop", "rangeCheckTurns",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public SpellRules(IReadOnlyList<int> values)
            : base("spellRules", KeyNames, values)
        {
        }

        /// <summary>The original's numbers.</summary>
        public static SpellRules Original { get; } = new SpellRules(new[] { 6, 8, 0x60, 0xa80, 15, 133, 4096, 467, 25, 25, 0, 1, 0x30, 4 });

        /// <summary>Turns of the shaman's trance before the shot.</summary>
        public int TranceTurns => Value(0);

        /// <summary>Turns the cast pose lasts from the trance's start (the shot comes inside it); then she is free.</summary>
        public int CastPoseTurns => Value(1);

        /// <summary>Height above the shaman where her shot starts.</summary>
        public int CasterShotHeight => Value(2);

        /// <summary>Absolute height a sky shot starts at, before the shot's own 0x60 (<see cref="CasterShotHeight"/>).</summary>
        public int SkyShotHeight => Value(3);

        /// <summary>Most bonus charges a spell can hold.</summary>
        public int MaxBonusCharges => Value(4);

        /// <summary>Range percent on (or in) a finished garrison building (the drum tower).</summary>
        public int TowerRangePercent => Value(5);

        /// <summary>Distance a rebounding shot flies to.</summary>
        public int ReboundDistance => Value(6);

        /// <summary>Turns before a dead shaman is born again at her site.</summary>
        public int RebirthTurns => Value(7);

        /// <summary>Percent of the tribe's mana lost when its shaman dies.</summary>
        public int ManaLostPercent => Value(8);

        /// <summary>Percent of what the tribe held given to the killer's tribe.</summary>
        public int ManaToKillerPercent => Value(9);

        /// <summary>Lives of a shaman (0 = unlimited).</summary>
        public int Lives => Value(10);

        /// <summary>1 when a player may order the shaman to move the reincarnation site.</summary>
        public int PlayerCanMoveSite => Value(11);

        /// <summary>Height units the shaman hops at the launch, unless on a building's cell.</summary>
        public int LaunchHop => Value(12);

        /// <summary>The walk to the cast point checks the range every this many turns (a power of two).</summary>
        public int RangeCheckTurns => Value(13);
    }
}
