using UnityEditor;

namespace Populous.Editor.Build
{
    /// <summary>The platforms Populous: New Beginning is built for.</summary>
    internal static class BuildTargets
    {
        public static readonly BuildTargetInfo Windows =
            new BuildTargetInfo("Windows", BuildTarget.StandaloneWindows64, "Builds/Windows/PopulousNewBeginning.exe");

        public static readonly BuildTargetInfo Linux =
            new BuildTargetInfo("Linux", BuildTarget.StandaloneLinux64, "Builds/Linux/PopulousNewBeginning.x86_64");

        /// <summary>Windows, to give to others (<see cref="ShareableBuild"/>).</summary>
        public static readonly BuildTargetInfo ShareableWindows =
            new BuildTargetInfo("Windows", BuildTarget.StandaloneWindows64, "Builds/Shareable/Windows/PopulousNewBeginning.exe");

        /// <summary>Linux, to give to others (<see cref="ShareableBuild"/>).</summary>
        public static readonly BuildTargetInfo ShareableLinux =
            new BuildTargetInfo("Linux", BuildTarget.StandaloneLinux64, "Builds/Shareable/Linux/PopulousNewBeginning.x86_64");

        /// <summary>The personal builds.</summary>
        public static readonly BuildTargetInfo[] All = { Windows, Linux };
    }
}
