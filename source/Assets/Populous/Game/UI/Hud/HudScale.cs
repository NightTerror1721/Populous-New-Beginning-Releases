using System;
using Populous.UI.Theme;

namespace Populous.UI.Hud
{
    /// <summary>
    /// The HUD's scale rule (plan F13 D7, pure): the layout is in virtual pixels of 640 × 480 (the original's units) and is
    /// scaled by screen height / 480 — floored to a whole number for <see cref="HudScaleRule.Integer"/> (crisp pixel art, the
    /// 1.5 at 1080 lines draws ×2), as is for <see cref="HudScaleRule.Fractional"/> (fills the height exactly, smooth filter).
    /// Never below 1 (a window under 480 lines keeps the sprites whole) for the integer rule; the fractional one never below 0.5.
    /// </summary>
    public static class HudScale
    {
        /// <summary>Width of the virtual layout.</summary>
        public const int VirtualWidth = 640;

        /// <summary>Height of the virtual layout.</summary>
        public const int VirtualHeight = 480;

        /// <summary>
        /// The scale for a screen of <paramref name="screenHeight"/> lines; <paramref name="size"/> is the player's share of it
        /// (the option <i>Interface size</i>): the whole scale nearest to it for <see cref="HudScaleRule.Integer"/>.
        /// </summary>
        public static float For(int screenHeight, HudScaleRule rule, float size = 1f)
        {
            float exact = Math.Max(1, screenHeight) / (float)VirtualHeight;
            if (rule == HudScaleRule.Integer)
            {
                return Math.Max(1f, Math.Min((float)Math.Floor(exact), (float)Math.Round(exact * size, MidpointRounding.AwayFromZero)));
            }

            return Math.Max(0.5f, exact * size);
        }

        /// <summary>Screen pixels of <paramref name="virtualPixels"/> at <paramref name="scale"/>, rounded to whole pixels.</summary>
        public static int ToScreen(float virtualPixels, float scale) => (int)Math.Round(virtualPixels * scale, MidpointRounding.AwayFromZero);

        /// <summary>The virtual width of a screen of <paramref name="screenWidth"/> pixels at <paramref name="scale"/> (wide screens get more than 640).</summary>
        public static float VirtualWidthOf(int screenWidth, float scale) => screenWidth / scale;
    }
}
