using System;
using System.Collections.Generic;
using Populous.Data.Definitions;

namespace Populous.UI.Spells
{
    /// <summary>
    /// Which spell sits in which button of the spell panel: every enabled spell in index order, then sorted by its run-time
    /// mana cost, ascending and stable (a bubble sort in the original), so the cheapest is button 0. The definition's
    /// <c>Slot</c> (the original's +10 "GUI button" field) is not used: the panel code never reads it. No allocation.
    /// </summary>
    public static class SpellBarOrder
    {
        /// <summary>Writes the spell indices of the buttons into <paramref name="into"/>; returns how many.</summary>
        public static int Fill(IReadOnlyList<SpellDefinition> spells, int[] into)
        {
            if (spells == null || into == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < spells.Count && count < into.Length; i++)
            {
                if (spells[i].Enabled)
                {
                    into[count++] = i;
                }
            }

            // Insertion sort: stable like the original's bubble sort, and no allocation (a comparer would box).
            for (int i = 1; i < count; i++)
            {
                int spell = into[i];
                int cost = spells[spell].ManaCost;
                int j = i - 1;
                while (j >= 0 && spells[into[j]].ManaCost > cost)
                {
                    into[j + 1] = into[j];
                    j--;
                }

                into[j + 1] = spell;
            }

            return count;
        }

        /// <summary>The button of <paramref name="spell"/> in <paramref name="order"/>, or −1.</summary>
        public static int ButtonOf(ReadOnlySpan<int> order, int spell)
        {
            for (int i = 0; i < order.Length; i++)
            {
                if (order[i] == spell)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
