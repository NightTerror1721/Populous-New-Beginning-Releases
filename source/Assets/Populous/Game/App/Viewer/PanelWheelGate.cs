using System;
using Populous.Presentation.Cameras;
using UnityEngine;

namespace Populous.App.Viewer
{
    /// <summary>
    /// The camera's input with the wheel dropped while the pointer is over a scrolling panel (the AI inspector): there the
    /// wheel scrolls the panel, not the zoom.
    /// </summary>
    internal sealed class PanelWheelGate : IPlanetCameraInputSource
    {
        private readonly IPlanetCameraInputSource _inner;
        private readonly Func<Vector2, bool> _overPanel;

        public PanelWheelGate(IPlanetCameraInputSource inner, Func<Vector2, bool> overPanel)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _overPanel = overPanel ?? throw new ArgumentNullException(nameof(overPanel));
        }

        public bool TryRead(out PlanetCameraInputSnapshot input)
        {
            if (!_inner.TryRead(out input))
            {
                return false;
            }

            if (input.Wheel != 0f && input.HasPointer && _overPanel(input.Pointer))
            {
                input.Wheel = 0f;
            }

            return true;
        }
    }
}
