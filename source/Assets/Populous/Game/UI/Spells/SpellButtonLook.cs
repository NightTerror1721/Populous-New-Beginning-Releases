using System;
using Populous.Core.Identity;
using Populous.Simulation;

namespace Populous.UI.Spells
{
    /// <summary>
    /// What one spell button shows (research SpellPanel-states §0–§2): its state, whether it is on, the frame, the icon, the
    /// "?", the pips, the charge bar, the sparkle, the tooltip and the range ring.
    /// <see cref="Of(in SpellButtonFacts, Span{SpellPipKind})"/> is pure logic; no allocation.
    /// </summary>
    public struct SpellButtonLook
    {
        /// <summary>The spell index.</summary>
        public int Spell;

        /// <summary>The original's state.</summary>
        public SpellButtonState State;

        /// <summary>The widget is on (+8): it takes clicks and is drawn opaque (states 1 and 3); else its frame is translucent.</summary>
        public bool Enabled;

        /// <summary>The 9-slice frame.</summary>
        public SpellFrameKind Frame;

        /// <summary>The icon (<see cref="SpellIconKind.None"/> for the empty slot).</summary>
        public SpellIconKind Icon;

        /// <summary>The "?" (hfx 1056) over the not-available icon: a discoverable spell (state 4).</summary>
        public bool Question;

        /// <summary>Pips written (the spell's most charges, at most <see cref="SpellBarLayout.MaxPips"/>; none in states 0 and 4).</summary>
        public int Pips;

        /// <summary>The charge bar shows: owned, charging on, not held, the tribe charges its spells (even at full charges).</summary>
        public bool Bar;

        /// <summary>The mana cost (the bar's whole).</summary>
        public int Cost;

        /// <summary>Mana toward the next charge.</summary>
        public int Progress;

        /// <summary>The bar may sparkle: fewer charges (normal and bonus) than the most and mana flowing to the tribe.</summary>
        public bool CanSparkle;

        /// <summary>The tooltip: none (state 0), the spell's own (states 1, 3) or 834 "not available yet" (state 4).</summary>
        public SpellTooltip Tooltip;

        /// <summary>Hovering shows the range ring (in the original: content and not "?").</summary>
        public bool ShowsRing;

        /// <summary>The state of a spell: charges → 3; owned → 1; discoverable → 4; else 0.</summary>
        public static SpellButtonState StateOf(in SpellButtonFacts facts)
        {
            if (facts.Charges + facts.BonusCharges > 0 || facts.Infinite)
            {
                return SpellButtonState.Charged;
            }

            if (facts.Owned)
            {
                return SpellButtonState.Owned;
            }

            return facts.Discoverable ? SpellButtonState.Discoverable : SpellButtonState.None;
        }

        /// <summary>The look of a button from <paramref name="facts"/>; the pips go to <paramref name="pips"/>.</summary>
        public static SpellButtonLook Of(in SpellButtonFacts facts, Span<SpellPipKind> pips)
        {
            SpellButtonState state = StateOf(facts);
            bool enabled = state == SpellButtonState.Owned || state == SpellButtonState.Charged;
            bool held = enabled && facts.Held; // an off widget takes no press
            var look = new SpellButtonLook
            {
                Spell = facts.Spell,
                State = state,
                Enabled = enabled,
                Cost = facts.Cost,
                Progress = facts.Progress,
                Icon = SpellIconKind.None,
            };

            // the "not available yet" table for a shown spell whose mask bit is clear, except the "?".
            bool unavailableTable = !facts.Owned && state == SpellButtonState.Charged;
            look.Frame = unavailableTable
                ? held ? SpellFrameKind.UnavailablePressed : facts.Hovered ? SpellFrameKind.UnavailableHover : SpellFrameKind.Unavailable
                : held ? SpellFrameKind.Pressed : facts.Hovered ? SpellFrameKind.Hover : SpellFrameKind.Normal;

            if (state == SpellButtonState.None)
            {
                return look; // the empty slot: the translucent frame only
            }

            look.Tooltip = state == SpellButtonState.Discoverable ? SpellTooltip.NotAvailable : SpellTooltip.Spell;
            if (state == SpellButtonState.Discoverable)
            {
                // The 1.5: the spell's not-available icon, the "?" over it, both opaque; no pips, no bar, no ring.
                look.Icon = SpellIconKind.Unavailable;
                look.Question = true;
                return look;
            }

            look.ShowsRing = true;
            int charges = facts.Charges + facts.BonusCharges;
            look.Icon = held ? SpellIconKind.Clicked
                : facts.Paused && charges == 0 ? SpellIconKind.Unavailable
                : SpellIconKind.Available;

            int most = Math.Max(0, Math.Min(Math.Min(facts.MaxCharges, SpellBarLayout.MaxPips), pips.Length));
            for (int k = 0; k < most; k++)
            {
                pips[k] = k < charges
                    ? k < facts.BonusCharges ? SpellPipKind.Bonus : SpellPipKind.Charge
                    : unavailableTable
                        ? held ? SpellPipKind.UnavailablePressed : SpellPipKind.Unavailable
                        : held ? SpellPipKind.EmptyPressed : SpellPipKind.Empty;
            }

            look.Pips = most;
            look.Bar = facts.Owned && !facts.Paused && !held && facts.MaxCharges > 0;
            look.CanSparkle = look.Bar && charges < facts.MaxCharges && facts.ManaFlowing;
            return look;
        }

        /// <summary>
        /// The look of <paramref name="spell"/>'s button for <paramref name="tribe"/>, a mouse button <paramref name="held"/> on it
        /// and the pointer <paramref name="hovered"/> on it, read from the world; the pips go to <paramref name="pips"/>.
        /// </summary>
        public static SpellButtonLook Of(IWorldView world, TribeId tribe, int spell, bool held, bool hovered, Span<SpellPipKind> pips) =>
            Of(SpellButtonFacts.Read(world, tribe, spell, held, hovered), pips);
    }
}
