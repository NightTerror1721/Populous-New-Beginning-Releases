using System.Globalization;
using System.IO;
using System.Linq;
using Populous.Core.Diagnostics;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Populous.Editor.Build
{
    /// <summary>Builds one target with the enabled scenes of the build profile, always with the same options.</summary>
    internal sealed class PlayerBuilder
    {
        // The flavour of the last build: Unity keeps built scenes and would give one flavour's to the other.
        private const string FlavourFile = "Library/PopulousLastFlavour.txt";

        private readonly ILog _log;

        public PlayerBuilder(ILog log)
        {
            _log = log;
        }

        /// <summary>Unity's report of the last build, or null.</summary>
        public BuildReport LastReport { get; private set; }

        /// <summary>Builds <paramref name="target"/> without the original (only <see cref="ShareableBuild"/> calls it). Returns true when it succeeded.</summary>
        public bool BuildShareable(in BuildTargetInfo target) => BuildWithProjectBackend(in target, false, EnabledScenes(), true);

        /// <summary>Builds <paramref name="target"/>. Returns true when the build succeeded.</summary>
        /// <param name="target">Platform and output path.</param>
        /// <param name="development">Development build: enables the developer console and the profiler connection.</param>
        public bool Build(in BuildTargetInfo target, bool development) =>
            Build(in target, development, EnabledScenes());

        /// <summary>Builds <paramref name="target"/> with <paramref name="scenes"/> (the first one starts). Returns true when the build succeeded.</summary>
        public bool Build(in BuildTargetInfo target, bool development, string[] scenes) => Build(in target, development, scenes, null);

        /// <summary>
        /// Builds <paramref name="target"/> with <paramref name="scenes"/> and, when <paramref name="backend"/> is given, that
        /// scripting backend instead of the project's (IL2CPP, plan F18.1 P2); the project setting is restored afterwards.
        /// Returns true when the build succeeded.
        /// </summary>
        public bool Build(in BuildTargetInfo target, bool development, string[] scenes, ScriptingImplementation? backend)
        {
            if (backend == null)
            {
                return BuildWithProjectBackend(in target, development, scenes);
            }

            ScriptingImplementation previous = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, backend.Value);
            try
            {
                return BuildWithProjectBackend(in target, development, scenes);
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, previous);
            }
        }

        private static string[] EnabledScenes() => EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();

        private bool BuildWithProjectBackend(in BuildTargetInfo target, bool development, string[] scenes, bool shareable = false)
        {
            if (scenes.Length == 0)
            {
                _log.Error(LogCategories.Editor, "Build " + target.Name + ": no enabled scenes in the build profile");
                return false;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = target.OutputPath,
                target = target.Target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target.Target),
                options = development ? BuildOptions.Development : BuildOptions.None,
            };
            string flavour = shareable ? "shareable" : "personal";
            if (shareable)
            {
                options.extraScriptingDefines = new[] { ShareableBuild.Define };
            }

            // Always clean for the shareable one: the report of an incremental build lists only what it made again.
            if (shareable || (File.Exists(FlavourFile) ? File.ReadAllText(FlavourFile) : "personal") != flavour)
            {
                options.options |= BuildOptions.CleanBuildCache;
            }

            // Until it ends well nobody knows whose scenes Unity keeps: the next one is clean, whatever it is.
            File.WriteAllText(FlavourFile, "unknown");

            _log.Info(LogCategories.Editor, "Build " + target.Name + (shareable ? " (shareable)" : "") + (development ? " (development)" : "") + ", "
                + PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) + " started");

            // BuildPlayer switches the editor to the target platform and leaves it there; switch back afterwards
            // so building Linux from the menu does not leave a Windows editor on the Linux platform.
            BuildTarget previousTarget = EditorUserBuildSettings.activeBuildTarget;
            BuildTargetGroup previousGroup = BuildPipeline.GetBuildTargetGroup(previousTarget);
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                if (EditorUserBuildSettings.activeBuildTarget != previousTarget)
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(previousGroup, previousTarget);
                }
            }
            LastReport = report;
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                File.WriteAllText(FlavourFile, flavour);
                _log.Info(LogCategories.Editor,
                    "Build " + target.Name + " succeeded: " + target.OutputPath + ", "
                    + (summary.totalSize / (1024 * 1024)) + " MB in "
                    + summary.totalTime.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
                return true;
            }

            _log.Error(LogCategories.Editor,
                "Build " + target.Name + " " + summary.result + " with " + summary.totalErrors + " error(s)");
            foreach (BuildStep step in report.steps)
            {
                foreach (BuildStepMessage message in step.messages)
                {
                    if (message.type == UnityEngine.LogType.Error || message.type == UnityEngine.LogType.Exception)
                    {
                        _log.Error(LogCategories.Editor, step.name + ": " + message.content);
                    }
                }
            }
            return false;
        }
    }
}
