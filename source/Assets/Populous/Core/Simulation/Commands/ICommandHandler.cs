using System;

namespace Populous.Simulation.Commands
{
    /// <summary>Validates and applies one kind of command. Never throws for game reasons: it returns why it refused.</summary>
    public interface ICommandHandler
    {
        /// <summary>Stable name recorded in replays ("session.pause", "debug.raise-land").</summary>
        string Name { get; }

        /// <summary>Where the command acts.</summary>
        CommandScope Scope { get; }

        /// <summary>True for cheats (refused unless the match allows them).</summary>
        bool IsCheat { get; }

        /// <summary>Decodes, validates and applies <paramref name="record"/>; <see cref="CommandRejectReason.None"/> when applied.</summary>
        CommandRejectReason Execute(in CommandRecord record, ReadOnlySpan<byte> blob, in CommandContext context);
    }
}
