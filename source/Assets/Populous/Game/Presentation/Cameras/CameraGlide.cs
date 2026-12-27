namespace Populous.Presentation.Cameras
{
    /// <summary>How long the camera goes on after a key is released (the original's <i>Scroll Momentum</i>).</summary>
    public enum CameraGlide
    {
        /// <summary>It stops at once (Scroll Momentum off).</summary>
        None,

        /// <summary>The factor a frame at <see cref="PlanetCameraSettings.ShortGlideFrameRate"/>: the 1.5 on a fast screen.</summary>
        Short,

        /// <summary>The factor a frame at <see cref="PlanetCameraSettings.OriginalGlideFrameRate"/>: the original in its time.</summary>
        Original,
    }
}
