using System;
using Populous.Core.Spatial;
using Populous.Presentation.Cameras;
using Populous.UI.Messages;
using UnityEngine;

namespace Populous.App.Matches
{
    /// <summary>
    /// The messages' camera (plan F13.11.5) over the <see cref="PlanetCamera"/> and the World View: on the map a zoom-to glide;
    /// with the globe up, <see cref="WorldViewMode.LeaveTo(Vector2, int)"/> (turn, dive, land with the heading). While the globe
    /// is entering or leaving a request is dropped, as the original ignores clicks then.
    /// </summary>
    public sealed class MatchCameraGoTo : ICameraGoTo
    {
        private readonly PlanetCamera _planet;
        private readonly Func<WorldViewMode> _globe;

        /// <summary>A port over <paramref name="planet"/> and the World View <paramref name="globe"/> gives (made lazily, may be null).</summary>
        public MatchCameraGoTo(PlanetCamera planet, Func<WorldViewMode> globe)
        {
            _planet = planet;
            _globe = globe;
        }

        private WorldViewMode Globe => _globe?.Invoke();

        /// <inheritdoc/>
        public bool InGlobe
        {
            get
            {
                WorldViewMode g = Globe;
                return g != null && g.Active;
            }
        }

        /// <inheritdoc/>
        public WorldCoord Focus
        {
            get
            {
                if (_planet == null)
                {
                    return default;
                }

                PlanetCameraState s = _planet.State;
                return WorldCoord.FromUnits(s.FocusX, s.FocusZ);
            }
        }

        /// <inheritdoc/>
        public int Heading => _planet != null ? _planet.State.Heading & 2047 : 0;

        /// <inheritdoc/>
        public bool Ready
        {
            get
            {
                WorldViewMode g = Globe;
                return g == null || !g.Active || g.Phase == Populous.Presentation.WorldView.WorldViewPhase.Globe;
            }
        }

        /// <inheritdoc/>
        public bool Panning => _planet != null && _planet.Panning;

        /// <inheritdoc/>
        public void GoTo(WorldCoord at, int heading)
        {
            WorldViewMode g = Globe;
            if (g != null && g.Active)
            {
                var cell = new Vector2(at.UnitsX / (float)MapMetrics.UnitsPerCell, at.UnitsZ / (float)MapMetrics.UnitsPerCell);
                g.LeaveTo(cell, heading); // callers wait for Ready, so the globe is up here
                return;
            }

            _planet?.PanTo(at, heading >= 0 ? heading & 2047 : -1);
        }
    }
}
