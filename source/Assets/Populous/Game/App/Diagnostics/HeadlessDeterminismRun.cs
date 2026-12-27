using System;
using System.Globalization;
using System.IO;
using System.Text;
using Populous.App.Content;
using Populous.Core.Diagnostics;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Timing;
using Populous.Simulation.Commands;
using Populous.Simulation.Diagnostics;
using Populous.Simulation.Matches;
using Populous.Simulation.Session;
using UnityEngine;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// The player half of the determinism test (plan F4.6). A development player started with
    /// <c>-batchmode -nographics -populous-determinism &lt;level&gt; &lt;ticks&gt; &lt;seed&gt; &lt;out.txt&gt;</c> runs that level for
    /// that many ticks under <see cref="DeterminismScenario"/> (the same seed for the world and the scenario), writes
    /// one "tick hash" line per tick and quits (exit code 0, or 1 on any error). Two players on different platforms
    /// must write byte-identical files.
    /// </summary>
    public static class HeadlessDeterminismRun
    {
        /// <summary>The command-line switch.</summary>
        public const string Argument = "-populous-determinism";

        /// <summary>
        /// Optional switch: also writes <c>&lt;out&gt;.parts.txt</c>, the running hash after each part of the state
        /// (<see cref="Match.HashPartNames"/>) every tick, to find the first part where two backends differ (plan F18.1 P2).
        /// </summary>
        public const string PartsArgument = "-populous-determinism-parts";

        /// <summary>
        /// Optional switch with a tick: also writes <c>&lt;out&gt;.units.txt</c>, one line per live unit after every tick up to that one
        /// (<see cref="DeterminismUnitDump"/>).
        /// </summary>
        public const string UnitsArgument = "-populous-determinism-units";

        /// <summary>Commands per second of the scenario.</summary>
        public const int CommandsPerSecond = 12;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RunIfAsked()
        {
            if (!Debug.isDebugBuild)
            {
                return;
            }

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
                if (at + 4 >= args.Length)
                {
                    throw new ArgumentException("usage: " + Argument + " <level> <ticks> <seed> <out.txt>");
                }

                int ticks = int.Parse(args[at + 2], NumberStyles.None, CultureInfo.InvariantCulture);
                ulong seed = ulong.Parse(args[at + 3], NumberStyles.None, CultureInfo.InvariantCulture);
                bool parts = Array.IndexOf(args, PartsArgument) >= 0;
                int unitsAt = Array.IndexOf(args, UnitsArgument);
                if (unitsAt >= 0 && unitsAt + 1 >= args.Length)
                {
                    throw new ArgumentException("usage: " + UnitsArgument + " <last tick>");
                }

                int unitsTick = unitsAt >= 0 ? int.Parse(args[unitsAt + 1], NumberStyles.None, CultureInfo.InvariantCulture) : -1;
                var partsText = parts ? new StringBuilder(ticks * 9 * Match.HashPartNames.Count) : null;
                var unitsText = unitsTick >= 0 ? new StringBuilder() : null;
                string text = Run(BakedContentReader.ReadLevel(args[at + 1]), BakedContentReader.ReadDefinitions(), ticks, seed, log,
                    partsText, unitsTick, unitsText);
                File.WriteAllText(args[at + 4], text, new UTF8Encoding(false));
                if (partsText != null)
                {
                    File.WriteAllText(args[at + 4] + ".parts.txt", partsText.ToString(), new UTF8Encoding(false));
                }

                if (unitsText != null)
                {
                    File.WriteAllText(args[at + 4] + ".units.txt", unitsText.ToString(), new UTF8Encoding(false));
                }
                log.Info(LogCategories.App, "Determinism run: " + ticks + " ticks of " + args[at + 1] + " written to " + args[at + 4]);
                exitCode = 0;
            }
            catch (Exception exception)
            {
                log.Error(LogCategories.App, "Determinism run failed: " + exception);
            }

            Application.Quit(exitCode);
        }

        /// <summary>Runs <paramref name="level"/> and returns the "tick hash" lines (LF, hashes as 8 hex digits).</summary>
        public static string Run(LevelDefinition level, GameDefinitions definitions, int ticks, ulong seed, ILog log) =>
            Run(level, definitions, ticks, seed, log, null, -1, null);

        /// <summary>
        /// <see cref="Run(LevelDefinition, GameDefinitions, int, ulong, ILog)"/>; with <paramref name="parts"/>, also appends
        /// a header with the part names and one line per tick with the running hash after each part; with
        /// <paramref name="units"/>, the unit dump after every tick up to <paramref name="unitsTick"/>.
        /// </summary>
        public static string Run(LevelDefinition level, GameDefinitions definitions, int ticks, ulong seed, ILog log,
            StringBuilder parts, int unitsTick, StringBuilder units)
        {
            if (ticks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(ticks), ticks, "at least one tick");
            }

            Match match = MatchFactory.Create(new MatchSetup(level, definitions, seed, TickRate.Default, true), log);
            var sink = new CommandSink(match, new MatchSession(match, new TickScheduler(TickRate.Default)));
            var scenario = new DeterminismScenario(seed, CommandsPerSecond);
            var lines = new StringBuilder(ticks * 16);
            uint[] prefixes = null;
            if (parts != null)
            {
                prefixes = new uint[Match.HashPartNames.Count];
                parts.Append("tick ").Append(string.Join(" ", Match.HashPartNames)).Append('\n');
            }

            for (int tick = 0; tick < ticks; tick++)
            {
                scenario.SubmitFor(tick, sink, match.View.Map.Metrics);
                match.Step();
                lines.Append(match.View.Tick.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(match.View.ComputeHash().ToString("x8", CultureInfo.InvariantCulture)).Append('\n');
                if (prefixes != null)
                {
                    match.ComputeHashParts(prefixes);
                    parts.Append(match.View.Tick.ToString(CultureInfo.InvariantCulture));
                    for (int i = 0; i < prefixes.Length; i++)
                    {
                        parts.Append(' ').Append(prefixes[i].ToString("x8", CultureInfo.InvariantCulture));
                    }

                    parts.Append('\n');
                }

                if (units != null && match.View.Tick <= unitsTick)
                {
                    DeterminismUnitDump.AppendTo(units, match.View);
                }
            }

            return lines.ToString();
        }
    }
}
