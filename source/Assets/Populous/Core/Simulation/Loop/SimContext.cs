using System;
using Populous.Core.Diagnostics;
using Populous.Simulation.Events;

namespace Populous.Simulation.Loop
{
    /// <summary>What a system gets each tick. One instance per match, reused by the loop: no allocation per tick.</summary>
    public sealed class SimContext
    {
        internal SimContext(World world, ISimEventWriter events, ILog log)
        {
            World = world ?? throw new ArgumentNullException(nameof(world));
            Events = events ?? throw new ArgumentNullException(nameof(events));
            Log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>The match state.</summary>
        public World World { get; }

        /// <summary>The tick being run: equal to <see cref="Simulation.World.Tick"/> before the loop counts it (0 is the first tick).</summary>
        public long Tick { get; internal set; }

        /// <summary>Where the tick's events go (stamped with <see cref="Tick"/> by whoever creates them).</summary>
        public ISimEventWriter Events { get; }

        /// <summary>Log of the match.</summary>
        public ILog Log { get; }
    }
}
