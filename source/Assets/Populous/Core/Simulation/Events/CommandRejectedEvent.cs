using Populous.Core.Identity;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.CommandRejected"/>: a command that had no effect. A = kind, B = tribe
    /// (raw), C = source (bits 0-7) and <see cref="CommandRejectReason"/> (bits 8-15), D = the command's sequence number for
    /// its origin (lets the computer AI find which of its tasks sent it, plan F15.2).
    /// </summary>
    public static class CommandRejectedEvent
    {
        /// <summary>The event for a refused command.</summary>
        public static SimEvent Create(long tick, CommandKind kind, CommandOrigin origin, CommandRejectReason reason, uint sequence = 0) =>
            new SimEvent(tick, SimEventKinds.CommandRejected, kind.Value, origin.Tribe.Raw, (long)origin.Source | ((long)reason << 8),
                sequence);

        /// <summary>The kind's id (match its name through the registry).</summary>
        public static ushort ReadKind(in SimEvent simEvent) => (ushort)simEvent.A;

        /// <summary>Who issued it.</summary>
        public static CommandOrigin ReadOrigin(in SimEvent simEvent) =>
            new CommandOrigin(TribeId.FromRaw((int)simEvent.B), (CommandSource)(simEvent.C & 0xFF));

        /// <summary>Why it was refused.</summary>
        public static CommandRejectReason ReadReason(in SimEvent simEvent) => (CommandRejectReason)((simEvent.C >> 8) & 0xFF);

        /// <summary>The refused command's sequence number for its origin (<see cref="CommandRecord.Sequence"/>).</summary>
        public static uint ReadSequence(in SimEvent simEvent) => unchecked((uint)simEvent.D);
    }
}
