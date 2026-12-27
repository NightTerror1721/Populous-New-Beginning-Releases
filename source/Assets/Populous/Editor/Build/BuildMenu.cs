using System;
using Populous.App.Diagnostics;
using Populous.Core.Diagnostics;
using UnityEditor;

namespace Populous.Editor.Build
{
    /// <summary>
    /// Menu items <c>Populous/Build/…</c> and the command-line entry point.
    /// Menu builds are release players (the developer console works in release too): a development player opens the
    /// Unity player connection, a network listener that makes Windows Firewall ask for access on every new build folder.
    /// The <c>(Development, profiler)</c> items make development players for the profiler and the editor's player
    /// connection. The command line builds release players unless <c>-development</c> is passed.
    /// <para>
    /// Linux IL2CPP needs the editor's active target to be Linux: the sysroot and toolchain packages register their
    /// classes only under <c>UNITY_STANDALONE_LINUX_API</c>, which Unity defines for that target alone, and switching
    /// inside <c>BuildPlayer</c> does not recompile (plan F18.1 P2). A Linux menu item started on another target
    /// switches to Linux, resumes after the domain reload (<see cref="ResumeLinuxBuild"/>), then switches back.
    /// From the command line, pass <c>-buildTarget Linux64</c> for the Linux player.
    /// </para>
    /// </summary>
    internal static class BuildMenu
    {
        private const string DevelopmentArgument = "-development";

        [MenuItem("Populous/Build/Windows x64")]
        private static void BuildWindows() => NewBuilder().Build(BuildTargets.Windows, false);

        [MenuItem("Populous/Build/Linux x64")]
        private static void BuildLinux() => OnLinux(LinuxPlayer);

        [MenuItem("Populous/Build/Windows x64 (Development, profiler)")]
        private static void BuildWindowsDevelopment() => NewBuilder().Build(BuildTargets.Windows, true);

        [MenuItem("Populous/Build/Linux x64 (Development, profiler)")]
        private static void BuildLinuxDevelopment() => OnLinux(LinuxPlayerDevelopment);

        [MenuItem("Populous/Build/To share/Windows x64 (needs the player's own original)")]
        private static void BuildWindowsShareable() => NewShareable().Build(BuildTargets.ShareableWindows);

        [MenuItem("Populous/Build/To share/Linux x64 (needs the player's own original)")]
        private static void BuildLinuxShareable() => OnLinux(LinuxShareable);

        /// <summary>The level viewer scene: the builds below start in it (the build profile starts in Boot).</summary>
        private static readonly string[] LevelViewerScenes = { "Assets/Populous/Game/App/Scenes/LevelViewer.unity" };

        [MenuItem("Populous/Build/Windows x64 (Level Viewer)")]
        private static void BuildWindowsLevelViewer() => NewBuilder().Build(BuildTargets.Windows, false, LevelViewerScenes);

        [MenuItem("Populous/Build/Linux x64 (Level Viewer)")]
        private static void BuildLinuxLevelViewer() => OnLinux(LinuxLevelViewer);

        private const string ComparisonFolder = "Builds/Compare/";

        [MenuItem("Populous/Build/Backend comparison/Windows x64 Level Viewer (Mono, IL2CPP; development, release)")]
        private static void BuildWindowsComparison() => BuildComparison(BuildTargets.Windows, "PopulousNewBeginning.exe");

        [MenuItem("Populous/Build/Backend comparison/Linux x64 Level Viewer (Mono, IL2CPP; development, release)")]
        private static void BuildLinuxComparison() => OnLinux(LinuxComparison);

        /// <summary>
        /// The four level-viewer players of the backend comparison (plan F18.1 P2), in
        /// <c>Builds/Compare/&lt;platform&gt;-&lt;mono|il2cpp&gt;-&lt;development|release&gt;/</c>: development players run
        /// <c>-populous-determinism</c>, release players <c>-populous-bench</c>.
        /// </summary>
        private static bool BuildComparison(in BuildTargetInfo platform, string executable)
        {
            PlayerBuilder builder = NewBuilder();
            bool succeeded = true;
            foreach (ScriptingImplementation backend in new[] { ScriptingImplementation.Mono2x, ScriptingImplementation.IL2CPP })
            {
                foreach (bool development in new[] { true, false })
                {
                    string folder = platform.Name + "-" + (backend == ScriptingImplementation.IL2CPP ? "il2cpp" : "mono") + "-"
                        + (development ? "development" : "release");
                    var target = new BuildTargetInfo(platform.Name, platform.Target, ComparisonFolder + folder + "/" + executable);
                    succeeded &= builder.Build(in target, development, LevelViewerScenes, backend);
                }
            }

            return succeeded;
        }

        [MenuItem("Populous/Build/All")]
        private static void BuildAll()
        {
            NewBuilder().Build(BuildTargets.Windows, false);
            OnLinux(LinuxPlayer);
        }

        /// <summary>
        /// <c>Unity -batchmode -quit -projectPath . -executeMethod Populous.Editor.Build.BuildMenu.BuildAllFromCommandLine [-development]</c>.
        /// Exits with code 1 if any build fails.
        /// </summary>
        public static void BuildAllFromCommandLine()
        {
            bool development = Array.IndexOf(Environment.GetCommandLineArgs(), DevelopmentArgument) >= 0;
            bool succeeded = BuildEvery(development);
            if (UnityEngine.Application.isBatchMode)
            {
                EditorApplication.Exit(succeeded ? 0 : 1);
            }
        }

        private static bool BuildEvery(bool development)
        {
            PlayerBuilder builder = NewBuilder();
            bool succeeded = true;
            foreach (BuildTargetInfo target in BuildTargets.All)
            {
                succeeded &= builder.Build(target, development);
            }
            return succeeded;
        }

        private static PlayerBuilder NewBuilder() => new PlayerBuilder(new UnityLog(LogLevel.Info));

        private static ShareableBuild NewShareable() => new ShareableBuild(new UnityLog(LogLevel.Info));

        private const string LinuxPlayer = "player";
        private const string LinuxShareable = "shareable";
        private const string LinuxPlayerDevelopment = "player-development";
        private const string LinuxLevelViewer = "level-viewer";
        private const string LinuxComparison = "comparison";
        private const string AddressablesReport = "BuildReportWindow";
        private const string PendingLinuxKey = "Populous.Build.PendingLinux";
        private const string ReturnTargetKey = "Populous.Build.ReturnTarget";

        // Addressables opens this window after every build. Left open, it is not drawn yet when the build after the recompile
        // hands it the new report, and its error stops that build.
        private static void CloseAddressablesReport()
        {
            foreach (EditorWindow window in UnityEngine.Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (window.GetType().Name == AddressablesReport)
                {
                    window.Close();
                }
            }
        }

        // Runs a Linux build now if the editor is on Linux; otherwise remembers it, switches to Linux and lets
        // ResumeLinuxBuild run it after the recompile.
        private static void OnLinux(string build)
        {
            BuildTarget active = EditorUserBuildSettings.activeBuildTarget;
            if (active == BuildTarget.StandaloneLinux64)
            {
                RunLinux(build);
                return;
            }

            CloseAddressablesReport();
            SessionState.SetString(PendingLinuxKey, build);
            SessionState.SetInt(ReturnTargetKey, (int)active);
            new UnityLog(LogLevel.Info).Info(LogCategories.Editor,
                "Linux build: switching the editor to Linux first; the build starts after the recompile");
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64))
            {
                SessionState.EraseString(PendingLinuxKey);
                SessionState.EraseInt(ReturnTargetKey);
                new UnityLog(LogLevel.Info).Error(LogCategories.Editor, "Linux build: could not switch the editor to Linux");
            }
        }

        [InitializeOnLoadMethod]
        private static void ResumeLinuxBuild()
        {
            string build = SessionState.GetString(PendingLinuxKey, string.Empty);
            if (build.Length == 0 || EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneLinux64)
            {
                return;
            }

            SessionState.EraseString(PendingLinuxKey);
            EditorApplication.delayCall += () =>
            {
                RunLinux(build);
                int back = SessionState.GetInt(ReturnTargetKey, -1);
                SessionState.EraseInt(ReturnTargetKey);
                if (back >= 0)
                {
                    var target = (BuildTarget)back;
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(target), target);
                }
            };
        }

        private static void RunLinux(string build)
        {
            switch (build)
            {
                case LinuxLevelViewer:
                    NewBuilder().Build(BuildTargets.Linux, false, LevelViewerScenes);
                    break;
                case LinuxComparison:
                    BuildComparison(BuildTargets.Linux, "PopulousNewBeginning.x86_64");
                    break;
                case LinuxShareable:
                    NewShareable().Build(BuildTargets.ShareableLinux);
                    break;
                case LinuxPlayerDevelopment:
                    NewBuilder().Build(BuildTargets.Linux, true);
                    break;
                default:
                    NewBuilder().Build(BuildTargets.Linux, false);
                    break;
            }
        }
    }
}
