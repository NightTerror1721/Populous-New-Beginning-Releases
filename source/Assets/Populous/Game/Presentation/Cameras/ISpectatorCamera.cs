using Populous.Core.Spatial;

namespace Populous.Presentation.Cameras
{
    /// <summary>What the spectator's camera rig needs of the camera (plan F19.7 PR B); <see cref="PlanetSpectatorCamera"/> over the planet camera.</summary>
    public interface ISpectatorCamera
    {
        /// <summary>The point the camera looks at.</summary>
        WorldCoord Focus { get; }

        /// <summary>A "zoom to" glide is running.</summary>
        bool Panning { get; }

        /// <summary>Counts every move asked from outside (the rig's own and any other: message, scanner, minimap).</summary>
        int Moves { get; }

        /// <summary>True when the player drove the camera since the last call (keys, edges, drag, wheel); clears it.</summary>
        bool TakeInput();

        /// <summary>
        /// The original's "zoom to" glide to <paramref name="point"/> (the shortest way round the map); <paramref name="speedPermille"/>
        /// below 1000 glides slower.
        /// </summary>
        void PanTo(WorldCoord point, int speedPermille);

        /// <summary>The view's heading, 0 … 2,047.</summary>
        int Heading { get; }

        /// <summary>The zoom, −<see cref="MaxZoom"/> (far) … <see cref="MaxZoom"/> (near).</summary>
        int Zoom { get; }

        /// <summary>The zoom's limit.</summary>
        int MaxZoom { get; }

        /// <summary>
        /// Turns and zooms without stopping a glide; not a move from outside (<see cref="Moves"/> stays).
        /// <paramref name="headingFraction"/> (−1 … 1 step past <paramref name="heading"/>) is only drawn, so a slow turn is smooth.
        /// </summary>
        void SetLook(int heading, int zoom, float headingFraction);

        /// <summary>
        /// Puts the view's centre at <paramref name="point"/> at once (the touring flyby's small steps); stops a glide; not a
        /// move from outside (<see cref="Moves"/> stays).
        /// </summary>
        void SetFocus(WorldCoord point);
    }
}
