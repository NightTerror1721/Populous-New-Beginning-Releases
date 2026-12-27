using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>Shape of the area a selector looks in.</summary>
    public enum SelectorShape : byte
    {
        /// <summary>The centre's cell.</summary>
        Cell = 0,

        /// <summary>(2·size + 1)² cells around the centre's cell.</summary>
        Square = 1,

        /// <summary>Within <c>size</c> world units of the centre.</summary>
        Disc = 2,

        /// <summary>The cells crossed from the origin to the centre, <c>size</c> cells to each side.</summary>
        Line = 3,

        /// <summary>The cells at a ring distance of exactly <c>size</c> cells (square rings, as the original's ring walker).</summary>
        Ring = 4,

        /// <summary>
        /// The cells of the original's search rings 0 … <c>size</c> (data/MWSEARCH.DAT): ring r holds the cells whose
        /// whole-cell distance ⌊√(dx² + dz²)⌋ is r, so the area is dx² + dz² &lt; (size + 1)².
        /// </summary>
        Round = 5,

        /// <summary>
        /// The centre's cell and the first <c>size</c> cells of the original's spiral walk round it. The insect plague's sting:
        /// size 7 = the own cell and ring-1 cells 0 … 6, so (x − 1, z) is never stung.
        /// </summary>
        Spiral = 6,

        /// <summary>
        /// 2·<c>size</c> × 2·<c>size</c> cells from the centre's cell − <c>size</c> to + <c>size</c> − 1 on each axis, in scan
        /// order (z rows, then x; a cell's things in index order) instead of by distance: the earthquake's 16 × 16 (cx − 8 … cx
        /// + 7), the volcano's 6 × 6.
        /// </summary>
        Block = 7,
    }
}
