namespace Populous.Presentation.People
{
    /// <summary>
    /// Which of the 8 sheet rows a person shows: the camera's yaw minus the person's heading, both in 2,048 steps, in 45°
    /// sectors offset by 3.5 sectors.
    /// </summary>
    public static class SpriteDirection
    {
        /// <summary>Rows (directions) of a sheet.</summary>
        public const int Rows = 8;

        /// <summary>The row for a camera yaw and a heading (any integers; only the low 11 bits matter).</summary>
        public static int Row(int cameraYawSteps, int headingSteps) => ((cameraYawSteps - headingSteps - 0x380) & 0x700) >> 8;
    }
}
