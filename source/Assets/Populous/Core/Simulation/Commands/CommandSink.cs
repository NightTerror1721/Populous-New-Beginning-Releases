using System;
using Populous.Simulation.Matches;
using Populous.Simulation.Session;

namespace Populous.Simulation.Commands
{
    /// <summary>
    /// The default <see cref="ICommandSink"/> of a match: gives each command its target tick (the next tick to run +
    /// the input delay, 0 locally; lockstep uses more, F20) and its sequence number per (tribe, source), then queues it
    /// or, for session commands, applies it to the <see cref="MatchSession"/> at once (a paused match runs no tick that
    /// could apply a "resume"). Allocation-free; the queue grows only if it is full.
    /// </summary>
    public sealed class CommandSink : ICommandSink
    {
        /// <summary>Largest blob one command may write.</summary>
        public const int MaxBlobBytes = 4096;

        private readonly Match _match;
        private readonly MatchSession _session;
        private readonly int _inputDelayTicks;
        private readonly byte[] _scratch = new byte[MaxBlobBytes];

        /// <summary>A sink into <paramref name="match"/>, whose session is <paramref name="session"/>.</summary>
        public CommandSink(Match match, MatchSession session, int inputDelayTicks = 0)
        {
            _match = match ?? throw new ArgumentNullException(nameof(match));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            if (inputDelayTicks < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(inputDelayTicks), inputDelayTicks, "the input delay is not negative");
            }

            _inputDelayTicks = inputDelayTicks;
        }

        /// <inheritdoc />
        public bool Submit<T>(in T command, CommandOrigin origin) where T : struct, ICommand =>
            SubmitAt(command, origin, _match.View.Tick + _inputDelayTicks);

        /// <summary>
        /// Like <see cref="Submit{T}"/> but for a given tick, at or after the next tick to run (scripted scenarios and
        /// tests that schedule ahead). False for a tick already run.
        /// </summary>
        public bool SubmitAt<T>(in T command, CommandOrigin origin, long tick) where T : struct, ICommand
        {
            CommandExecutor commands = _match.Commands;
            if (tick < _match.View.Tick)
            {
                return false;
            }

            if (!commands.Registry.TryGetKind<T>(out CommandKind kind) || (int)origin.Source >= CommandExecutor.SourceCount)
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
            uint sequence = commands.DirectSequences[slot]++;
            var record = new CommandRecord(tick, origin, sequence, kind, payload, 0, blob.Length);
            if (commands.Registry.GetHandler(kind).Scope == CommandScope.Session)
            {
                commands.ApplyNow(record, blob.Written, _match.World, _session, _match.Events);
            }
            else
            {
                commands.Queue.Insert(record, blob.Written);
            }

            return true;
        }
    }
}
