namespace Populous.Presentation.Buildings
{
    /// <summary>
    /// Which border piece a cell of a plan outline draws: from which of its four sides and four corners have a neighbour in the
    /// same outline, one of 16 pieces of the world's BL320 page and a quarter turn. Pieces are tiles <see cref="PlanBase"/> +
    /// piece (a plan or a valid preview), <see cref="InvalidBase"/> + piece (a failing cell), and <see cref="DoorTile"/> the
    /// door arrow. Rotation r turns the tile r quarter turns counter-clockwise (x east, z north; the tile's top edge is the +z
    /// side).
    /// </summary>
    public static class PlanOutlineTiles
    {
        /// <summary>First tile of the plan / preview pieces.</summary>
        public const int PlanBase = 0x30;

        /// <summary>First tile of the failing pieces.</summary>
        public const int InvalidBase = 0x40;

        /// <summary>The door arrow (tile 0xf2; it points to −z unturned).</summary>
        public const int DoorTile = 0xf2;

        /// <summary>
        /// The piece (0 … 15) and rotation of a cell whose neighbour toward −z, +z, +x, −x and diagonals are (true) or are not
        /// in the outline. The original's case table, unchanged.
        /// </summary>
        public static void Piece(bool south, bool north, bool east, bool west, bool southWest, bool southEast, bool northEast, bool northWest,
            out int piece, out int rotation)
        {
            // The original's open-side bits: 1 = −z, 4 = +z, 2 = +x, 8 = −x (a neighbour outside the outline).
            int open = Open(south, 1) | Open(east, 2) | Open(north, 4) | Open(west, 8);
            switch (open)
            {
                case 3: piece = 6; rotation = 3; return;
                case 5: piece = 2; rotation = 1; return;
                case 6: piece = 6; rotation = 0; return;
                case 7: piece = 3; rotation = 1; return;
                case 9: piece = 6; rotation = 2; return;
                case 10: piece = 2; rotation = 0; return;
                case 11: piece = 3; rotation = 0; return;
                case 12: piece = 6; rotation = 1; return;
                case 13: piece = 3; rotation = 3; return;
                case 14: piece = 3; rotation = 2; return;
                case 15: piece = 7; rotation = 0; return;
            }

            piece = 5;
            switch (open)
            {
                case 1: rotation = 2; return;
                case 2: rotation = 3; return;
                case 4: rotation = 0; return;
                case 8: rotation = 1; return;
            }

            // All four sides inside: the corners decide (inner corners), else the plain inside (piece 15).
            int corners = Open(southWest, 0x10) | Open(southEast, 0x20) | Open(northEast, 0x80) | Open(northWest, 0x40);
            switch (corners)
            {
                case 0x10: piece = 4; rotation = 2; return;
                case 0x20: piece = 4; rotation = 3; return;
                case 0x30: piece = 0; rotation = 2; return;
                case 0x40: piece = 4; rotation = 1; return;
                case 0x50: piece = 0; rotation = 1; return;
                case 0x80: piece = 4; rotation = 0; return;
                case 0xa0: piece = 0; rotation = 3; return;
                case 0xc0: piece = 0; rotation = 0; return;
                case 0xf0: piece = 1; rotation = 0; return;
                default: piece = 15; rotation = 0; return;
            }
        }

        // A call, not ?: inside the | chain: IL2CPP miscompiles a ?: after a computed operand (plan F18.1 P2).
        private static int Open(bool inside, int bit) => inside ? 0 : bit;
    }
}
