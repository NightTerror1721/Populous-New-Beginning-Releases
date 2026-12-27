using System;
using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>The three presets of one screen mode and the screen size it was tuned for (plan F3.20).</summary>
    [Serializable]
    public sealed class ViewPresetMode
    {
        [Tooltip("Screen width the mode was tuned for.")]
        public int Width;

        [Tooltip("Screen height the mode was tuned for.")]
        public int Height;

        [Tooltip("Pixels the pivot sits below the screen centre at this resolution (negative = above).")]
        public float PivotBelowCentre = 16f;

        public ViewPreset Normal;
        public ViewPreset ZoomPositive;
        public ViewPreset ZoomNegative;

        [Tooltip("Clear lines of the normal preset: screen rows the sky rectangle covers (plan F3.27); -1 = not imported.")]
        public int SkyRowsNormal = -1;

        [Tooltip("Clear lines of the positive-zoom preset; -1 = not imported.")]
        public int SkyRowsZoomPositive = -1;

        [Tooltip("Clear lines of the negative-zoom preset; -1 = not imported.")]
        public int SkyRowsZoomNegative = -1;

        /// <summary>True when the clear lines were imported.</summary>
        public bool HasSkyRows => SkyRowsNormal >= 0 && SkyRowsZoomPositive >= 0 && SkyRowsZoomNegative >= 0;

        /// <summary>
        /// The sky rectangle's height in screen rows for <paramref name="zoomLevel"/> (−1,024 … 1,024): the normal preset's
        /// clear lines blended towards a zoom end's as the presets are (<see cref="ViewPreset.ForZoom"/>), or the normal's
        /// alone when <paramref name="presetsZoom"/> is false (the distance zoom keeps the normal preset). −1 when not
        /// imported.
        /// </summary>
        public int SkyRowsFor(int zoomLevel, bool presetsZoom)
        {
            if (!HasSkyRows)
            {
                return -1;
            }

            if (!presetsZoom)
            {
                return SkyRowsNormal;
            }

            int t = Math.Min(Math.Abs(zoomLevel), ViewPreset.ZoomRange);
            int target = zoomLevel >= 0 ? SkyRowsZoomPositive : SkyRowsZoomNegative;
            return SkyRowsNormal + (int)(((long)(target - SkyRowsNormal) * t) / ViewPreset.ZoomRange);
        }
    }
}
