using Populous.UI.Hud.Rendering;
using Populous.UI.Text;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>Text roles of the original front end.</summary>
    public enum MenuTextRole : byte
    {
        /// <summary>Plain: values, small texts. In the ink's gold (the original's <c>ft</c> is a dark olive that does not read small).</summary>
        Plain = 0,

        /// <summary>Normal item (<c>lo</c>).</summary>
        Normal = 1,

        /// <summary>Hovered or focused item (<c>hi</c>).</summary>
        Highlight = 2,

        /// <summary>Title (<c>ti</c>).</summary>
        Title = 3,

        /// <summary>The message slab's texts and button labels: the HUD font in white.</summary>
        Ink = 4,

        /// <summary>An item that cannot be used now (<c>ft</c>).</summary>
        Disabled = 5,
    }
}
