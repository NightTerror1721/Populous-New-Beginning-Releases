namespace Populous.Presentation.Effects
{
    /// <summary>One interface sound of a sequence: started <see cref="AtMs"/> after the cue, stopped at <see cref="StopMs"/> (0 = never).</summary>
    public struct EffectTimedSound
    {
        /// <summary>Sound name.</summary>
        public string Sound;

        /// <summary>Start, ms after the cue.</summary>
        public int AtMs;

        /// <summary>Stop, ms after the cue, or 0 (it ends by itself).</summary>
        public int StopMs;
    }
}
