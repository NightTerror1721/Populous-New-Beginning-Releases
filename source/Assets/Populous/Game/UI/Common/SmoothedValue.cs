using System;

namespace Populous.UI.Common
{
    /// <summary>
    /// A displayed value that glides between the simulation's updates (a charge bar, later a training hut's bar): the
    /// simulation changes the value in steps every few turns, the screen redraws every frame. Each frame the caller passes the
    /// current simulation value and a monotone clock (real seconds); when the value rises, the display travels from where it
    /// is to the new value over the interval measured between the last two changes (at most <see cref="MaxGlideSeconds"/>),
    /// so a steady rise is drawn as a steady slide one update behind, never ahead of the simulation. A fall (a charge spent, a
    /// reset) snaps. Presentation only: the simulation's rate is untouched. A value type with no allocation; keep it in a
    /// field or an array and call <see cref="Update"/> through a reference.
    /// </summary>
    public struct SmoothedValue
    {
        /// <summary>The longest glide in seconds (a first rise after a long pause does not crawl).</summary>
        public const double MaxGlideSeconds = 1.0;

        /// <summary>The window over which <see cref="RatePerSecond"/> is measured (steady, not one jumpy step).</summary>
        public const double RateWindowSeconds = 1.0;

        private bool _started;
        private double _target;
        private double _from;
        private double _glideStart;
        private double _glideSeconds;
        private double _lastChange;
        private double _lastValue;
        private double _risen;
        private double _windowStart;

        /// <summary>The value shown after the last <see cref="Update"/>.</summary>
        public double Shown { get; private set; }

        /// <summary>The simulation value of the last <see cref="Update"/>.</summary>
        public double Target => _target;

        /// <summary>
        /// How fast the value rises, per second, over the last whole <see cref="RateWindowSeconds"/> (the rises, and the way
        /// round of a wrapping value); 0 until a window has passed since the value was first shown or snapped.
        /// </summary>
        public double RatePerSecond { get; private set; }

        /// <summary>
        /// One frame: <paramref name="value"/> is the simulation's current value, <paramref name="time"/> the clock (seconds,
        /// never going back). Returns the value to show, between the previous value and <paramref name="value"/>.
        /// <paramref name="wrapsAt"/> (a charge bar's cost; 0 = none): a drop is the value going round past it, so the rate
        /// counts the way up to it and the new value as risen too.
        /// </summary>
        public double Update(double value, double time, double wrapsAt = 0.0)
        {
            if (!_started)
            {
                Snap(value, time);
                return Shown;
            }

            Measure(value, time, wrapsAt);
            if (value < _target)
            {
                Jump(value, time);
                return Shown;
            }

            if (value > _target)
            {
                double interval = time - _lastChange;
                _from = At(time);
                _target = value;
                _glideStart = time;
                _glideSeconds = Math.Max(0.0, Math.Min(MaxGlideSeconds, interval));
                _lastChange = time;
            }

            Shown = At(time);
            return Shown;
        }

        /// <summary>
        /// Shows <paramref name="value"/> at once (a new match, a rebinding, mana given whole) from <paramref name="time"/>; the
        /// rate is measured again from here.
        /// </summary>
        public void Snap(double value, double time)
        {
            _started = true;
            RatePerSecond = 0.0;
            _risen = 0.0;
            _windowStart = time;
            _lastValue = value;
            Jump(value, time);
        }

        /// <summary>
        /// Shows <paramref name="value"/> at once, keeping the measured rate and leaving the jump out of it (mana given whole,
        /// or the bar back in sight after a while): the next window measures from here.
        /// </summary>
        public void JumpTo(double value, double time)
        {
            if (!_started)
            {
                Snap(value, time);
                return;
            }

            _lastValue = value;
            _risen = 0.0;
            _windowStart = time;
            Jump(value, time);
        }

        // Shows the value at once, keeping the rate (a drop: the charge was completed or spent).
        private void Jump(double value, double time)
        {
            _target = value;
            _from = value;
            Shown = value;
            _glideStart = time;
            _glideSeconds = 0.0;
            _lastChange = time;
        }

        // The rises of the window; past it the rate is their sum over the window's length.
        private void Measure(double value, double time, double wrapsAt)
        {
            if (value > _lastValue)
            {
                _risen += value - _lastValue;
            }
            else if (value < _lastValue && wrapsAt > _lastValue)
            {
                _risen += wrapsAt - _lastValue + value;
            }

            _lastValue = value;
            double elapsed = time - _windowStart;
            if (elapsed >= RateWindowSeconds)
            {
                RatePerSecond = _risen / elapsed;
                _risen = 0.0;
                _windowStart = time;
            }
        }

        // Where the glide is at time: from the start value to the target, linearly over the glide's seconds.
        private double At(double time)
        {
            double t = _glideSeconds > 0.0 ? (time - _glideStart) / _glideSeconds : 1.0;
            return t >= 1.0 ? _target : _from + ((_target - _from) * Math.Max(0.0, t));
        }

        /// <summary>Forgets the value: the next <see cref="Update"/> snaps to whatever it is given.</summary>
        public void Reset() => _started = false;
    }
}
