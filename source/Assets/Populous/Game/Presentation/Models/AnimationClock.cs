namespace Populous.Presentation.Models
{
    /// <summary>
    /// Read from the simulation's interpolated time (tick + alpha), so a frame is slid over the turn and the morph stays
    /// smooth; at most 4 turns a drawn frame (a long hitch or a jump does not race through the loop). Advanced once a frame by
    /// the viewer; the views read <see cref="Ticks"/>.
    /// </summary>
    public sealed class AnimationClock
    {
        /// <summary>The most turns one drawn frame runs.</summary>
        public const double MaxTurnsPerFrame = 4.0;

        private double _last = double.NaN;

        /// <summary>Animation ticks (game turns) run by the last <see cref="Advance"/> (fractional).</summary>
        public double Ticks { get; private set; }

        /// <summary>
        /// The clock to the game time <paramref name="turns"/> (simulation tick + alpha over the ticks of a turn): the turns
        /// since the last call, none on the first call or when time went back (a new match or a load).
        /// </summary>
        public void Advance(double turns)
        {
            double ticks = double.IsNaN(_last) ? 0.0 : turns - _last;
            _last = turns;
            Ticks = ticks < 0.0 ? 0.0 : ticks > MaxTurnsPerFrame ? MaxTurnsPerFrame : ticks;
        }
    }
}
