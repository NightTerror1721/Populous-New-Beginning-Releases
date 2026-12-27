using System;
using System.Collections.Generic;
using Populous.Core.Diagnostics;
using Populous.Core.Serialization;
using Populous.Simulation.Commands;
using Populous.Simulation.Diagnostics;
using Populous.Simulation.Events;

namespace Populous.Simulation.Loop
{
    /// <summary>
    /// Advances the world one tick at a time: the commands due at the tick (in their order), the systems in their fixed
    /// order, then the tick counter; last, the hash checkpoints of the attached timelines (F4.6). Nothing here reads a clock: how many ticks
    /// run per frame is the session's decision (F4.3). No try/catch around the systems: a bug throws, in tests too.
    /// </summary>
    public sealed class GameLoop
    {
        private readonly World _world;
        private readonly ISimSystem[] _systems;
        private readonly SimContext _context;
        private readonly CommandExecutor _commands;
        private readonly ISimEventWriter _events;
        private readonly List<HashTimeline> _timelines = new List<HashTimeline>();
        private ISystemTimer _timer;

        /// <summary>
        /// A loop over <paramref name="world"/> that applies <paramref name="commands"/> and runs <paramref name="systems"/>
        /// (copied: later changes to the list are ignored), writing events to <paramref name="events"/>.
        /// </summary>
        public GameLoop(World world, SimSystemList systems, CommandExecutor commands, ISimEventWriter events, ILog log)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            if (systems == null)
            {
                throw new ArgumentNullException(nameof(systems));
            }

            _systems = systems.Freeze();
            _context = new SimContext(world, events, log ?? throw new ArgumentNullException(nameof(log)));
        }

        /// <summary>Ticks completed (the world's counter).</summary>
        public long Tick => _world.Tick;

        /// <summary>Number of systems run each tick.</summary>
        public int SystemCount => _systems.Length;

        /// <summary>The name of the system at <paramref name="index"/> in run order (stats, debug panel).</summary>
        public string SystemName(int index) => _systems[index].Name;

        /// <summary>The system at <paramref name="index"/> in run order (tests, saves).</summary>
        public ISimSystem SystemAt(int index) => _systems[index];

        /// <summary>Records the state hash into <paramref name="timeline"/> after every tick on its period (tests, replays).</summary>
        public void AttachTimeline(HashTimeline timeline)
        {
            if (timeline == null)
            {
                throw new ArgumentNullException(nameof(timeline));
            }

            if (!_timelines.Contains(timeline))
            {
                _timelines.Add(timeline);
            }
        }

        /// <summary>Stops recording into <paramref name="timeline"/>.</summary>
        public void DetachTimeline(HashTimeline timeline) => _timelines.Remove(timeline);

        /// <summary>
        /// Times every tick and system with <paramref name="timer"/> from the next tick on (plan F18.1 P0); null stops
        /// timing. Measurement only: the timer never changes what a tick does.
        /// </summary>
        public void AttachTimer(ISystemTimer timer) => _timer = timer;

        /// <summary>Runs one tick. Allocation-free as long as the systems are.</summary>
        public void Step()
        {
            IsStepping = true;
            try
            {
                StepTick();
            }
            finally
            {
                IsStepping = false;
            }
        }

        /// <summary>True while <see cref="Step"/> runs: a save is only taken between ticks (plan F17.3 D9).</summary>
        public bool IsStepping { get; private set; }

        private void StepTick()
        {
            long tick = _world.Tick;
            ISystemTimer timer = _timer;
            timer?.BeginTick(tick);
            _context.Tick = tick;
            _commands.ApplyDue(_world, tick, _events);
            ISimSystem[] systems = _systems;
            if (timer == null)
            {
                for (int i = 0; i < systems.Length; i++)
                {
                    systems[i].Tick(_context);
                }
            }
            else
            {
                for (int i = 0; i < systems.Length; i++)
                {
                    timer.BeginSystem(i);
                    systems[i].Tick(_context);
                    timer.EndSystem(i);
                }
            }

            _world.AdvanceTick();
            timer?.EndTick(tick);
            if (_timelines.Count > 0)
            {
                Checkpoint();
            }
        }

        /// <summary>
        /// Writes the state of the systems that keep any between ticks (plan F17.3: those that implement
        /// <see cref="ISavedState"/>), each in a block under its name.
        /// </summary>
        internal void WriteState(StateWriter writer)
        {
            int count = 0;
            for (int i = 0; i < _systems.Length; i++)
            {
                if (_systems[i] is ISavedState)
                {
                    count++;
                }
            }

            writer.Add(count);
            for (int i = 0; i < _systems.Length; i++)
            {
                if (_systems[i] is ISavedState saved)
                {
                    writer.Add(_systems[i].Name);
                    writer.BeginBlock("system", 1);
                    saved.WriteState(writer);
                    writer.EndBlock();
                }
            }
        }

        /// <summary>Restores what <see cref="WriteState"/> wrote into the systems of the same names.</summary>
        internal void ReadState(StateReader reader)
        {
            int expected = 0;
            for (int i = 0; i < _systems.Length; i++)
            {
                if (_systems[i] is ISavedState)
                {
                    expected++;
                }
            }

            // Every system with state is restored exactly once: one left out would keep the new match's state. A save of
            // another build (hashes not verified) may lack a system added since (it keeps its built state) or have one
            // removed since (skipped).
            int count = reader.ReadCount(1 << 12);
            if (reader.VerifyHashes && count != expected)
            {
                throw new StateFormatException("the save has state for " + count + " systems, this match runs " + expected);
            }

            var restored = new bool[_systems.Length];
            for (int n = 0; n < count; n++)
            {
                string name = reader.ReadString(256);
                int found = -1;
                for (int i = 0; i < _systems.Length && found < 0; i++)
                {
                    if (_systems[i].Name == name && _systems[i] is ISavedState)
                    {
                        found = i;
                    }
                }

                if (found < 0 && !reader.VerifyHashes)
                {
                    reader.SkipBlock("system");
                    continue;
                }

                if (found < 0 || restored[found])
                {
                    throw new StateFormatException("the save's state for the system '" + name + "' does not match a system of this match, or comes twice");
                }

                restored[found] = true;
                reader.EnterBlock("system", 1);
                ((ISavedState)_systems[found]).ReadState(reader);
                reader.LeaveBlock();
            }
        }

        // The hash is computed once, and only when a timeline is due.
        private void Checkpoint()
        {
            long done = _world.Tick;
            bool computed = false;
            uint hash = 0;
            for (int i = 0; i < _timelines.Count; i++)
            {
                HashTimeline timeline = _timelines[i];
                if (!timeline.IsDue(done))
                {
                    continue;
                }

                if (!computed)
                {
                    hash = _world.ComputeHash();
                    computed = true;
                }

                timeline.Record(done, hash);
            }
        }
    }
}
