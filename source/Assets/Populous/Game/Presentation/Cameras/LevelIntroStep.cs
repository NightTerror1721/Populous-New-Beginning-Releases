namespace Populous.Presentation.Cameras
{
    /// <summary>What the level intro asks for this frame (<see cref="LevelIntro"/>).</summary>
    public enum LevelIntroStep
    {
        /// <summary>Nothing new.</summary>
        None = 0,

        /// <summary>Turn the globe to the start and go down there.</summary>
        Descend = 1,

        /// <summary>Let the game run again; the intro is over (the descent goes on by itself).</summary>
        Release = 2,
    }
}
