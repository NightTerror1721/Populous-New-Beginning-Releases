using System;
using System.Collections.Generic;
using Populous.Core.Spatial;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Where a tribe's start troops stand round its shaman: square rings of cells round her cell, a ring only once the one
    /// inside is full. In each ring the 4 corners first, as opposite pairs (−,− then +,+, then +,− then −,+), then the
    /// horizontal sides (the cells left and right of her) and then the vertical ones (above and below), or the other way round,
    /// drawn once per ring. Along the sides from the middle out to the corners, the two opposite sides in turn. The people go
    /// in <see cref="KindOrder"/>: braves, warriors, fire warriors, preachers, spies (anything else after them).
    /// </summary>
    public static class StartFormation
    {
        /// <summary>Rings tried at most (a start on a tiny island keeps its people on the land there is).</summary>
        public const int MaxRings = 12;

        /// <summary>The order the kinds of people take the cells in.</summary>
        public static readonly IReadOnlyList<string> KindOrder = new[] { "brave", "warrior", "firewarrior", "preacher", "spy" };

        /// <summary>Where <paramref name="kind"/> goes in <see cref="KindOrder"/>; anything else after the spies.</summary>
        public static int Rank(string kind)
        {
            for (int i = 0; i < KindOrder.Count; i++)
            {
                if (string.Equals(KindOrder[i], kind, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return KindOrder.Count;
        }

        /// <summary>
        /// The first <paramref name="count"/> cells of the formation round <paramref name="start"/> on a <paramref name="side"/>²
        /// torus, in placement order, skipping those <paramref name="usable"/> refuses (water). One draw per ring from
        /// <paramref name="random"/> (horizontal or vertical sides first). Fewer when the rings run out; never the start itself.
        /// </summary>
        public static List<CellCoord> Cells(CellCoord start, int side, int count, StageRandom random, Func<CellCoord, bool> usable)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var cells = new List<CellCoord>(Math.Max(count, 0));
            for (int r = 1; r <= MaxRings && cells.Count < count; r++)
            {
                bool horizontalFirst = random.NextInt(2) == 0;
                Take(start, side, -r, -r, count, usable, cells);
                Take(start, side, r, r, count, usable, cells);
                Take(start, side, r, -r, count, usable, cells);
                Take(start, side, -r, r, count, usable, cells);
                Sides(start, side, r, horizontalFirst, count, usable, cells);
                Sides(start, side, r, !horizontalFirst, count, usable, cells);
            }

            return cells;
        }

        /// <summary>Puts <paramref name="kinds"/> in formation order (stable: same kinds keep their order).</summary>
        public static string[] Ordered(IReadOnlyList<string> kinds)
        {
            var order = new string[kinds.Count];
            int at = 0;
            for (int rank = 0; rank <= KindOrder.Count; rank++)
            {
                for (int i = 0; i < kinds.Count; i++)
                {
                    if (Rank(kinds[i]) == rank)
                    {
                        order[at++] = kinds[i];
                    }
                }
            }

            return order;
        }

        // A ring's horizontal sides (x = ±r) or vertical ones (z = ±r), corners left out: offset 0, then ∓1, ±1… up to r − 1,
        // each offset on the negative side first.
        private static void Sides(CellCoord start, int side, int r, bool horizontal, int count, Func<CellCoord, bool> usable, List<CellCoord> cells)
        {
            for (int k = 0; k < r; k++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (k == 0 && sign > 0)
                    {
                        break;
                    }

                    int along = k * sign;
                    if (horizontal)
                    {
                        Take(start, side, -r, along, count, usable, cells);
                        Take(start, side, r, along, count, usable, cells);
                    }
                    else
                    {
                        Take(start, side, along, -r, count, usable, cells);
                        Take(start, side, along, r, count, usable, cells);
                    }
                }
            }
        }

        private static void Take(CellCoord start, int side, int dx, int dz, int count, Func<CellCoord, bool> usable, List<CellCoord> cells)
        {
            if (cells.Count >= count)
            {
                return;
            }

            var cell = new CellCoord(TorusMath.Wrap(start.X + dx, side), TorusMath.Wrap(start.Z + dz, side));
            if (usable == null || usable(cell))
            {
                cells.Add(cell);
            }
        }
    }
}
