using UnityEngine;

namespace Populous.UI.Tooltips
{
    /// <summary>Where a tooltip box goes.</summary>
    public enum TooltipPlacement : byte
    {
        /// <summary>The original's panel box: right of and below where the pointer entered the widget, kept on
        /// screen.</summary>
        Panel = 0,

        /// <summary>A thing in the world (the 1.5): centred under the pointer, following it.</summary>
        World = 1,
    }
}
