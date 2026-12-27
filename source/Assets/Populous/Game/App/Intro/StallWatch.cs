namespace Populous.App.Intro
{
    /// <summary>Tells when something that should move, as the picture number of a video, has stood still for too long.</summary>
    public struct StallWatch
    {
        private readonly float _limit;
        private long _last;
        private float _still;

        /// <summary>A watch that gives up after <paramref name="seconds"/> without a change.</summary>
        public StallWatch(float seconds)
        {
            _limit = seconds;
            _last = long.MinValue;
            _still = 0f;
        }

        /// <summary><paramref name="seconds"/> later it is at <paramref name="position"/>; true when it has stood there past the limit.</summary>
        public bool Tick(long position, float seconds)
        {
            if (position != _last)
            {
                _last = position;
                _still = 0f;
                return false;
            }

            _still += seconds;
            return _still > _limit;
        }
    }
}
