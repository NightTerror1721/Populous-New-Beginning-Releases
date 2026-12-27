using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The <c>economy.damage</c> section: how fast a building's damage meter falls, and how a building on fire burns.
    /// </summary>
    public sealed class DamageRules : IntRuleSet
    {
        /// <summary>Key names, in order.</summary>
        public static readonly string[] KeyNames =
        {
            "decayEveryTurns", "fireTurns", "fireEjectAt", "fireWoodAt", "fireNearSmoke", "fireNearSmokeRange", "fireEjectSmoke", "repairDelay", "fireLookTurns", "defeatedStep",
            "defeatedRandom", "defeatedSpread", "damagedStopsWorking",
        };

        /// <summary>Rules from values in <see cref="KeyNames"/> order.</summary>
        public DamageRules(IReadOnlyList<int> values)
            : base("economy.damage", KeyNames, values)
        {
        }

        /// <summary>The original's numbers.</summary>
        public static DamageRules Original { get; } = new DamageRules(new[] { 4, 127, 119, 79, 8, 8, 24, 1200, 0x87, 24, 128, 16, 0 });

        /// <summary>The game's rules (what the importer writes): the original's numbers, with <see cref="DamagedStopsWorking"/>
        /// on.</summary>
        public static DamageRules Game { get; } = new DamageRules(new[] { 4, 127, 119, 79, 8, 8, 24, 1200, 0x87, 24, 128, 16, 1 });

        /// <summary>Turns between two −1 steps of the damage meter.</summary>
        public int DecayEveryTurns => Value(0);

        /// <summary>
        /// Turns a building burns once set on fire; read when it is lit, so changing it changes the burn. The roar 0x53 plays
        /// while the counter is above <see cref="FireWoodAt"/>.
        /// </summary>
        public int FireTurns => Value(1);

        /// <summary>Turns left when the occupants run out (119).</summary>
        public int FireEjectAt => Value(2);

        /// <summary>Turns left when the fire costs the building a unit of wood (79).</summary>
        public int FireWoodAt => Value(3);

        /// <summary>Least smoke-trail turns of the owner's people standing on the building when it catches fire (8).</summary>
        public int FireNearSmoke => Value(4);

        /// <summary>Random extra smoke-trail turns of those people (0 … 7).</summary>
        public int FireNearSmokeRange => Value(5);

        /// <summary>Smoke-trail turns of the occupants put out by the fire (24).</summary>
        public int FireEjectSmoke => Value(6);

        public int RepairDelay => Value(7);

        /// <summary>
        /// Turns each of a burning building's fires lives: fixed and not tied to the building's counter, so they outlive it by
        /// 8 turns (and burn on over the ruin when the building is destroyed).
        /// </summary>
        public int FireLookTurns => Value(8);

        /// <summary>
        /// A defeated tribe's buildings fall apart: the fixed part.
        /// </summary>
        public int DefeatedStep => Value(9);

        /// <summary>The random part of that step: 0 … this − 1 (128 = rand &amp; 0x7f).</summary>
        public int DefeatedRandom => Value(10);

        /// <summary>
        /// At the defeat each building's meter starts at its limit − (index &amp; 15) × this (in the original: 16), so they do
        /// not all lose their wood on the same turn.
        /// </summary>
        public int DefeatedSpread => Value(11);

        /// <summary>
        /// 1: a finished building that damage takes wood from (the meter, the fire, the whirlwind, the earthquake) stops
        /// working at once: its occupants are put out and it is under construction again (no births, training or garrison,
        /// nobody goes in, drawn at its stage) until its wood is back (the game's value). 0 (the original): it stays finished
        /// (the original state 2) and keeps working, losing its occupants only on a stage lost from 3 or more or to the fire
        /// (119), and is under construction only once a fire ends.
        /// </summary>
        public bool DamagedStopsWorking => Value(12) != 0;
    }
}
