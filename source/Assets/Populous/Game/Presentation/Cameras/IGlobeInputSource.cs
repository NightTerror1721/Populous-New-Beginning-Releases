namespace Populous.Presentation.Cameras
{
    /// <summary>Where <see cref="WorldViewMode"/> reads its input from (implemented by the Input layer).</summary>
    public interface IGlobeInputSource
    {
        /// <summary>This frame's input.</summary>
        GlobeInputSnapshot Read();
    }
}
