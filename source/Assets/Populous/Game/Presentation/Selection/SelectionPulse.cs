namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The 1.5's pulse of the hover brackets and outlines: an intensity of the tint table (0 … 15, 15 = the full colour) that
    /// runs 15 → 9 → 15 as a triangle wave of 12 ticks on the real-time animation clock (30 ticks a second), so one pulse each
    /// 0.4 s whatever the game speed.
    /// </summary>
    public static class SelectionPulse
    {
        /// <summary>Ticks a second of the animation clock.</summary>
        public const double TicksPerSecond = 30.0;

        /// <summary>Ticks of a whole pulse.</summary>
        public const int PeriodTicks = 12;

        /// <summary>The brightest intensity (the full colour).</summary>
        public const int Full = 15;

        /// <summary>How far the pulse dims (15 → 9).</summary>
        public const int Depth = 6;

        /// <summary>The intensity at <paramref name="seconds"/> of real time.</summary>
        public static int Level(double seconds)
        {
            long tick = (long)(seconds * TicksPerSecond);
            int phase = (int)(((tick % PeriodTicks) + PeriodTicks) % PeriodTicks);
            int down = phase <= PeriodTicks / 2 ? phase : PeriodTicks - phase;
            return Full - down;
        }

        /// <summary>
        /// The opacity of an intensity: the tint table mixes the colour with what is under it in 16 steps, so 15 is opaque
        /// and lower levels let the ground through. Negative levels are invisible.
        /// </summary>
        public static float Alpha(int level) => level < 0 ? 0f : (level >= Full ? 1f : (level + 1) / 16f);
    }
}
