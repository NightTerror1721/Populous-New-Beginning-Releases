using System;
using System.Collections.Generic;
using Populous.Core.Serialization;
using Populous.Simulation.Events;
using Populous.Simulation.Session;

namespace Populous.Simulation.Commands
{
    /// <summary>
    /// Runs commands: the due simulation commands at the start of each tick (<see cref="ApplyDue"/>, called by the
    /// loop) and session commands at once (<see cref="ApplyNow"/>, called by the sink). A refused command has no effect
    /// and is reported as a <see cref="SimEventKinds.CommandRejected"/> event; an applied one goes to the listeners.
    /// One per match.
    /// </summary>
    public sealed class CommandExecutor
    {
        private readonly List<IAppliedCommandListener> _listeners = new List<IAppliedCommandListener>();

        /// <summary>An executor over <paramref name="registry"/> and <paramref name="queue"/>.</summary>
        public CommandExecutor(CommandRegistry registry, CommandQueue queue, bool cheatsAllowed)
        {
            Registry = registry ?? throw new ArgumentNullException(nameof(registry));
            Queue = queue ?? throw new ArgumentNullException(nameof(queue));
            CheatsAllowed = cheatsAllowed;
        }

        /// <summary>The kinds of the match.</summary>
        public CommandRegistry Registry { get; }

        /// <summary>The commands waiting for their tick.</summary>
        public CommandQueue Queue { get; }

        /// <summary>Whether cheats are accepted.</summary>
        public bool CheatsAllowed { get; }

        /// <summary>Commands applied since the match started.</summary>
        public long AppliedCount { get; private set; }

        /// <summary>Commands refused since the match started.</summary>
        public long RejectedCount { get; private set; }

        /// <summary>Sequence slots: one per (tribe 0-8, source).</summary>
        internal const int SequenceSlots = (Populous.Core.Identity.TribeId.MaxTribes + 1) * SourceCount;

        /// <summary>Command sources a sequence is kept for.</summary>
        internal const int SourceCount = 6;

        /// <summary>
        /// Next sequence number per (tribe, source) of the commands given from outside a tick (<see cref="CommandSink"/>).
        /// Kept here, not in the sink, so a save keeps them (plan F17.3: a loaded match numbers its commands on, so its
        /// replay is the uninterrupted one's and the AI matches refusals to its own orders).
        /// </summary>
        internal uint[] DirectSequences { get; } = new uint[SequenceSlots];

        /// <summary>The same for the commands match extensions queue inside a tick (<see cref="QueuedCommandSink"/>).</summary>
        internal uint[] QueuedSequences { get; } = new uint[SequenceSlots];

        /// <summary>Saves the counters and the commands waiting (plan F17.3).</summary>
        internal void WriteState(Populous.Core.Serialization.StateWriter writer)
        {
            writer.BeginBlock("command-executor", 2);
            writer.Add(AppliedCount);
            writer.Add(RejectedCount);
            writer.AddArray(DirectSequences);
            writer.AddArray(QueuedSequences);
            Queue.WriteState(writer, Registry);
            writer.EndBlock();
        }

        /// <summary>Restores what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(Populous.Core.Serialization.StateReader reader)
        {
            reader.EnterBlock("command-executor", 2);
            AppliedCount = reader.ReadLong();
            RejectedCount = reader.ReadLong();
            reader.ReadArray(DirectSequences.AsSpan());
            reader.ReadArray(QueuedSequences.AsSpan());
            Queue.ReadState(reader, Registry);
            reader.LeaveBlock();
        }

        /// <summary>Adds a listener told about every applied command (call before the match starts).</summary>
        public void AddListener(IAppliedCommandListener listener) =>
            _listeners.Add(listener ?? throw new ArgumentNullException(nameof(listener)));

        /// <summary>Removes a listener.</summary>
        public void RemoveListener(IAppliedCommandListener listener) => _listeners.Remove(listener);

        /// <summary>Applies the simulation commands due at <paramref name="tick"/>, in order (the loop, first thing in a tick).</summary>
        public void ApplyDue(World world, long tick, ISimEventWriter events)
        {
            ReadOnlySpan<CommandRecord> due = Queue.TakeDue(tick);
            for (int i = 0; i < due.Length; i++)
            {
                ref readonly CommandRecord record = ref due[i];
                ICommandHandler handler = Registry.GetHandler(record.Kind);
                CommandRejectReason reason;
                if (handler == null)
                {
                    reason = CommandRejectReason.UnknownKind;
                }
                else if (handler.Scope != CommandScope.Simulation)
                {
                    reason = CommandRejectReason.NotAllowed;
                }
                else
                {
                    var context = new CommandContext(world, tick, record.Origin, events, CheatsAllowed, null);
                    reason = handler.Execute(record, Queue.Blob(record), context);
                }

                Report(record, Queue.Blob(record), reason, tick, events);
            }
        }

        /// <summary>Applies a session command now (the sink); returns why it was refused, or None.</summary>
        public CommandRejectReason ApplyNow(in CommandRecord record, ReadOnlySpan<byte> blob, World world, MatchSession session,
            ISimEventWriter events)
        {
            ICommandHandler handler = Registry.GetHandler(record.Kind);
            CommandRejectReason reason = handler == null
                ? CommandRejectReason.UnknownKind
                : handler.Execute(record, blob, new CommandContext(world, record.Tick, record.Origin, events, CheatsAllowed, session));
            Report(record, blob, reason, record.Tick, events);
            return reason;
        }

        private void Report(in CommandRecord record, ReadOnlySpan<byte> blob, CommandRejectReason reason, long tick, ISimEventWriter events)
        {
            if (reason != CommandRejectReason.None)
            {
                RejectedCount++;
                events.Emit(CommandRejectedEvent.Create(tick, record.Kind, record.Origin, reason, record.Sequence));
                return;
            }

            AppliedCount++;
            for (int i = 0; i < _listeners.Count; i++)
            {
                _listeners[i].OnApplied(record, blob);
            }
        }
    }
}
