namespace Populous.UI.Hud.Announcements
{
    /// <summary>One stage of a sparkle script: its kind and length in steps (a stage of length L runs until its step ≥ L).</summary>
    public readonly struct SparkleStage
    {
        /// <summary>A stage.</summary>
        public SparkleStage(SparkleStageKind kind, int length)
        {
            Kind = kind;
            Length = length;
        }

        /// <summary>What it does.</summary>
        public SparkleStageKind Kind { get; }

        /// <summary>Length in steps.</summary>
        public int Length { get; }
    }
}
