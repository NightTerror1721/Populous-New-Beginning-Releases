using System;

namespace Populous.App.Intro
{
    /// <summary>
    /// Where a video is. It follows the sound, so picture and voice stay in step to the end, and goes by the frames' time when the
    /// sound does not move (a PC without audio, or between two of its steps). It never goes back.
    /// </summary>
    public sealed class VideoClock
    {
        private readonly int _rate;
        private readonly double _length;
        private int _lastSample;
        private double _time;

        /// <summary>For a sound of <paramref name="samples"/> per channel at <paramref name="rate"/> a second.</summary>
        public VideoClock(int samples, int rate)
        {
            _rate = rate;
            _length = samples / (double)rate;
        }

        /// <summary>Seconds since the start.</summary>
        public double Now { get; private set; }

        /// <summary>True at the end of the sound.</summary>
        public bool HasEnded => Now >= _length;

        /// <summary>A frame of <paramref name="seconds"/> went by and the sound is at <paramref name="sample"/> (0 when it does not play).</summary>
        public void Advance(float seconds, int sample)
        {
            _time += seconds;
            if (sample > _lastSample)
            {
                _lastSample = sample;
                _time = sample / (double)_rate;
            }

            Now = Math.Max(Now, _time);
        }

        /// <summary>The picture to show, of <paramref name="count"/> at <paramref name="rate"/> a second; the last one stays.</summary>
        public int PictureAt(int rate, int count) => (int)Math.Min(Now * rate, count - 1);
    }
}
