using Populous.Input.Controls;

namespace Populous.Input.Players
{
    /// <summary>
    /// Recognises the double tap of a group key (plan F6.6, D18): the same key pressed again within
    /// <see cref="Seconds"/>, both times with no modifier. Another key, a modifier or a late press starts over, and a
    /// double tap is a pair (the press after it starts a new one). Input only: the camera is not game state.
    /// </summary>
    public sealed class GroupKeyTaps
    {
        private bool _armed;
        private int _lastGroup;
        private double _lastTime;

        /// <summary>Longest time between the two taps.</summary>
        public float Seconds { get; set; } = 0.3f;

        /// <summary>A press of group key <paramref name="group"/> at <paramref name="time"/>; true when it is the second tap.</summary>
        public bool Press(int group, ModifierKeys modifiers, double time)
        {
            if (modifiers != ModifierKeys.None)
            {
                _armed = false;
                return false;
            }

            bool second = _armed && group == _lastGroup && time - _lastTime <= Seconds;
            _armed = !second;
            _lastGroup = group;
            _lastTime = time;
            return second;
        }

        /// <summary>Forgets the last tap.</summary>
        public void Reset() => _armed = false;
    }
}
