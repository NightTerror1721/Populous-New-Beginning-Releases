using System;
using Populous.Core.Diagnostics;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Matches
{
    /// <summary>What a <see cref="IMatchExtension"/> receives when the match is created (plan F15.2).</summary>
    public sealed class MatchExtensionContext
    {
        private readonly SimSystemList _systems;
        private readonly ExtensionDebugTargets _debugTargets;

        internal MatchExtensionContext(MatchSetup setup, IWorldView view, SimEventBuffer events, ISequencedCommandSink commands,
            SimSystemList systems, ILog log, ExtensionDebugTargets debugTargets = null, Visibility.IFogCheats fogCheats = null)
        {
            FogCheats = fogCheats;
            _debugTargets = debugTargets;
            Log = log ?? throw new ArgumentNullException(nameof(log));
            Setup = setup ?? throw new ArgumentNullException(nameof(setup));
            View = view ?? throw new ArgumentNullException(nameof(view));
            Events = events ?? throw new ArgumentNullException(nameof(events));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _systems = systems ?? throw new ArgumentNullException(nameof(systems));
        }

        /// <summary>The fog of war's cheats (plan F13.12): an extension's systems may set them in the tick; null in tests without a match.</summary>
        public Visibility.IFogCheats FogCheats { get; }

        /// <summary>The level, definitions, seed and options of the match.</summary>
        public MatchSetup Setup { get; }

        /// <summary>Read-only view of the world.</summary>
        public IWorldView View { get; }

        /// <summary>
        /// The match's event buffer (read only: never clear it). Its owner clears it between frames, so a system must only rely
        /// on the events of the current tick, which are its tail while the tick runs.
        /// </summary>
        public SimEventBuffer Events { get; }

        /// <summary>Queues simulation commands for the next tick, with the same validation as a player's.</summary>
        public ISequencedCommandSink Commands { get; }

        /// <summary>The match's log.</summary>
        public ILog Log { get; }

        /// <summary>Appends a system after the standard ones (and after the systems of earlier extensions).</summary>
        public void AddSystem(ISimSystem system) => _systems.Add(system);

        /// <summary>
        /// Registers <paramref name="target"/> as <paramref name="id"/> for the <c>debug.extension</c> cheat (the developer
        /// console's changes to this extension). Ignored when the match was built without targets.
        /// </summary>
        public void AddDebugTarget(ushort id, IExtensionDebugTarget target) => _debugTargets?.Register(id, target);
    }
}
