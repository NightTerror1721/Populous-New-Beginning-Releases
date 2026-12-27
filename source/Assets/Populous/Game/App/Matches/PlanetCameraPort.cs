using Populous.Core.Spatial;
using Populous.Presentation.Cameras;
using Populous.UI.Hud.Ports;

namespace Populous.App.Matches
{
    /// <summary>
    /// The HUD's camera port over the <see cref="PlanetCamera"/> (plan F13.5): the focus cell is the scanner's centre, the heading
    /// its turn; a jump keeps heading and zoom (<see cref="PlanetCamera.FocusOn"/>).
    /// </summary>
    public sealed class PlanetCameraPort : ICameraPort
    {
        private readonly PlanetCamera _camera;
        private readonly int _cellMask;

        /// <summary>A port over <paramref name="camera"/> on a map of <paramref name="metrics"/>.</summary>
        public PlanetCameraPort(PlanetCamera camera, in MapMetrics metrics)
        {
            _camera = camera;
            _cellMask = metrics.CellMask;
        }

        /// <inheritdoc/>
        public CellCoord Centre
        {
            get
            {
                if (Override?.Invoke() is UnityEngine.Vector3 o)
                {
                    return new CellCoord((int)o.x & _cellMask, (int)o.y & _cellMask);
                }

                if (_camera == null)
                {
                    return default;
                }

                PlanetCameraState s = _camera.State;
                return new CellCoord((s.FocusX >> MapMetrics.UnitsPerCellShift) & _cellMask, (s.FocusZ >> MapMetrics.UnitsPerCellShift) & _cellMask);
            }
        }

        /// <inheritdoc/>
        public int Angle => Override?.Invoke() is UnityEngine.Vector3 o ? (int)o.z & 2047 : _camera != null ? _camera.State.Heading & 2047 : 0;

        /// <summary>
        /// While it returns a value the scanner follows it instead of the camera: x, y the centre cell, z the heading (the World
        /// View's globe centre, turning north up).
        /// </summary>
        public System.Func<UnityEngine.Vector3?> Override { get; set; }

        /// <summary>When it returns true a jump is ignored (the World View owns the camera).</summary>
        public System.Func<bool> Blocked { get; set; }

        /// <inheritdoc/>
        public void JumpTo(CellCoord cell)
        {
            if (_camera != null && (Blocked == null || !Blocked()))
            {
                _camera.FocusOn(WorldCoord.FromUnits((cell.X << MapMetrics.UnitsPerCellShift) + (MapMetrics.UnitsPerCell / 2),
                    (cell.Z << MapMetrics.UnitsPerCellShift) + (MapMetrics.UnitsPerCell / 2)));
            }
        }
    }
}
