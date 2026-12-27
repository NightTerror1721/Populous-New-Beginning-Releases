using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// What one cell of a footprint is (plan F9, D1): legend names "body", "level", "clear", "entrance", "coast", "sea-level",
    /// "rear". <see cref="Level"/> and <see cref="SeaLevel"/> belong to the cell's first corner point (x, z), the others to the
    /// cell itself; that is how a footprint turns.
    /// </summary>
    [Flags]
    public enum FootprintCellFlags : byte
    {
        /// <summary>Not part of the footprint.</summary>
        None = 0,

        /// <summary>The building stands on it: not walkable, stamped with the building.</summary>
        Body = 1,

        /// <summary>Its corner point is levelled to the building's height.</summary>
        Level = 2,

        /// <summary>A margin cell: no other footprint may stand on it.</summary>
        Clear = 4,

        /// <summary>The door: the cell of the shape's entrance point, the side toward the default camera at heading 0 (south, −z).</summary>
        Entrance = 8,

        /// <summary>Must be land with water close by (the boathouse's water side).</summary>
        Coast = 16,

        /// <summary>Its corner point is levelled down to the sea (the boathouse's slipway).</summary>
        SeaLevel = 32,

        /// <summary>
        /// The original's mask bit 0x20, which sits on the side opposite the door (the research first took it for the door;
        /// Krampus's 1.5 capture shows the door toward the camera). Kept as data; no rule reads it [P: its use].
        /// </summary>
        Rear = 64,

        /// <summary>
        /// The boathouse's is the middle of its sea side.
        /// </summary>
        Launch = 128,
    }
}
