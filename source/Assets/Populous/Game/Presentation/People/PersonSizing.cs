using UnityEngine;

namespace Populous.Presentation.People
{
    /// <summary>
    /// How people keep their size on screen (plan F5.6). The original and the 1.5 draw a person at its stored pixel size
    /// wherever it stands in the normal view; a billboard of a fixed world size would grow near the camera and shrink far away
    /// instead.
    /// </summary>
    public enum PersonSizing
    {
        /// <summary>
        /// As the original: the same size on screen at every depth, the size a person has at the view's focus (where a
        /// 96-pixel cell is <see cref="UnitAppearanceCatalog.CellWorldHeight"/> tall). Zooming still scales people with
        /// the ground at the focus.
        /// </summary>
        Original = 0,

        /// <summary>A fixed world size, like the terrain and the models: smaller with distance.</summary>
        World = 1,
    }
}
