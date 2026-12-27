using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>A message kind's behaviour.</summary>
    [Flags]
    public enum MessageFlags : uint
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>Shift + right click deletes it; the full stack evicts it first (1).</summary>
        Deletable = 0x1,

        /// <summary>It carries a text (0x10; set when made with one).</summary>
        HasText = 0x10,

        /// <summary>It carries a place: corner marker 177 (0x20; set when made with one).</summary>
        HasLocation = 0x20,

        /// <summary>A right click zooms to its place (0x40).</summary>
        RightZooms = 0x40,

        /// <summary>A script may set its lifetime (0x80).</summary>
        LifetimeSettable = 0x80,

        /// <summary>Zooming keeps it, marked zoomed: a right click returns, leaving the place deletes it (0x100).</summary>
        ZoomKeeps = 0x100,

        /// <summary>Closing its box deletes it (0x200).</summary>
        DeleteOnClose = 0x200,

        /// <summary>Closing its box zooms to its place (0x400).</summary>
        ZoomOnClose = 0x400,

        /// <summary>Deleted after a zoom (0x800).</summary>
        DeleteAfterZoom = 0x800,

        /// <summary>A right click also opens its text (0x1000).</summary>
        RightOpensText = 0x1000,

        /// <summary>A left click zooms (0x2000).</summary>
        LeftZooms = 0x2000,

        /// <summary>Shift + right click opens its text (0x4000).</summary>
        ShiftRightOpensText = 0x4000,

        /// <summary>Deleted by Shift (0x8000).</summary>
        DeletedByShift = 0x8000,

        /// <summary>Its box opens when made (0x20000).</summary>
        OpenOnCreation = 0x20000,

        /// <summary>Its box has Save and Exit (the end of a level, 0x100000).</summary>
        SaveExitBox = 0x100000,
    }
}
