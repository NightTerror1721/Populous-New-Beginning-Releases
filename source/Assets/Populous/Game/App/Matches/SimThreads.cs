using System;
using System.Globalization;
using Populous.Core.Threading;

namespace Populous.App.Matches
{
    /// <summary>
    /// How many threads the simulation splits its hot systems over (plan F18.1 P7): <c>-populous-sim-threads N</c> on the command line
    /// (1 = everything on the simulation thread), else half the logical processors (the physical cores, roughly), from 1 to 8.
    /// Locomotion uses them only from <see cref="ParallelFromMovers"/> movers on (<c>-populous-sim-parallel-from N</c>), where they
    /// are faster than one thread. The match's result does not depend on either.
    /// </summary>
    public static class SimThreads
    {
        /// <summary>The command-line switch.</summary>
        public const string Argument = "-populous-sim-threads";

        /// <summary>The switch for the mover count from which the threads are used.</summary>
        public const string ParallelFromArgument = "-populous-sim-parallel-from";

        /// <summary>Most threads by default.</summary>
        public const int DefaultMax = 8;

        /// <summary>The thread count asked on the command line, or the default.</summary>
        public static int FromCommandLine() =>
            TryArgument(Argument, out int asked)
                ? Math.Max(1, Math.Min(WorkerPool.MaxThreads, asked))
                : Math.Max(1, Math.Min(DefaultMax, Environment.ProcessorCount / 2));

        /// <summary>Mover slots from which locomotion uses the threads: the command line's, or the simulation's default.</summary>
        public static int ParallelFromMovers =>
            TryArgument(ParallelFromArgument, out int asked) ? Math.Max(0, asked) : Populous.Simulation.Movement.LocomotionSystem.DefaultParallelFromMovers;

        private static bool TryArgument(string name, out int value)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            value = 0;
            return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>A worker pool of <see cref="FromCommandLine"/> threads, or null for one thread. The caller disposes it.</summary>
        public static WorkerPool Create()
        {
            int threads = FromCommandLine();
            return threads > 1 ? new WorkerPool(threads) : null;
        }
    }
}
