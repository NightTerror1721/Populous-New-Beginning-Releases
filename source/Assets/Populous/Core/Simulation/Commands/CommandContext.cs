using Populous.Simulation.Events;
using Populous.Simulation.Session;

namespace Populous.Simulation.Commands
{
    /// <summary>What a command handler may touch while it runs.</summary>
    public readonly struct CommandContext
    {
        /// <summary>A context.</summary>
        public CommandContext(World world, long tick, CommandOrigin origin, ISimEventWriter events, bool cheatsAllowed,
            MatchSession session)
        {
            World = world;
            Tick = tick;
            Origin = origin;
            Events = events;
            CheatsAllowed = cheatsAllowed;
            Session = session;
        }

        /// <summary>The match state.</summary>
        public World World { get; }

        /// <summary>The tick the command applies at.</summary>
        public long Tick { get; }

        /// <summary>Who issued it.</summary>
        public CommandOrigin Origin { get; }

        /// <summary>Where to report what happened.</summary>
        public ISimEventWriter Events { get; }

        /// <summary>Whether cheat commands are accepted in this match.</summary>
        public bool CheatsAllowed { get; }

        /// <summary>The session, for <see cref="CommandScope.Session"/> commands; null inside the tick.</summary>
        public MatchSession Session { get; }
    }
}
