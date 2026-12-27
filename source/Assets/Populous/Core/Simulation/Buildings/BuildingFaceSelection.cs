namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// With no stage given (<c>oldStage</c> &lt; 0, a collapse) or not <c>whole</c>: every face, except, for a building still
    /// being built (stage &lt; 4), those without the bit of its stage, a frame where that stage's frame bit is set. With a
    /// stage (a stage lost to the whirlwind or to damage): stage 0 the faces of stage 0 (frame by bit 4); stage s of 1 … 3 the
    /// faces framed at s (as frames), else those framed at s − 1 (whole); stage 4 the faces without stage bits and those framed
    /// at 3 (whole). The statue's way (<c>statue</c>): below stage 3 the faces with bit s + 1 and not s, else those without bit
    /// s. Pure.
    /// </summary>
    public static class BuildingFaceSelection
    {
        /// <summary>The stage of a finished building in the original.</summary>
        public const int Finished = 4;

        /// <summary>
        /// True when a face with stage bits <paramref name="mask"/> flies; <paramref name="frame"/> = it flies as its frame.
        /// <paramref name="currentStage"/> is the building's stage now, <paramref name="oldStage"/> the one it lost.
        /// </summary>
        public static bool Flies(int mask, bool statue, bool whole, int oldStage, int currentStage, out bool frame)
        {
            frame = false;
            if (oldStage < 0 || !whole)
            {
                bool flies = !(whole && currentStage < Finished && ((1 << currentStage) & mask) == 0);
                if (flies && whole && currentStage < Finished)
                {
                    frame = (mask & (0x10 << currentStage)) != 0;
                }

                return flies;
            }

            if (statue)
            {
                if (oldStage < 3)
                {
                    return (mask & (1 << (oldStage + 1))) != 0 && (mask & (1 << oldStage)) == 0;
                }

                return (mask & (1 << (oldStage & 31))) == 0;
            }

            switch (oldStage)
            {
                case 0:
                    frame = (mask & 0x10) != 0;
                    return (mask & 1) != 0;
                case 1:
                case 2:
                case 3:
                    if (Framed(mask, oldStage))
                    {
                        frame = true;
                        return true;
                    }

                    return Framed(mask, oldStage - 1);
                case 4:
                    return (mask & 0xf) == 0 || Framed(mask, 3);
                default:
                    return false;
            }
        }

        private static bool Framed(int mask, int stage) => (mask & (1 << stage)) != 0 && (mask & (0x10 << stage)) != 0;
    }
}
