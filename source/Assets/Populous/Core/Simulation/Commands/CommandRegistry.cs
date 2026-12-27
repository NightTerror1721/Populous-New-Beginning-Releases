using System;
using System.Collections.Generic;

namespace Populous.Simulation.Commands
{
    /// <summary>
    /// Name ↔ kind ↔ handler ↔ command type, for one match: the standard set, then later phases and mods. Kinds are
    /// dense (1, 2, 3… in registration order); replays store names so they survive another order. Frozen before the
    /// first tick.
    /// </summary>
    public sealed class CommandRegistry
    {
        private readonly List<ICommandHandler> _handlers = new List<ICommandHandler>();
        private readonly Dictionary<Type, CommandKind> _byType = new Dictionary<Type, CommandKind>();
        private readonly Dictionary<string, CommandKind> _byName = new Dictionary<string, CommandKind>(StringComparer.Ordinal);

        /// <summary>Number of registered kinds.</summary>
        public int Count => _handlers.Count;

        /// <summary>True once <see cref="Freeze"/> was called.</summary>
        public bool IsFrozen { get; private set; }

        /// <summary>Registers <paramref name="handler"/> for commands of type <typeparamref name="T"/>.</summary>
        /// <exception cref="InvalidOperationException">The registry is frozen.</exception>
        /// <exception cref="ArgumentException">The name or the type is already registered, or the name is empty.</exception>
        public CommandKind Register<T>(CommandHandler<T> handler) where T : struct, ICommand
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            if (IsFrozen)
            {
                throw new InvalidOperationException("the command registry is frozen");
            }

            if (string.IsNullOrEmpty(handler.Name))
            {
                throw new ArgumentException("a command needs a name", nameof(handler));
            }

            if (_byName.ContainsKey(handler.Name))
            {
                throw new ArgumentException("a command named '" + handler.Name + "' is already registered", nameof(handler));
            }

            if (_byType.ContainsKey(typeof(T)))
            {
                throw new ArgumentException("command type " + typeof(T).Name + " is already registered", nameof(handler));
            }

            if (_handlers.Count >= ushort.MaxValue)
            {
                throw new InvalidOperationException("too many command kinds");
            }

            _handlers.Add(handler);
            var kind = new CommandKind((ushort)_handlers.Count);
            _byType.Add(typeof(T), kind);
            _byName.Add(handler.Name, kind);
            return kind;
        }

        /// <summary>The kind of command type <typeparamref name="T"/>, if registered. No allocation.</summary>
        public bool TryGetKind<T>(out CommandKind kind) where T : struct, ICommand => _byType.TryGetValue(typeof(T), out kind);

        /// <summary>The kind registered as <paramref name="name"/>.</summary>
        public bool TryGetKind(string name, out CommandKind kind)
        {
            if (name == null)
            {
                kind = default;
                return false;
            }

            return _byName.TryGetValue(name, out kind);
        }

        /// <summary>The handler of <paramref name="kind"/>, or null when unknown.</summary>
        public ICommandHandler GetHandler(CommandKind kind)
        {
            int index = kind.Value - 1;
            return index >= 0 && index < _handlers.Count ? _handlers[index] : null;
        }

        /// <summary>The name of <paramref name="kind"/>, or null when unknown.</summary>
        public string NameOf(CommandKind kind) => GetHandler(kind)?.Name;

        /// <summary>No more registrations (the match is about to start).</summary>
        public void Freeze() => IsFrozen = true;
    }
}
