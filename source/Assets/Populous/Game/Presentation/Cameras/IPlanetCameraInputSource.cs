namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// Where <see cref="PlanetCamera"/> takes its keyboard and mouse from each frame (plan F6.1). The Input layer fills
    /// it from the control map; tools and tests can give their own, or none to drive the camera with
    /// <see cref="PlanetCamera.Step"/>.
    /// </summary>
    public interface IPlanetCameraInputSource
    {
        /// <summary>The keys, pointer and wheel this frame; false when there is no input to read (the camera stays).</summary>
        bool TryRead(out PlanetCameraInputSnapshot input);
    }
}
