using System;
using Populous.Input.Controls;
using Populous.Presentation.Cameras;
using UnityEngine;
using DevicePointer = UnityEngine.InputSystem.Pointer;

namespace Populous.Input.Cameras
{
    /// <summary>Fills the World View's <see cref="GlobeInputSnapshot"/> from the <c>Globe</c> map (plan F13.5). No allocation.</summary>
    public sealed class GlobeInputReader : IGlobeInputSource
    {
        private readonly ControlsHost _host;

        /// <summary>Reads through <paramref name="host"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="host"/> is null.</exception>
        public GlobeInputReader(ControlsHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <inheritdoc/>
        public GlobeInputSnapshot Read()
        {
            if (_host.IsDisposed)
            {
                return default;
            }

            PopulousControls.GlobeActions globe = _host.Controls.Globe;
            DevicePointer device = DevicePointer.current;
            return new GlobeInputSnapshot
            {
                Leave = globe.Leave.WasPressedThisFrame(),
                Spin = globe.Spin.ReadValue<Vector2>(),
                HasPointer = device != null,
                Pointer = globe.Point.activeControl != null || device == null ? globe.Point.ReadValue<Vector2>() : device.position.ReadValue(), // pass-through: (0, 0) until the mouse moves
                GrabPressed = globe.Grab.WasPressedThisFrame(),
                GrabHeld = globe.Grab.IsPressed(),
                Wheel = globe.Zoom.ReadValue<float>(),
                PickPressed = globe.Pick.WasPressedThisFrame(),
            };
        }
    }
}
