using System;
using Populous.Core.Spatial;
using Populous.Simulation.Armageddon;
using Populous.Simulation.Events;

namespace Populous.App.Matches
{
    /// <summary>
    /// The camera goes to Armageddon's arena when the mode starts. The spectator's camera is the same one, so a watched match
    /// looks at the arena too.
    /// </summary>
    public sealed class ArmageddonCamera : ISimEventListener
    {
        private readonly PlanetCameraPort _camera;
        private readonly MapMetrics _metrics;

        /// <summary>Moves <paramref name="camera"/> on a map of <paramref name="metrics"/>.</summary>
        public ArmageddonCamera(PlanetCameraPort camera, MapMetrics metrics)
        {
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
            _metrics = metrics;
        }

        /// <inheritdoc />
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            for (int i = 0; i < events.Length; i++)
            {
                if (events[i].Kind == ArmageddonEvents.Started)
                {
                    int cell = (int)events[i].A;
                    _camera.JumpTo(new CellCoord(cell & _metrics.CellMask, cell >> _metrics.CellShift));
                }
            }
        }
    }
}
