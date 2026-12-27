using System;
using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// One view preset of the original (<c>VCONFIG0.DAT</c>): curvature, how many cells are drawn across, the projection scale,
    /// how far the eye sits from the pivot and how far the view looks down. Values are the original's integers; the properties
    /// convert them to Unity terms.
    /// </summary>
    [Serializable]
    public struct ViewPreset
    {
        /// <summary>The original's normal view (preset 0, 640 × 480).</summary>
        public static readonly ViewPreset OriginalNormal = new ViewPreset(46000, 50, 40786, 6500, 1932);

        /// <summary>The original's positive zoom extreme (preset 2): flat, 25 cells, looking 55.5° down.</summary>
        public static readonly ViewPreset OriginalZoomPositive = new ViewPreset(0, 25, 39250, 6500, 1732);

        /// <summary>The original's negative zoom extreme (preset 3): more curved, longer lens, looking 10.5° down.</summary>
        public static readonly ViewPreset OriginalZoomNegative = new ViewPreset(58800, 50, 79186, 6500, 1988);

        /// <summary>Render units per cell: the original's camera works at 256 per cell.</summary>
        public const int RenderUnitsPerCell = 256;

        /// <summary>The zoom range on each side of the normal view.</summary>
        public const int ZoomRange = 1024;

        /// <summary>Curvature constant K (0 = flat).</summary>
        public int CurvatureK;

        /// <summary>Cells drawn across (the view disc's diameter).</summary>
        public int ViewCells;

        /// <summary>Projection scale: the focal length is scale / 32 pixels on a 480-pixel-high screen.</summary>
        public int ProjectionScale;

        /// <summary>Distance from the pivot to the eye, in render units.</summary>
        public int EyeDistance;

        /// <summary>Tilt in 2,048 steps: 1,536 looks straight down, 2,048 straight ahead.</summary>
        public int TiltSteps;

        /// <summary>A preset from the original's values.</summary>
        public ViewPreset(int curvatureK, int viewCells, int projectionScale, int eyeDistance, int tiltSteps)
        {
            CurvatureK = curvatureK;
            ViewCells = viewCells;
            ProjectionScale = projectionScale;
            EyeDistance = eyeDistance;
            TiltSteps = tiltSteps;
        }

        /// <summary>Radius of curvature in cells on a 128 map (2²¹ / K), or 0 for a flat view.</summary>
        public float CurvatureRadiusAt128 => CurvatureK <= 0 ? 0f : (1 << 21) / (float)CurvatureK;

        /// <summary>
        /// Smallest view radius a preset gives: below 4 the disc rule (rows narrower than 3 points keep only the centre)
        /// leaves no cell with four corners inside, so nothing would be drawn or picked.
        /// </summary>
        public const int MinimumViewRadius = 4;

        /// <summary>Radius of the view disc in cells.</summary>
        public int ViewRadius => Math.Max(MinimumViewRadius, ViewCells / 2);

        /// <summary>Distance from the pivot to the eye in cells.</summary>
        public float EyeDistanceCells => EyeDistance / (float)RenderUnitsPerCell;

        /// <summary>How far the view looks down from the horizontal, in degrees.</summary>
        public float PitchDegrees => (2048 - TiltSteps) * (360f / 2048f);

        /// <summary>Vertical field of view in degrees (240 pixels over a focal length of scale / 32).</summary>
        public float VerticalFieldOfView => 2f * Mathf.Atan(240f * 32f / Math.Max(1, ProjectionScale)) * Mathf.Rad2Deg;

        /// <summary>
        /// Vertical field of view in degrees with the focal length fixed in pixels (scale / 32) on a screen
        /// <paramref name="screenHeight"/> pixels high: the 1.5 patch's projection, so a taller screen sees more. At 480 it
        /// equals <see cref="VerticalFieldOfView"/>.
        /// </summary>
        public float VerticalFieldOfViewAt(int screenHeight) =>
            2f * Mathf.Atan((Math.Max(1, screenHeight) * 0.5f) * 32f / Math.Max(1, ProjectionScale)) * Mathf.Rad2Deg;

        /// <summary>
        /// The preset for zoom <paramref name="zoom"/> (−1,024 … 1,024): <paramref name="normal"/> at 0, moving linearly
        /// to <paramref name="positive"/> or <paramref name="negative"/> at the ends, with the original's integer steps.
        /// </summary>
        public static ViewPreset ForZoom(int zoom, in ViewPreset normal, in ViewPreset positive, in ViewPreset negative)
        {
            zoom = Mathf.Clamp(zoom, -ZoomRange, ZoomRange);
            ViewPreset target = zoom >= 0 ? positive : negative;
            int t = Math.Abs(zoom);
            return new ViewPreset(
                Lerp(normal.CurvatureK, target.CurvatureK, t),
                Lerp(normal.ViewCells, target.ViewCells, t),
                Lerp(normal.ProjectionScale, target.ProjectionScale, t),
                Lerp(normal.EyeDistance, target.EyeDistance, t),
                Lerp(normal.TiltSteps, target.TiltSteps, t));
        }

        /// <summary>
        /// The preset for zoom <paramref name="zoom"/> (−1,024 … 1,024) by distance (plan F3.21): <paramref name="normal"/>
        /// with only its eye distance scaled, geometrically from 1 at 0 to <paramref name="nearFactor"/> at +1,024 (closer)
        /// and <paramref name="farFactor"/> at −1,024 (farther), so tilt, field of view, curvature and cells never change.
        /// </summary>
        public static ViewPreset ForDistanceZoom(int zoom, in ViewPreset normal, float nearFactor, float farFactor)
        {
            zoom = Mathf.Clamp(zoom, -ZoomRange, ZoomRange);
            float factor = zoom >= 0
                ? Mathf.Pow(Mathf.Max(0.01f, nearFactor), zoom / (float)ZoomRange)
                : Mathf.Pow(Mathf.Max(0.01f, farFactor), -zoom / (float)ZoomRange);
            ViewPreset view = normal;
            view.EyeDistance = Math.Max(1, Mathf.RoundToInt(normal.EyeDistance * factor));
            return view;
        }

        private static int Lerp(int from, int to, int t) => from + (int)(((long)(to - from) * t) / ZoomRange);
    }
}
