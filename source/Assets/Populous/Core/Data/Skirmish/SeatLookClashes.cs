using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Looks;

namespace Populous.Data.Skirmish
{
    /// <summary>
    /// Keeps the open seats of a skirmish draft on different colours and shamans: going seat by seat, one whose colour (or
    /// shaman) an earlier open seat already shows takes the first free one in order (the palette's colours; designs
    /// 1.<see cref="TribeLook.ShamanDesigns"/>). A seat with no override shows its tribe's default look.
    /// </summary>
    public static class SeatLookClashes
    {
        /// <summary>
        /// Moves clashing seats of <paramref name="draft"/> to free looks; <paramref name="colourIds"/> in palette order. The seats in
        /// <paramref name="keep"/> (those open before an edit) go first, so a seat just added or opened is the one that moves.
        /// </summary>
        public static void Resolve(SkirmishDraft draft, MatchTribeLooks defaults, IReadOnlyList<string> colourIds,
            ICollection<int> keep = null)
        {
            if (draft == null)
            {
                throw new ArgumentNullException(nameof(draft));
            }

            if (defaults == null)
            {
                throw new ArgumentNullException(nameof(defaults));
            }

            if (colourIds == null)
            {
                throw new ArgumentNullException(nameof(colourIds));
            }

            var colours = new HashSet<string>(StringComparer.Ordinal);
            var designs = new HashSet<int>();
            for (int pass = 0; pass < 2; pass++)
            {
                for (int seat = 1; seat <= draft.Sites; seat++)
                {
                    bool kept = keep != null && keep.Contains(seat);
                    if (kept == (pass == 1))
                    {
                        continue;
                    }

                    Settle(draft.Seat(seat), defaults.Get(TribeId.FromIndex(seat - 1)), colourIds, colours, designs);
                }
            }
        }

        private static void Settle(SkirmishSeat.Builder s, TribeLook basic, IReadOnlyList<string> colourIds, HashSet<string> colours,
            HashSet<int> designs)
        {
            if (s.Control == SeatControl.Closed)
            {
                return;
            }

            TribeLookOverride look = s.Look;
            string colour = look?.ColourId ?? basic.ColourId;
            int design = look?.ShamanDesign ?? basic.ShamanDesign;
            string newColour = look?.ColourId;
            int? newDesign = look?.ShamanDesign;
            if (colours.Contains(colour))
            {
                string free = FirstFreeColour(colourIds, colours);
                if (free != null)
                {
                    colour = free;
                    newColour = free;
                }
            }

            if (designs.Contains(design))
            {
                int free = FirstFreeDesign(designs);
                if (free > 0)
                {
                    design = free;
                    newDesign = free;
                }
            }

            colours.Add(colour);
            designs.Add(design);
            if (newColour != look?.ColourId || newDesign != look?.ShamanDesign)
            {
                var changed = new TribeLookOverride(newColour, newDesign, look?.BuildingStyle);
                s.Look = changed.IsEmpty ? null : changed;
            }
        }

        private static string FirstFreeColour(IReadOnlyList<string> colourIds, HashSet<string> used)
        {
            for (int i = 0; i < colourIds.Count; i++)
            {
                if (!used.Contains(colourIds[i]))
                {
                    return colourIds[i];
                }
            }

            return null;
        }

        private static int FirstFreeDesign(HashSet<int> used)
        {
            for (int d = 1; d <= TribeLook.ShamanDesigns; d++)
            {
                if (!used.Contains(d))
                {
                    return d;
                }
            }

            return 0;
        }
    }
}
