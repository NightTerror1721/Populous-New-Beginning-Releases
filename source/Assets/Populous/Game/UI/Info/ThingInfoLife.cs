using System;

namespace Populous.UI.Info
{
    /// <summary>
    /// The life of one info popup: fade in over 3 frames, hold (the 1.5: 43 frames, 35 for buildings and plans, refreshed while
    /// the pointer keeps it), fade out over 3 frames, then gone. Counted in the original's frames at
    /// <see cref="FramesPerSecond"/> [P]. Pure value type.
    /// </summary>
    public struct ThingInfoLife
    {
        /// <summary>Frames of each fade.</summary>
        public const int FadeFrames = 3;

        /// <summary>Hold of a person or scenery popup (the 1.5).</summary>
        public const int HoldFrames = 43;

        /// <summary>Hold of a building or plan popup (the 1.5).</summary>
        public const int BuildingHoldFrames = 35;

        /// <summary>The original's frame rate the counts are read at [P].</summary>
        public const float FramesPerSecond = 30f;

        private float _age;
        private float _holdUntil;
        private float _closeAt;
        private bool _closing;

        /// <summary>A popup opened now that holds <paramref name="holdFrames"/> frames after its fade-in.</summary>
        public static ThingInfoLife Open(int holdFrames)
        {
            var life = new ThingInfoLife { Hold = holdFrames };
            life._holdUntil = (FadeFrames + holdFrames) / FramesPerSecond;
            return life;
        }

        /// <summary>The hold, frames.</summary>
        public int Hold { get; private set; }

        /// <summary>Seconds since it opened.</summary>
        public float Age => _age;

        /// <summary>True once it has faded out.</summary>
        public bool IsGone { get; private set; }

        /// <summary>True while it fades out.</summary>
        public bool IsClosing => _closing;

        /// <summary>How much of it shows, 0 … 1 (the dissolve's coverage).</summary>
        public float Visible
        {
            get
            {
                const float fade = FadeFrames / FramesPerSecond;
                if (IsGone)
                {
                    return 0f;
                }

                if (_closing)
                {
                    return Math.Max(0f, 1f - ((_age - _closeAt) / fade));
                }

                return Math.Min(1f, _age / fade);
            }
        }

        /// <summary>Keeps it showing a full hold from now (the pointer is on it or its thing).</summary>
        public void Refresh()
        {
            if (IsGone)
            {
                return;
            }

            if (_closing)
            {
                // Coming back while it fades: fade in again from what shows.
                float shown = Visible;
                _closing = false;
                _age = shown * (FadeFrames / FramesPerSecond);
                _holdUntil = 0f;
            }

            _holdUntil = Math.Max(_holdUntil, _age + (Hold / FramesPerSecond));
        }

        /// <summary>Ends the hold now: it fades out (opening another popup of its group).</summary>
        public void Close()
        {
            if (!_closing && !IsGone)
            {
                float shown = Visible;
                _closing = true;
                _closeAt = _age - ((1f - shown) * (FadeFrames / FramesPerSecond));
            }
        }

        /// <summary>Removes it at once (its thing died).</summary>
        public void Kill() => IsGone = true;

        /// <summary>Advances <paramref name="seconds"/>.</summary>
        public void Advance(float seconds)
        {
            if (IsGone)
            {
                return;
            }

            _age += Math.Max(0f, seconds);
            if (!_closing && _age >= _holdUntil)
            {
                _closing = true;
                _closeAt = _holdUntil;
            }

            if (_closing && _age - _closeAt >= FadeFrames / FramesPerSecond)
            {
                IsGone = true;
            }
        }
    }
}
