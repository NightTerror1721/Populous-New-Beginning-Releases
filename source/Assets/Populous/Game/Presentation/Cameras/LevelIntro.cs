namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// The original's level intro clock (mode 1): the globe is up at once (centred
    /// <see cref="PlanetCameraSettings.IntroOffsetCells"/> east of the start), the game paused; after
    /// <see cref="PlanetCameraSettings.IntroHoldFrames"/> frames it turns down onto the start, and
    /// <see cref="PlanetCameraSettings.IntroPausedFrames"/> frames later the game runs again. Frames are the original's, played
    /// at <see cref="PlanetCameraSettings.PanFramesPerSecond"/> with fractions, so the timing is the same at any frame rate.
    /// </summary>
    public sealed class LevelIntro
    {
        /// <summary>
        /// Longest step one frame may take, seconds: a load hitch must not swallow the hold (the original counts frames, so a
        /// slow frame never skips one).
        /// </summary>
        public const float MaxStepSeconds = 0.05f;

        private float _frames;
        private bool _descending;

        /// <summary>The intro is running (the game is held).</summary>
        public bool Active { get; private set; }

        /// <summary>Starts the clock (the globe is up).</summary>
        public void Start()
        {
            Active = true;
            _descending = false;
            _frames = 0f;
        }

        /// <summary>Stops it where it is.</summary>
        public void Stop() => Active = false;

        /// <summary>Advances by <paramref name="deltaSeconds"/> and says what is due.</summary>
        public LevelIntroStep Step(float deltaSeconds, PlanetCameraSettings settings)
        {
            if (!Active)
            {
                return LevelIntroStep.None;
            }

            _frames += System.Math.Min(System.Math.Max(0f, deltaSeconds), MaxStepSeconds) * settings.PanFramesPerSecond;
            if (!_descending)
            {
                if (_frames < settings.IntroHoldFrames)
                {
                    return LevelIntroStep.None;
                }

                _descending = true;
                _frames = 0f;
                return LevelIntroStep.Descend;
            }

            if (_frames < settings.IntroPausedFrames)
            {
                return LevelIntroStep.None;
            }

            Active = false;
            return LevelIntroStep.Release;
        }
    }
}
