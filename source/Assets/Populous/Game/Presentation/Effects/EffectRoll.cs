namespace Populous.Presentation.Effects
{
    /// <summary>
    /// The effect views' own rolls (the original's generator: 0x24a1 · x + 0x24df, rotated by 13): presentation only, never the
    /// match's. One stream shared by every renderer, drawn in the order the view runs them.
    /// </summary>
    internal sealed class EffectRoll
    {
        private uint _roll = 0x9e3779b1u;

        /// <summary>The next roll, 0 … 2³¹ − 1.</summary>
        public int Next()
        {
            _roll = (_roll * 0x24a1u) + 0x24dfu;
            _roll = (_roll >> 13) | (_roll << 19);
            return (int)(_roll & 0x7fffffff);
        }
    }
}
