namespace Populous.UI.Hud.Announcements
{
    /// <summary>A recolouring: from step <see cref="Start"/> of the sequence, count / <see cref="Duration"/> live sparkles a step take the colour.</summary>
    public readonly struct ColourStep
    {
        /// <summary>A recolouring.</summary>
        public ColourStep(int start, int duration, AnnounceColour colour)
        {
            Start = start;
            Duration = duration;
            Colour = colour;
        }

        /// <summary>First step (counted from the sequence's start).</summary>
        public int Start { get; }

        /// <summary>Steps it lasts.</summary>
        public int Duration { get; }

        /// <summary>The colour.</summary>
        public AnnounceColour Colour { get; }
    }
}
