using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Spells;

namespace Populous.UI.Spells
{
    /// <summary>
    /// What a spell button's look is decided from (research SpellPanel-states §0, §1): the world's facts about the tribe's spell
    /// and the pointer's state on the button. <see cref="SpellButtonLook.Of(in SpellButtonFacts, Span{SpellPipKind})"/> turns
    /// it into the look as pure logic; <see cref="Read"/> fills it from the world without changing it.
    /// </summary>
    public struct SpellButtonFacts
    {
        /// <summary>The spell index.</summary>
        public int Spell;

        /// <summary>The tribe has the spell.</summary>
        public bool Owned;

        /// <summary>A trigger of the level can give it.</summary>
        public bool Discoverable;

        /// <summary>The spell cheat is on: every spell has charges.</summary>
        public bool Infinite;

        /// <summary>Normal charges.</summary>
        public int Charges;

        /// <summary>Bonus ("once") charges.</summary>
        public int BonusCharges;

        /// <summary>The spell's most charges.</summary>
        public int MaxCharges;

        /// <summary>Its charging is off.</summary>
        public bool Paused;

        /// <summary>The mana cost (the bar's whole).</summary>
        public int Cost;

        /// <summary>Mana toward the next charge.</summary>
        public int Progress;

        /// <summary>Mana flows to the tribe from a transfer (the sparkle's condition; see <see cref="Read"/>).</summary>
        public bool ManaFlowing;

        /// <summary>A mouse button is held on the button.</summary>
        public bool Held;

        /// <summary>The pointer is on the button.</summary>
        public bool Hovered;

        /// <summary>
        /// The facts of <paramref name="spell"/> for <paramref name="tribe"/> with the pointer's <paramref name="held"/> /
        /// <paramref name="hovered"/>. <see cref="ManaFlowing"/>: the tribe has mana queued (<c>TribeEconomy.PendingMana</c>
        /// &gt; 0; so the pool stands for both).
        /// </summary>
        public static SpellButtonFacts Read(IWorldView world, TribeId tribe, int spell, bool held, bool hovered)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            SpellDefinition definition = world.Definitions.Source.Spells[spell];
            TribeSpellState state = world.Spells.State(tribe, spell); // a copy: the view only reads
            return new SpellButtonFacts
            {
                Spell = spell,
                Owned = state.Availability != SpellAvailability.None,
                Discoverable = world.Spells.IsDiscoverable(spell),
                Infinite = world.Spells.IsInfinite(tribe),
                Charges = state.Charges,
                BonusCharges = state.BonusCharges,
                MaxCharges = definition.MaxCharges,
                Paused = state.Paused,
                Cost = definition.ManaCost,
                Progress = state.Progress,
                ManaFlowing = world.Tribes.IsManaFlowing(tribe),
                Held = held,
                Hovered = hovered,
            };
        }
    }
}
