using Populous.Core.Spatial;
using Populous.Presentation.Guard;
using Populous.Presentation.Selection;
using Populous.UI.Hud.Ports;
using UnityEngine;

namespace Populous.App.Viewer
{
    /// <summary>The guard post markers' popup anchors over the markers, their view and this frame's camera.</summary>
    public sealed class GuardPostAnchorPort : IGuardPostAnchorPort
    {
        private GuardPostMarkers _markers;
        private GuardPostView _view;
        private ScreenProjector _projector;
        private IGroundDepth _ground;

        /// <summary>The markers, their view (null until drawn) and the camera's projection of this frame.</summary>
        public void Use(GuardPostMarkers markers, GuardPostView view, in ScreenProjector projector, IGroundDepth ground = null)
        {
            _markers = markers;
            _view = view;
            _projector = projector;
            _ground = ground;
        }

        /// <inheritdoc/>
        public bool Has(CellCoord cell) => _markers != null && _markers.Has(cell);

        /// <inheritdoc/>
        public bool TryAnchor(CellCoord cell, out Vector2 screen, out bool hidden)
        {
            screen = default;
            hidden = false;
            if (!Has(cell) || _view == null || !_view.TryGetAnchor(cell, out Vector3 world) || !_projector.TryProject(world, out screen, out float depth))
            {
                return false;
            }

            hidden = Matches.ThingAnchorPort.Covered(_ground, screen, depth);
            return true;
        }
    }
}
