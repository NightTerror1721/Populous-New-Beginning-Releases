using UnityEditor;

namespace Populous.Editor.Build
{
    /// <summary>One platform we ship, as data.</summary>
    internal readonly struct BuildTargetInfo
    {
        /// <summary>Name for menus and logs ("Windows", "Linux").</summary>
        public readonly string Name;

        public readonly BuildTarget Target;

        /// <summary>Player executable, relative to the project folder.</summary>
        public readonly string OutputPath;

        public BuildTargetInfo(string name, BuildTarget target, string outputPath)
        {
            Name = name;
            Target = target;
            OutputPath = outputPath;
        }
    }
}
