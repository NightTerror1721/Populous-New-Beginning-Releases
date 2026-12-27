using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>One frame of <see cref="WorldViewTransition"/>: what to show, each 0 … 1.</summary>
    public struct WorldViewFrame
    {
        /// <summary>The stage.</summary>
        public WorldViewPhase Phase;

        /// <summary>The 3D camera from its saved pose (0) to the top-down pose (1), linear in time as <see cref="View"/>.</summary>
        public float Camera;

        /// <summary>
        /// The 3D camera's tilt and heading from the saved view (0) to straight down, north up (1), linear in time as the
        /// original's preset blend and heading step: both at a steady speed over N, never sped up.
        /// </summary>
        public float View;

        /// <summary>The globe drawn over the 3D view (0 hidden … 1 opaque).</summary>
        public float Globe;

        /// <summary>The globe's shape: 0 the flat map, 1 the sphere.</summary>
        public float Bend;

        /// <summary>The black of space and its stars around the globe.</summary>
        public float Space;

        /// <summary>
        /// True while the 3D view is drawn under space (space then only fills what lies outside the globe's outline, softly), false
        /// while the globe is whole.
        /// </summary>
        public bool SpaceBehind;

        /// <summary>Atmosphere, stars, sun and markers.</summary>
        public float Effects;

        /// <summary>
        /// How much closer than the globe's flat scale both views are (0 … 1 of <see cref="WorldViewTransition.SwapZoom"/>): the
        /// top-down camera and the flat globe keep moving together through the crossfade, so neither image stands still.
        /// </summary>
        public float Approach;

        /// <summary>The turn to the picked cell (0 the start centre … 1 the cell), eased.</summary>
        public float Turn;

        /// <summary>True while the player may turn the globe.</summary>
        public bool Interactive => Phase == WorldViewPhase.Globe;

        /// <summary>True while the 3D view shows (under or instead of the globe).</summary>
        public bool Shows3D => Phase != WorldViewPhase.Off && (SpaceBehind || Space < 1f || Globe < 1f);
    }
}
