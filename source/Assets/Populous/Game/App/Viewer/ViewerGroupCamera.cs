using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Input.Players;
using Populous.Presentation.Cameras;
using Populous.Presentation.Selection;
using Populous.Simulation;

namespace Populous.App.Viewer
{
    /// <summary>The viewer's camera for command groups (plan F6.6): the planet camera jumps to the group's first member (Q7).</summary>
    internal sealed class ViewerGroupCamera : IGroupCamera
    {
        private readonly PlanetCamera _camera;

        public ViewerGroupCamera(PlanetCamera camera)
        {
            _camera = camera;
        }

        /// <summary>The match on screen (null: no groups).</summary>
        public IWorldView World { get; set; }

        /// <summary>The local player's tribe.</summary>
        public TribeId Tribe { get; set; }

        public bool FocusOnGroup(int group)
        {
            if (_camera == null || !GroupFocus.TryFind(World, Tribe, group, out WorldCoord point))
            {
                return false;
            }

            _camera.PanTo(point); // The zoom-to pan
            return true;
        }
    }
}
