using Populous.Core.Spatial;
using UnityEngine;

namespace Populous.UI.Hud.Ports
{
    /// <summary>
    /// The local player's guard post markers for their info popups (the original kind 10): which cells have one and where its
    /// popup hangs on screen (the post model's middle). The composition root implements it over the markers and their view.
    /// </summary>
    public interface IGuardPostAnchorPort
    {
        /// <summary>True when a marker stands on <paramref name="cell"/>.</summary>
        bool Has(CellCoord cell);

        /// <summary>
        /// The anchor of the marker on <paramref name="cell"/> in screen pixels (y up); false when it is not drawn.
        /// <paramref name="hidden"/>: the anchor is behind the drawn ground (beyond the horizon), so its popup must not show.
        /// </summary>
        bool TryAnchor(CellCoord cell, out Vector2 screen, out bool hidden);
    }
}
