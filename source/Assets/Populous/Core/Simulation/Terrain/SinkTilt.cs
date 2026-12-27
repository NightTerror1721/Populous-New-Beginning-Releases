namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// How a sinking thing tips over: by the octant of the heading it tips toward, its pitch and roll move ±2 or ±1 times the
    /// rate a turn (octant 0 = +Z: pitch +2; 2 = +X: roll −2; …), each kept within ±max (0 … 2047 steps: 0x271 and 0x58e).
    /// Pure.
    /// </summary>
    public static class SinkTilt
    {
        private static readonly sbyte[] PitchSteps = { 2, 1, 0, -1, -2, -1, 0, 1 };
        private static readonly sbyte[] RollSteps = { 0, -1, -2, -1, 0, 1, 2, 1 };

        /// <summary>One turn tipping toward <paramref name="heading"/> (steps).</summary>
        public static void Toward(int heading, ref int pitch, ref int roll, int rate, int max)
        {
            int octant = (heading & 0x7ff) >> 8;
            pitch = Clamp((pitch + (PitchSteps[octant] * rate)) & 0x7ff, max);
            roll = Clamp((roll + (RollSteps[octant] * rate)) & 0x7ff, max);
        }

        // 0 … max forward, 2048 − max … 2047 back; past either it stops there.
        private static int Clamp(int angle, int max)
        {
            if (angle <= 0x400)
            {
                return angle > max ? max : angle;
            }

            int back = 0x800 - max;
            return angle < back ? back : angle;
        }
    }
}
