namespace Populous.AI
{
    /// <summary>
    /// When a tribe and its modules think (AI design, module "frame"). Tribes are staggered by their index so that with 8
    /// tribes and 4-tick turns at most 2 think in the same tick; modules of one tribe are staggered by their slot.
    /// All integer, so it is deterministic.
    /// </summary>
    public static class AiSchedule
    {
        /// <summary>True when tribe <paramref name="tribeIndex"/> (0-based) thinks at <paramref name="tick"/>.</summary>
        public static bool IsTribeTurn(long tick, int tribeIndex, int turnTicks)
        {
            if (turnTicks <= 1)
            {
                return true;
            }

            return tick % turnTicks == tribeIndex % turnTicks;
        }

        /// <summary>Period of a module in turns after <c>thinkMultiplier</c> (percent); at least 1.</summary>
        public static int EffectivePeriod(int periodTurns, int thinkMultiplierPercent)
        {
            long period = ((long)periodTurns * thinkMultiplierPercent + 50) / 100;
            return period < 1 ? 1 : period > int.MaxValue ? int.MaxValue : (int)period;
        }

        /// <summary>True when the module in slot <paramref name="slot"/> is due at AI turn <paramref name="turn"/>.</summary>
        public static bool IsModuleDue(long turn, int slot, int effectivePeriod) =>
            effectivePeriod <= 1 || (turn + slot) % effectivePeriod == 0;
    }
}
