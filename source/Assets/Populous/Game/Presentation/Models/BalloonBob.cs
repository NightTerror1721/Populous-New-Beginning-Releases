namespace Populous.Presentation.Models
{
    /// <summary>
    /// The bob of flying vehicles (research Movement §6d): a triangle over 16 turns, ±4 world units. View only: drawn every
    /// frame from the tick and the blend, so it is smooth instead of stepping 12 times a second, with the original's period and
    /// amplitude.
    /// </summary>
    public static class BalloonBob
    {
        /// <summary>Turns in one period.</summary>
        public const int PeriodTurns = 16;

        /// <summary>Half the swing, world units.</summary>
        public const float Amplitude = 4f;

        /// <summary>
        /// Height offset in world units at <paramref name="turns"/> (ticks + blend, over ticks per turn), phased by
        /// <paramref name="phaseTurns"/> so several balloons do not bob in step.
        /// </summary>
        public static float OffsetUnits(double turns, int phaseTurns = 0)
        {
            double t = (turns + phaseTurns) % PeriodTurns;
            if (t < 0)
            {
                t += PeriodTurns;
            }

            double half = PeriodTurns / 2.0;
            double triangle = t < half ? t : PeriodTurns - t; // 0 … 8 … 0
            return (float)((triangle - (half / 2.0)) * Amplitude / (half / 2.0));
        }
    }
}
