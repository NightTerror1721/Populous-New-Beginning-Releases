using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>The twinkle: hfx 0x508's first 6 frames, untinted, at a point for a number of steps.</summary>
    public sealed class AnnounceTwinkle
    {
        /// <summary>Frames of its loop.</summary>
        public const int Frames = 6;

        /// <summary>Shown.</summary>
        public bool Active { get; private set; }

        /// <summary>Where.</summary>
        public Vector2Int Position { get; private set; }

        /// <summary>Frame.</summary>
        public int Frame { get; private set; }

        /// <summary>Steps left.</summary>
        public int Life { get; private set; }

        /// <summary>Starts it again at a point.</summary>
        public void Start(Vector2Int at, int steps)
        {
            Position = at;
            Frame = 0;
            Life = steps;
            Active = steps > 0;
        }

        /// <summary>Ends it.</summary>
        public void Clear() => Active = false;

        /// <summary>One step (in the original: drawn, then life − 1, then the next frame).</summary>
        public void Step()
        {
            if (!Active)
            {
                return;
            }

            if (--Life < 1)
            {
                Active = false;
                return;
            }

            Frame = (Frame + 1) % Frames;
        }
    }
}
