namespace Populous.Data.Audio
{
    /// <summary>
    /// The loop of a clip that does not loop whole (the original's bank header loop points: <c>fire</c>, <c>warloop</c>,
    /// <c>Shield</c>, <c>tweets</c>): played once to <see cref="End"/>, then <see cref="Start"/> … <see cref="End"/> again.
    /// </summary>
    public readonly struct ClipLoop
    {
        /// <summary>A loop.</summary>
        public ClipLoop(string clip, int start, int end)
        {
            Clip = clip;
            Start = start;
            End = end;
        }

        /// <summary>Clip key.</summary>
        public string Clip { get; }

        /// <summary>First sample frame of the loop.</summary>
        public int Start { get; }

        /// <summary>Sample frame after the loop's last.</summary>
        public int End { get; }
    }
}
