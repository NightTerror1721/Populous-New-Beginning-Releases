using System;
using QFSW.QC;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// The drawn benchmark in the developer console (plan F18.1 P0): <c>bench.run &lt;units&gt; [size] [seed]</c> starts it
    /// in the viewer, <c>bench.stop</c> aborts it; <c>bench.peoplejobs</c> switches the people's Burst jobs (P6). The viewer does the work through the callbacks it passes.
    /// </summary>
    public sealed class BenchmarkConsoleCommands
    {
        private readonly Func<int, int, ulong, string> _run;
        private readonly Func<string> _stop;
        private readonly Func<bool, string> _peopleJobs;

        /// <summary>
        /// Commands that call <paramref name="run"/> (units, size, seed → message), <paramref name="stop"/> and
        /// <paramref name="peopleJobs"/> (on or off → message).
        /// </summary>
        public BenchmarkConsoleCommands(Func<int, int, ulong, string> run, Func<string> stop, Func<bool, string> peopleJobs)
        {
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _stop = stop ?? throw new ArgumentNullException(nameof(stop));
            _peopleJobs = peopleJobs ?? throw new ArgumentNullException(nameof(peopleJobs));
        }

        /// <summary>Draws the people with the Burst jobs (on, the default) or by refreshing each view (off, the reference).</summary>
        [Command("bench.peoplejobs", "Draws the people with Burst jobs (true, default) or view by view (false) to compare", MonoTargetType.Registry)]
        public string PeopleJobs(bool on) => _peopleJobs(on);

        /// <summary>Starts the drawn benchmark.</summary>
        [Command("bench.run", "Plays the benchmark match drawn (units, map size 64/128/256/512, seed) and writes its CSVs to ~/.Populous/bench", MonoTargetType.Registry)]
        public string Run(int units, int size = 256, ulong seed = 1) => _run(units, size, seed);

        /// <summary>Aborts the drawn benchmark.</summary>
        [Command("bench.stop", "Aborts the drawn benchmark without writing its CSVs", MonoTargetType.Registry)]
        public string Stop() => _stop();
    }
}
