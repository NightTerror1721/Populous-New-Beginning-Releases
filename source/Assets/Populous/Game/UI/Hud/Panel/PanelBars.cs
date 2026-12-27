using System;

namespace Populous.UI.Hud.Panel
{
    /// <summary>
    /// The side panel's bar rules, pure so tests pin them: the charge-rate bar and the housing bar.
    /// </summary>
    public static class PanelBars
    {
        /// <summary>The charge-rate bar's green zone ends at 200/256 of its width; the scale is optimal · (1 + 200/256).</summary>
        public const int ZoneEighths = 200;

        /// <summary>The charge-rate bar's scale for <paramref name="optimal"/> income (256 when there is none).</summary>
        public static int ChargeScale(int optimal) => optimal <= 0 ? 256 : optimal + (int)((long)optimal * ZoneEighths / 256);

        /// <summary>Filled width of the charge-rate bar: <paramref name="income"/> clamped to the scale.</summary>
        public static int ChargeLevel(int income, int optimal, int width)
        {
            int scale = ChargeScale(optimal);
            int value = Math.Max(0, Math.Min(income, scale));
            return (int)((long)value * width / scale);
        }

        /// <summary>Where the charge-rate bar's first zone ends.</summary>
        public static int ChargeZoneEnd(int width) => width * ZoneEighths / 256;

        /// <summary>
        /// Filled width of the housing bar for <paramref name="current"/> (weighted population + 1) over <paramref name="max"/>;
        /// never the whole width below the cap. <paramref name="full"/> is true at or over the cap (the whole bar, blinking).
        /// </summary>
        public static int Housing(int current, int max, int width, out bool full)
        {
            full = max <= 0 || current >= max;
            if (full)
            {
                return width;
            }

            return Math.Min(width - 1, (int)((long)Math.Max(0, current) * width / max));
        }

        /// <summary>Filled height of the shaman's health bar (life over max; over max = full; no shaman = empty).</summary>
        public static int Health(int life, int max, int height) =>
            max <= 0 ? 0 : life >= max ? height : (int)((long)Math.Max(0, life) * height / max);
    }
}
