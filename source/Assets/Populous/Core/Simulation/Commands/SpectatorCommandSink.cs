using System;

namespace Populous.Simulation.Commands
{
    /// <summary>
    /// The sink of a spectator's input (an all-AI match watched in the viewer): passes on only what cannot change the
    /// game, the session commands (pause, speed, step) and the selection commands (<c>selection.*</c>, so units can be
    /// picked and inspected); every other command is dropped and answers false. Allocation-free.
    /// </summary>
    public sealed class SpectatorCommandSink : ICommandSink
    {
        /// <summary>Name prefix of the selection commands.</summary>
        public const string SelectionPrefix = "selection.";

        private readonly ICommandSink _inner;
        private readonly CommandRegistry _registry;

        /// <summary>Filters <paramref name="inner"/>, whose commands are registered in <paramref name="registry"/>.</summary>
        public SpectatorCommandSink(ICommandSink inner, CommandRegistry registry)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        /// <summary>True when a spectator may submit commands of type <typeparamref name="T"/>.</summary>
        public bool Allows<T>() where T : struct, ICommand
        {
            if (!_registry.TryGetKind<T>(out CommandKind kind))
            {
                return false;
            }

            ICommandHandler handler = _registry.GetHandler(kind);
            return handler != null && (handler.Scope == CommandScope.Session
                || (handler.Name != null && handler.Name.StartsWith(SelectionPrefix, StringComparison.Ordinal)));
        }

        /// <inheritdoc />
        public bool Submit<T>(in T command, CommandOrigin origin) where T : struct, ICommand =>
            Allows<T>() && _inner.Submit(command, origin);
    }
}
