using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Populous.App.Content;
using Populous.Core.Diagnostics;
using Populous.Core.Spatial;
using Populous.Data.Timing;
using Populous.Simulation.Diagnostics;
using UnityEngine;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// The headless benchmark of a player (plan F18.1 P0). A player started with
    /// <c>-batchmode -nographics -populous-bench &lt;units&gt; &lt;size&gt; &lt;seed&gt; &lt;out.csv&gt;</c> plays the
    /// benchmark match (<see cref="StressRun"/>) without drawing, writes its <see cref="BenchmarkReport"/> and quits
    /// (exit code 0, or 1 on any error). Works in development and release players alike.
    /// </summary>
    public static class BenchmarkRun
    {
        /// <summary>The command-line switch.</summary>
        public const string Argument = "-populous-bench";

        /// <summary>Default folder of the CSVs, under the user's profile.</summary>
        public static string DefaultFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".Populous", "bench");

        /// <summary>"mono" or "il2cpp", the scripting backend of this build.</summary>
        public static string Backend =>
#if ENABLE_IL2CPP
            "il2cpp";
#else
            "mono";
#endif

        /// <summary>"editor", "development" or "release".</summary>
        public static string Build => Application.isEditor ? "editor" : UnityEngine.Debug.isDebugBuild ? "development" : "release";

        /// <summary>A file name for a run of <paramref name="units"/> on a <paramref name="size"/> map, stamped with the local time.</summary>
        public static string FileName(int units, MapSize size) =>
            "bench-" + (int)size + "-" + units + "-" + Backend + "-" + Build + "-" +
            DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".csv";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RunIfAsked()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, Argument);
            if (at < 0)
            {
                return;
            }

            var log = new UnityLog(LogLevel.Info);
            int exitCode = 1;
            try
            {
                if (at + 3 >= args.Length)
                {
                    throw new ArgumentException("usage: " + Argument + " <units> <size 64|128|256|512> <seed> [out.csv]");
                }

                int units = int.Parse(args[at + 1], NumberStyles.None, CultureInfo.InvariantCulture);
                var size = (MapSize)int.Parse(args[at + 2], NumberStyles.None, CultureInfo.InvariantCulture);
                ulong seed = ulong.Parse(args[at + 3], NumberStyles.None, CultureInfo.InvariantCulture);
                string output = at + 4 < args.Length && !args[at + 4].StartsWith("-", StringComparison.Ordinal)
                    ? args[at + 4]
                    : Path.Combine(DefaultFolder, FileName(units, size));
                string file = RunToFile(new StressSpec(size, units, seed: seed), output, log);
                log.Info(LogCategories.App, "Benchmark written to " + file);
                exitCode = 0;
            }
            catch (Exception exception)
            {
                log.Error(LogCategories.App, "Benchmark failed: " + exception);
            }

            Application.Quit(exitCode);
        }

        /// <summary>Runs <paramref name="spec"/> on the default timeline and writes its CSV to <paramref name="path"/>; returns the path.</summary>
        public static string RunToFile(StressSpec spec, string path, ILog log)
        {
            StressRunResult result;
            using (Populous.Core.Threading.WorkerPool workers = Populous.App.Matches.SimThreads.Create())
            {
                result = StressRun.Run(spec, new StressTimeline(TickRate.Default.TicksPerSecond), BakedContentReader.ReadDefinitions(), log, null,
                    workers, Populous.App.Matches.SimThreads.ParallelFromMovers);
            }

            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            File.WriteAllText(path, BenchmarkReport.ToCsv(result, Backend, Build, Stopwatch.Frequency), new UTF8Encoding(false));
            log.Info(LogCategories.App, "Benchmark " + result.Scenario.Level.Id + ": " + result.UnitsCreated + " units, "
                + result.PlacementsSkipped + " placements skipped, " + result.CommandsSubmitted + " commands ("
                + result.CommandsRefused + " refused, " + result.CommandsRejected + " rejected), hash " + result.FinalHash.ToString("x8", CultureInfo.InvariantCulture) + ", " + result.WallSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s, "
                + Populous.App.Matches.SimThreads.FromCommandLine() + " sim threads");
            return path;
        }
    }
}
