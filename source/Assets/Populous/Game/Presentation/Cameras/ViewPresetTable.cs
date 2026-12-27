using System;
using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// The view modes of the 1.5 patch (<c>VCONFIG1.DAT</c>, plan F3.20): one mode per screen size, each with flatter planets
    /// and wider views as the screen grows. The camera picks the mode of the screen with <see cref="ModeFor"/>, the patch's
    /// rule, and keeps the mode's projection scale in pixels, so a taller screen shows more of the planet, smaller. Imported
    /// from the install (<c>Populous &gt; Camera</c>).
    /// </summary>
    [CreateAssetMenu(menuName = "Populous/View preset table", fileName = "ViewPresets")]
    public sealed class ViewPresetTable : ScriptableObject
    {
        [SerializeField]
        private ViewPresetMode[] _modes = Array.Empty<ViewPresetMode>();

        /// <summary>The modes (never null).</summary>
        public ViewPresetMode[] Modes => _modes ?? Array.Empty<ViewPresetMode>();

        /// <summary>
        /// Index of the mode for a <paramref name="width"/> × <paramref name="height"/> screen: an exact match; else the
        /// closest aspect ratio, ties to the smallest |Δwidth · Δheight|. −1 when the table has no mode with a screen size.
        /// </summary>
        public int ModeFor(int width, int height)
        {
            ViewPresetMode[] modes = Modes;
            if (modes.Length == 0)
            {
                return -1;
            }

            int best = -1;
            double bestAspect = double.MaxValue;
            long bestArea = long.MaxValue;
            double aspect = height > 0 ? width / (double)height : 0d;
            for (int i = 0; i < modes.Length; i++)
            {
                ViewPresetMode mode = modes[i];
                if (mode == null || mode.Width <= 0 || mode.Height <= 0)
                {
                    continue;
                }

                if (mode.Width == width && mode.Height == height)
                {
                    return i;
                }

                double aspectGap = Math.Abs((mode.Width / (double)mode.Height) - aspect);
                long area = Math.Abs((long)(mode.Width - width) * (mode.Height - height));
                if (aspectGap < bestAspect - 1e-9 || (Math.Abs(aspectGap - bestAspect) <= 1e-9 && area < bestArea))
                {
                    best = i;
                    bestAspect = aspectGap;
                    bestArea = area;
                }
            }

            // No mode with a screen size (all empty): the original's view, not an empty mode 0 (its presets are zero).
            return best;
        }

        /// <summary>Replaces the modes (importer and tests).</summary>
        internal void SetModes(ViewPresetMode[] modes) => _modes = modes ?? Array.Empty<ViewPresetMode>();
    }
}
