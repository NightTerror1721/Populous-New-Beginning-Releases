using System;
using Populous.Simulation.Commands;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Matches
{
    /// <summary>
    /// A running match: its world, its loop, its commands and the buffer of its events. Built
    /// by <see cref="MatchFactory"/>. How many ticks run per frame is decided outside, by the session (F4.3).
    /// </summary>
    public sealed class Match
    {
        private readonly GameLoop _loop;

        internal Match(MatchSetup setup, World world, GameLoop loop, CommandExecutor commands, SimEventBuffer events,
            EntitySpawnReport spawnReport)
        {
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Events = events ?? throw new ArgumentNullException(nameof(events));
            Setup = setup ?? throw new ArgumentNullException(nameof(setup));
            World = world ?? throw new ArgumentNullException(nameof(world));
            _loop = loop ?? throw new ArgumentNullException(nameof(loop));
            SpawnReport = spawnReport ?? throw new ArgumentNullException(nameof(spawnReport));
        }

        /// <summary>What the level's placements became when the match was created.</summary>
        public EntitySpawnReport SpawnReport { get; }

        /// <summary>What the match was built from.</summary>
        public MatchSetup Setup { get; }

        /// <summary>Read access for presentation, UI and tools.</summary>
        public IWorldView View => World;

        /// <summary>The loop (system names for stats; tests).</summary>
        public GameLoop Loop => _loop;

        /// <summary>Kinds, queue and listeners of the match's commands (submit through a <see cref="CommandSink"/>).</summary>
        public CommandExecutor Commands { get; }

        /// <summary>The events of the ticks run since the runner last cleared it.</summary>
        public SimEventBuffer Events { get; }

        /// <summary>Write access: tests and command handlers.</summary>
        internal World World { get; }

        /// <summary>The match's definition tables (unit, building and scenery stats by index), for presentation lookups.</summary>
        public MatchDefinitions Definitions => World.Entities.Definitions;

        /// <summary>Runs one tick.</summary>
        public void Step() => _loop.Step();

        /// <summary>The parts of the state hash, in hashing order (<see cref="ComputeHashParts"/>).</summary>
        public static System.Collections.Generic.IReadOnlyList<string> HashPartNames { get; } = Array.AsReadOnly(World.HashPartNames);

        /// <summary>
        /// Stores in <paramref name="prefixes"/> (length <see cref="HashPartNames"/>) the running state hash after each
        /// part; the last one is <see cref="IWorldView.ComputeHash"/>. Two runs that differ show the first part that differs
        /// (cross-backend determinism, plan F18.1 P2).
        /// </summary>
        public void ComputeHashParts(uint[] prefixes)
        {
            if (prefixes == null)
            {
                throw new ArgumentNullException(nameof(prefixes));
            }

            if (prefixes.Length != World.HashPartNames.Length)
            {
                throw new ArgumentException("one entry per hash part (" + World.HashPartNames.Length + ")", nameof(prefixes));
            }

            var hasher = new Core.Hashing.StateHasher(0);
            World.AppendTo(ref hasher, prefixes);
        }

        /// <summary>
        /// Times sections of the hot systems with <paramref name="probe"/> from the next tick on (plan F18.1 P0.5); null stops.
        /// Measurement only: the probe never changes what a tick does.
        /// </summary>
        public void AttachProbe(Diagnostics.ISimProbe probe) => World.Probe = probe;

        /// <summary>
        /// Lets the hot systems split their work over <paramref name="workers"/> from the next tick on (plan F18.1 P7); null runs
        /// everything on the calling thread. A system splits its work only from <paramref name="parallelFromMovers"/> movers on (fewer
        /// run faster on one thread). The state is the same either way. The pool stays the caller's: it is not disposed here, and must
        /// not run another loop while this match steps.
        /// </summary>
        public void AttachWorkers(Populous.Core.Threading.WorkerPool workers,
            int parallelFromMovers = Movement.LocomotionSystem.DefaultParallelFromMovers)
        {
            World.Workers = workers;
            World.ParallelFromMovers = Math.Max(0, parallelFromMovers);
        }
    }
}
