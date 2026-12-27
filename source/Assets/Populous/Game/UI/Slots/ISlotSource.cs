using System;
using Populous.UI.Hud;

namespace Populous.UI.Slots
{
    /// <summary>
    /// Fills the slots of one page kind from the world (plan F13.3): spells, buildings, followers, and any a mod adds. Fill is
    /// called only when <see cref="Stamp"/> (or the pointer) moved, and allocates nothing.
    /// </summary>
    public interface ISlotSource
    {
        /// <summary>The kind named by <c>hud.json</c> pages.</summary>
        string Kind { get; }

        /// <summary>The data whose change rebuilds the slots.</summary>
        HudDataKind Stamp { get; }

        /// <summary>Slots now (items shown, empty slots excluded).</summary>
        int Capacity(HudContext context);

        /// <summary>Writes the slots; the pointer picks frames and pressed looks.</summary>
        void Fill(HudContext context, SlotPointer pointer, Span<SlotModel> slots);

        /// <summary>A press on the slot <paramref name="key"/>.</summary>
        void Press(HudContext context, int key, SlotAction action, ISlotActions actions);

        /// <summary>The 9-slice prefix of <paramref name="slot"/>'s frame in the theme atlas (<see cref="Theme.HudPieces"/>), or null.</summary>
        string FramePrefix(in SlotModel slot);
    }
}
