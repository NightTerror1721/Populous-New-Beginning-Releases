using System;
using Populous.Core.Diagnostics;

namespace Populous.Simulation.Commands
{
    /// <summary>
    /// The sink a match extension (the computer AI, scripts) uses from inside the tick: it only queues simulation-scope
    /// commands for the next tick (session commands such as pause are refused), with the same encoding and validation as
    /// <see cref="CommandSink"/>. Sequence numbers are its own per origin, so one origin must be fed by one sink only.
    /// </summary>
    internal sealed class QueuedCommandSink : ISequencedCommandSink
    {
        private readonly CommandExecutor _commands;
        private readonly World _world;
        private readonly ILog _log;
        private int _grows;
        private readonly byte[] _scratch = new byte[CommandSink.MaxBlobBytes];

        public QueuedCommandSink(CommandExecutor commands, World world, ILog log)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _grows = commands.Queue.GrowCount;
        }

        /// <inheritdoc />
        public bool Submit<T>(in T command, CommandOrigin origin) where T : struct, ICommand => Submit(command, origin, out _);

        /// <inheritdoc />
        public bool Submit<T>(in T command, CommandOrigin origin, out uint sequence) where T : struct, ICommand
        {
            sequence = 0;
            if (!_commands.Registry.TryGetKind<T>(out CommandKind kind) || (int)origin.Source >= CommandExecutor.SourceCount
                || _commands.Registry.GetHandler(kind).Scope != CommandScope.Simulation)
            {
                return false;
            }

            var payload = default(CommandPayload);
            var blob = new CommandBlobWriter(_scratch);
            T copy = command;
            copy.Write(ref payload, ref blob);
            if (blob.Overflowed)
            {
                return false;
            }

            int slot = (origin.Tribe.Raw * CommandExecutor.SourceCount) + (int)origin.Source;
            sequence = _commands.QueuedSequences[slot]++;

            // Queued for this tick: the queue already handed out this tick's records, so it is applied at the next one.
            CommandQueue queue = _commands.Queue;
            queue.Insert(new CommandRecord(_world.Tick, origin, sequence, kind, payload, 0, blob.Length), blob.Written);

            // Inserting inside the tick may grow the queue there (CommandQueue grows only at insert time): say so once per growth.
            if (queue.GrowCount != _grows)
            {
                _grows = queue.GrowCount;
                if (_log.IsEnabled(LogLevel.Warning))
                {
                    _log.Warning(LogCategories.Simulation, "Command queue grew inside tick " + _world.Tick + " (" + origin
                        + "): raise MatchFactory.QueueCapacity / QueueBlobBytes if this repeats.");
                }
            }

            return true;
        }
    }
}
