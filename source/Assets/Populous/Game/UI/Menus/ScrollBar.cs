using System;

namespace Populous.UI.Menus
{
    /// <summary>
    /// One scroll bar's state (plan F13.9a, D21; new, the original has none): content <see cref="Total"/> long, a window
    /// <see cref="Visible"/> long at <see cref="Offset"/>. The thumb is visible / total of the track (at least
    /// <see cref="MinThumb"/>), a click on the track moves one page, the wheel three lines, dragging the thumb maps the track
    /// to the content. Units are the caller's (virtual px or rows). Pure logic; the view draws it.
    /// </summary>
    public sealed class ScrollBar
    {
        /// <summary>Smallest thumb, track units (16 px).</summary>
        public const float MinThumb = 16f;

        /// <summary>Lines a wheel notch scrolls.</summary>
        public const int WheelLines = 3;

        /// <summary>Content length.</summary>
        public float Total { get; private set; }

        /// <summary>Window length.</summary>
        public float Visible { get; private set; }

        /// <summary>One line (a row), for the wheel and the keys.</summary>
        public float Line { get; set; } = 1f;

        /// <summary>First visible position, 0 … <see cref="MaxOffset"/>.</summary>
        public float Offset { get; private set; }

        /// <summary>When the bar shows.</summary>
        public Data.Ui.ScrollBarMode Mode { get; set; }

        /// <summary>Largest offset.</summary>
        public float MaxOffset => Math.Max(0f, Total - Visible);

        /// <summary>True when the content does not fit.</summary>
        public bool Overflows => Total > Visible + 0.001f;

        /// <summary>True when the bar shows (<see cref="Mode"/>: auto shows only when the content overflows).</summary>
        public bool Shown => Mode == Data.Ui.ScrollBarMode.Always || (Mode == Data.Ui.ScrollBarMode.Auto && Overflows);

        /// <summary>Sets the lengths (the offset stays in range).</summary>
        public void SetContent(float total, float visible)
        {
            Total = Math.Max(0f, total);
            Visible = Math.Max(0f, visible);
            Offset = Clamp(Offset);
        }

        /// <summary>Scrolls to <paramref name="offset"/> (clamped); true when it moved.</summary>
        public bool ScrollTo(float offset)
        {
            float next = Clamp(offset);
            if (Math.Abs(next - Offset) < 0.0001f)
            {
                return false;
            }

            Offset = next;
            return true;
        }

        /// <summary>Scrolls by <paramref name="delta"/>.</summary>
        public bool ScrollBy(float delta) => ScrollTo(Offset + delta);

        /// <summary>Thumb length on a track of <paramref name="track"/> (visible / total, at least <see cref="MinThumb"/>).</summary>
        public float ThumbLength(float track)
        {
            if (Total <= 0f || !Overflows)
            {
                return track;
            }

            return Math.Min(track, Math.Max(MinThumb, track * Visible / Total));
        }

        /// <summary>Thumb start on a track of <paramref name="track"/>.</summary>
        public float ThumbStart(float track)
        {
            float free = track - ThumbLength(track);
            return MaxOffset <= 0f ? 0f : free * Offset / MaxOffset;
        }

        /// <summary>
        /// A click on the track at <paramref name="at"/> (track units from its start): one page towards it; nothing on the
        /// thumb. True when it moved.
        /// </summary>
        public bool ClickTrack(float at, float track)
        {
            float start = ThumbStart(track);
            if (at < start)
            {
                return ScrollBy(-Visible);
            }

            return at > start + ThumbLength(track) && ScrollBy(Visible);
        }

        /// <summary>Drags the thumb so its start is at <paramref name="thumbStart"/> on a track of <paramref name="track"/>.</summary>
        public bool DragThumb(float thumbStart, float track)
        {
            float free = track - ThumbLength(track);
            return free > 0f && ScrollTo(MaxOffset * thumbStart / free);
        }

        /// <summary>A wheel of <paramref name="notches"/> (positive = towards the end).</summary>
        public bool Wheel(float notches) => ScrollBy(notches * WheelLines * Line);

        /// <summary>Scrolls the least so that [<paramref name="start"/>, <paramref name="end"/>) is in the window.</summary>
        public bool Reveal(float start, float end)
        {
            if (start < Offset)
            {
                return ScrollTo(start);
            }

            return end > Offset + Visible && ScrollTo(end - Visible);
        }

        private float Clamp(float offset) => Math.Max(0f, Math.Min(MaxOffset, offset));
    }
}
