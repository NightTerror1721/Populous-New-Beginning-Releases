using System;
using System.Collections.Generic;

namespace Populous.UI.Slots
{
    /// <summary>
    /// Which items sit in which slot of a page (pure): the page's default slots from <c>hud.json</c> first (fixed positions,
    /// gaps kept, several ids in one entry = a shared slot), then every candidate with no entry in the first free slot in
    /// candidate order, then in new slots after the last (the next page when the page is full). An id listed twice keeps its
    /// first slot (a warning); ids the content lacks are skipped and leave their slot free. Built once per match / definitions;
    /// the lookups allocate nothing.
    /// </summary>
    public sealed class SlotArrangement
    {
        private readonly List<int> _members = new List<int>();
        private readonly List<int> _start = new List<int>();
        private readonly List<string> _warnings = new List<string>();
        private int[] _slotOf = Array.Empty<int>();

        /// <summary>Slots, gaps included, up to the last used one.</summary>
        public int SlotCount => _start.Count == 0 ? 0 : _start.Count - 1;

        /// <summary>Layout problems found by the last <see cref="Arrange"/> (ids listed twice).</summary>
        public IReadOnlyList<string> Warnings => _warnings;

        /// <summary>Items of slot <paramref name="slot"/> (0 = a gap).</summary>
        public int CountOf(int slot) => (uint)slot < (uint)SlotCount ? _start[slot + 1] - _start[slot] : 0;

        /// <summary>The <paramref name="index"/>-th item (candidate index) of slot <paramref name="slot"/>.</summary>
        public int Member(int slot, int index) => _members[_start[slot] + index];

        /// <summary>The slot of candidate <paramref name="candidate"/>, or −1.</summary>
        public int SlotOf(int candidate) => (uint)candidate < (uint)_slotOf.Length ? _slotOf[candidate] : -1;

        /// <summary>
        /// The item shown in shared slot <paramref name="slot"/>: the player's pick <paramref name="picked"/> while it is
        /// active, else the first active member, else the first the player can see ("?"), else the first; −1 for a gap.
        /// <paramref name="active"/> = active members (the badge shows only from 2), <paramref name="activeIndex"/> = the shown
        /// one among them.
        /// </summary>
        public int Show<T>(int slot, int picked, ref T level, out int active, out int activeIndex) where T : struct, ISlotMemberLevel
        {
            active = 0;
            activeIndex = 0;
            int members = CountOf(slot);
            if (members == 0)
            {
                return -1;
            }

            int firstActive = -1, firstSeen = -1, pickedAt = -1;
            for (int m = 0; m < members; m++)
            {
                int c = Member(slot, m);
                int l = level.LevelOf(c);
                if (l >= 2)
                {
                    if (c == picked)
                    {
                        pickedAt = active;
                    }

                    if (firstActive < 0)
                    {
                        firstActive = c;
                    }

                    active++;
                }
                else if (l == 1 && firstSeen < 0)
                {
                    firstSeen = c;
                }
            }

            if (pickedAt >= 0)
            {
                activeIndex = pickedAt;
                return picked;
            }

            return firstActive >= 0 ? firstActive : firstSeen >= 0 ? firstSeen : Member(slot, 0);
        }

        /// <summary>The active member after <paramref name="current"/> in slot <paramref name="slot"/> (wraps); −1 with fewer than 2 active.</summary>
        public int NextActive<T>(int slot, int current, ref T level) where T : struct, ISlotMemberLevel
        {
            int members = CountOf(slot);
            int first = -1, after = -1, active = 0;
            bool passed = false;
            for (int m = 0; m < members; m++)
            {
                int c = Member(slot, m);
                if (level.LevelOf(c) < 2)
                {
                    passed |= c == current;
                    continue;
                }

                active++;
                if (first < 0)
                {
                    first = c;
                }

                if (passed && after < 0)
                {
                    after = c;
                }

                passed |= c == current;
            }

            return active < 2 ? -1 : after >= 0 ? after : first;
        }

        /// <summary>
        /// Places <paramref name="candidates"/> (item ids in the source's own order; null entries are never placed) by
        /// <paramref name="layout"/> (the page's <c>slots</c>, may be empty).
        /// </summary>
        public void Arrange(IReadOnlyList<IReadOnlyList<string>> layout, IReadOnlyList<string> candidates)
        {
            int n = candidates?.Count ?? 0;
            _members.Clear();
            _start.Clear();
            _warnings.Clear();
            if (_slotOf.Length != n)
            {
                _slotOf = new int[n];
            }

            Array.Fill(_slotOf, -1);
            var slots = new List<List<int>>();
            int entries = layout?.Count ?? 0;
            for (int s = 0; s < entries; s++)
            {
                var here = new List<int>();
                IReadOnlyList<string> ids = layout[s];
                for (int k = 0; ids != null && k < ids.Count; k++)
                {
                    int c = IndexOf(candidates, ids[k]);
                    if (c < 0)
                    {
                        continue;
                    }

                    if (_slotOf[c] >= 0)
                    {
                        _warnings.Add("\"" + ids[k] + "\" listed in slots " + (_slotOf[c] + 1) + " and " + (s + 1) + ": kept in " + (_slotOf[c] + 1));
                        continue;
                    }

                    _slotOf[c] = s;
                    here.Add(c);
                }

                slots.Add(here);
            }

            int free = 0;
            for (int c = 0; c < n; c++)
            {
                if (_slotOf[c] >= 0 || candidates[c] == null)
                {
                    continue;
                }

                while (free < slots.Count && slots[free].Count > 0)
                {
                    free++;
                }

                if (free == slots.Count)
                {
                    slots.Add(new List<int>());
                }

                slots[free].Add(c);
                _slotOf[c] = free;
            }

            int last = slots.Count - 1;
            while (last >= 0 && slots[last].Count == 0)
            {
                last--;
            }

            _start.Add(0);
            for (int s = 0; s <= last; s++)
            {
                _members.AddRange(slots[s]);
                _start.Add(_members.Count);
            }

            if (last < 0)
            {
                _start.Clear();
            }
        }

        private static int IndexOf(IReadOnlyList<string> candidates, string id)
        {
            for (int i = 0; candidates != null && i < candidates.Count; i++)
            {
                if (string.Equals(candidates[i], id, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
