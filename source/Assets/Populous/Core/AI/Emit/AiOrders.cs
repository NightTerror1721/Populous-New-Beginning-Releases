using System;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Simulation.Commands;

namespace Populous.AI.Emit
{
    /// <summary>
    /// The only way a tribe's AI gives orders (AI design, module "tasks"): each order becomes the same command a player
    /// would send, with source <see cref="CommandSource.Computer"/>, applied at the next tick under the same rules. It remembers
    /// which task sent each command, so a <see cref="Simulation.Events.CommandRejectedEvent"/> can be charged to that task.
    /// </summary>
    public sealed class AiOrders
    {
        // Refusals arrive one tick after the order, so the ring only has to hold one turn of orders. 512 covers any handler
        // that orders unit by unit; beyond that the oldest refusals are not charged to their task (they are still harmless).
        private const int RingSize = 512;

        private readonly ISequencedCommandSink _sink;
        private readonly uint[] _sequences = new uint[RingSize];
        private readonly uint[] _tasks = new uint[RingSize];
        private int _next;

        /// <summary>Creates the emitter of <paramref name="tribe"/>.</summary>
        public AiOrders(ISequencedCommandSink sink, TribeId tribe)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            Origin = new CommandOrigin(tribe, CommandSource.Computer);
        }

        /// <summary>Tribe and source of every command sent.</summary>
        public CommandOrigin Origin { get; }

        /// <summary>Commands accepted by the sink so far.</summary>
        public long Sent { get; private set; }

        /// <summary>Commands the sink refused outright (unknown kind, too big).</summary>
        public long Dropped { get; private set; }

        /// <summary>Sends <paramref name="command"/> for <paramref name="task"/> (none for module-level orders).</summary>
        public bool Send<T>(in T command, AiTaskId task) where T : struct, ICommand
        {
            if (!_sink.Submit(command, Origin, out uint sequence))
            {
                Dropped++;
                return false;
            }

            Sent++;
            _sequences[_next] = sequence;
            _tasks[_next] = task.Value;
            _next = (_next + 1) % RingSize;
            return true;
        }

        /// <summary>The task that sent the command with <paramref name="sequence"/> among the last 512 sent.</summary>
        public AiTaskId TaskOf(uint sequence)
        {
            for (int i = 0; i < RingSize; i++)
            {
                if (_tasks[i] != 0 && _sequences[i] == sequence)
                {
                    return new AiTaskId(_tasks[i]);
                }
            }

            return AiTaskId.None;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_sequences);
            writer.AddArray(_tasks);
            writer.Add(_next);
            // not saved, fixed at build: Origin
            writer.Add(Sent);
            writer.Add(Dropped);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_sequences.AsSpan());
            reader.ReadArray(_tasks.AsSpan());
            _next = reader.ReadInt();
            Sent = reader.ReadLong();
            Dropped = reader.ReadLong();
        }
    }
}
