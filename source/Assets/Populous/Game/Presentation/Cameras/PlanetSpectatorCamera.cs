using System;
using Populous.Core.Spatial;

namespace Populous.Presentation.Cameras
{
    /// <summary>The planet camera seen by the spectator's camera rig.</summary>
    public sealed class PlanetSpectatorCamera : ISpectatorCamera
    {
        private readonly PlanetCamera _camera;

        /// <summary>The rig's view of <paramref name="camera"/>.</summary>
        public PlanetSpectatorCamera(PlanetCamera camera)
        {
            _camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
        }

        /// <inheritdoc/>
        public WorldCoord Focus
        {
            get
            {
                PlanetCameraState state = _camera.State;
                return WorldCoord.FromUnits(state.FocusX, state.FocusZ);
            }
        }

        /// <inheritdoc/>
        public bool Panning => _camera.Panning;

        /// <inheritdoc/>
        public int Moves => _camera.Moves;

        /// <inheritdoc/>
        public bool TakeInput() => _camera.TakeInput();

        /// <inheritdoc/>
        public void PanTo(WorldCoord point, int speedPermille) => _camera.PanTo(point, -1, speedPermille);

        /// <inheritdoc/>
        public int Heading => _camera.Heading;

        /// <inheritdoc/>
        public int Zoom => _camera.Zoom;

        /// <inheritdoc/>
        public int MaxZoom => PlanetCameraController.MaxZoom;

        /// <inheritdoc/>
        public void SetLook(int heading, int zoom, float headingFraction) => _camera.SetLook(heading, zoom, headingFraction);

        /// <inheritdoc/>
        public void SetFocus(WorldCoord point) => _camera.SetFocus(point);
    }
}
