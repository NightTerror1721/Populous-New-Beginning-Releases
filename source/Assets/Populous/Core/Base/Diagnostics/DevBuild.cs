namespace Populous.Core.Diagnostics
{
    /// <summary>
    /// True in the Unity editor and in development builds, false in release players (first-release plan Q1, key map K6):
    /// the one check the debug keys, the cheats and the developer console share. Decided when the assembly is compiled
    /// (<c>UNITY_EDITOR</c> / <c>DEVELOPMENT_BUILD</c>), so it costs nothing to read.
    /// </summary>
    public static class DevBuild
    {
        /// <summary>The developer tools are on (a property, not a constant: no unreachable-code warnings at the callers).</summary>
        public static bool Enabled { get; } =
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            true;
#else
            false;
#endif
    }
}
