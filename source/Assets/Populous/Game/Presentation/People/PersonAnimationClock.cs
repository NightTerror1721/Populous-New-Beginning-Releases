namespace Populous.Presentation.People
{
    /// <summary>
    /// The frame of a clip from game time (plan F5 D14): it changes only when the tick changes, so it stops in pause and
    /// runs faster at higher speeds, and every person in the same pose since the same tick moves in step.
    /// </summary>
    public static class PersonAnimationClock
    {
        /// <summary>((tick − poseSinceTick) / ticksPerFrame) mod frames, or the last frame of a clip that does not loop.</summary>
        public static int Frame(long tick, long poseSinceTick, int ticksPerFrame, int frames, bool loops = true)
        {
            if (frames <= 1 || ticksPerFrame <= 0)
            {
                return 0;
            }

            long elapsed = tick - poseSinceTick;
            if (elapsed <= 0)
            {
                return 0;
            }

            long frame = elapsed / ticksPerFrame;
            return loops ? (int)(frame % frames) : (int)(frame < frames ? frame : frames - 1);
        }

        /// <summary>
        /// The frame of a looping clip whose first frame is held after each loop (the original's pray): frame 0, frames 1 …
        /// n−1, then frame 0 for <paramref name="holdTicks"/> + rand(<paramref name="holdRandomTurns"/>) turns, and again. The
        /// random part of each hold comes from <paramref name="seed"/> and the loop's number, so every person differs and a
        /// replay shows the same.
        /// </summary>
        public static int FrameWithHold(long tick, long poseSinceTick, int ticksPerFrame, int frames, int ticksPerTurn, int holdTicks,
            int holdRandomTurns, ulong seed)
        {
            if (frames <= 1 || ticksPerFrame <= 0)
            {
                return 0;
            }

            long elapsed = tick - poseSinceTick;
            if (elapsed < ticksPerFrame)
            {
                return 0;
            }

            elapsed -= ticksPerFrame;
            long play = (long)(frames - 1) * ticksPerFrame;
            for (int loop = 0; loop < MaxLoops; loop++)
            {
                if (elapsed < play)
                {
                    return 1 + (int)(elapsed / ticksPerFrame);
                }

                elapsed -= play;
                long hold = holdTicks + ((long)HoldRandom(seed, loop, holdRandomTurns) * ticksPerTurn);
                if (elapsed < hold)
                {
                    return 0;
                }

                elapsed -= hold;
            }

            return 0;
        }

        // A prayer lasts minutes at most; past this many loops the person just holds the first frame.
        private const int MaxLoops = 4096;

        private static int HoldRandom(ulong seed, int loop, int range)
        {
            if (range <= 0)
            {
                return 0;
            }

            // splitmix64 of (seed, loop): presentation only, never the match's random stream.
            ulong z = seed + ((ulong)(loop + 1) * 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (int)(z % (ulong)range);
        }
    }
}
