using Populous.Core.Spatial;

namespace Populous.UI.Hud.Ports
{
    /// <summary>
    /// "On screen" for the commandee toggle: the composition root answers from the camera's visible cells, refreshed once a
    /// frame.
    /// </summary>
    public interface IScreenFilter
    {
        /// <summary>True when <paramref name="cell"/> is inside the 3D view this frame.</summary>
        bool IsOnScreen(CellCoord cell);

        /// <summary>Grows each frame the visible area changed (camera moved, turned or zoomed).</summary>
        int Version { get; }
    }
}
