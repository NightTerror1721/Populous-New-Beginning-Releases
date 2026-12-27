using System;
using Populous.Core.Diagnostics;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// The events of the ticks run since the last <see cref="Clear"/> (one frame's worth). Preallocated; when full it
    /// grows by doubling and logs a warning, it never drops an event (a lost event would desynchronise the views from
    /// the world, plan F4 Q8). Emitting within capacity allocates nothing.
    /// </summary>
    public sealed class SimEventBuffer : ISimEventWriter
    {
        /// <summary>Default capacity: a quiet tick emits 0–2 events; a match sizes it from its entity capacities (MatchFactory.EventCapacity).</summary>
        public const int DefaultCapacity = 256;

        private readonly ILog _log;
        private SimEvent[] _events;
        private int _count;

        /// <summary>A buffer for <paramref name="initialCapacity"/> events.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="initialCapacity"/> is less than 1.</exception>
        public SimEventBuffer(int initialCapacity, ILog log)
        {
            if (initialCapacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity), initialCapacity, "the capacity is at least 1");
            }

            _log = log ?? throw new ArgumentNullException(nameof(log));
            _events = new SimEvent[initialCapacity];
        }

        /// <summary>The events emitted since the last <see cref="Clear"/>, in order.</summary>
        public ReadOnlySpan<SimEvent> Events => new ReadOnlySpan<SimEvent>(_events, 0, _count);

        /// <summary>Number of events held.</summary>
        public int Count => _count;

        /// <summary>Current capacity.</summary>
        public int Capacity => _events.Length;

        /// <summary>How many times the buffer had to grow (tests, debug panel).</summary>
        public int GrowCount { get; private set; }

        /// <inheritdoc />
        public void Emit(in SimEvent simEvent)
        {
            if (_count == _events.Length)
            {
                Grow();
            }

            _events[_count++] = simEvent;
        }

        /// <summary>Forgets every event (the runner, after the listeners saw them).</summary>
        public void Clear() => _count = 0;

        private void Grow()
        {
            var bigger = new SimEvent[_events.Length * 2];
            Array.Copy(_events, bigger, _count);
            _events = bigger;
            GrowCount++;
            _log.Warning(LogCategories.Simulation, "event buffer full: grown to " + bigger.Length + " events");
        }
    }
}
