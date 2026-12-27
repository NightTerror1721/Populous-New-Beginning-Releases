using System;
using System.Collections.Generic;

namespace Populous.Data.Replays
{
    /// <summary>
    /// A recorded match (plan F4.7): header, the table of command names, every applied command with its tick, hash
    /// checkpoints, the last tick and the final hash. Replaying submits the same commands at the same ticks and compares
    /// the checkpoints. File format: <see cref="ReplaySerializer"/>.
    /// </summary>
    public sealed class ReplayDocument
    {
        /// <summary>A document.</summary>
        public ReplayDocument(ReplayHeader header, IReadOnlyList<string> commandNames, IReadOnlyList<ReplayCommand> commands,
            int checkpointEvery, IReadOnlyList<ReplayCheckpoint> checkpoints, long endTick, uint finalHash)
        {
            Header = header ?? throw new ArgumentNullException(nameof(header));
            CommandNames = commandNames ?? throw new ArgumentNullException(nameof(commandNames));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Checkpoints = checkpoints ?? throw new ArgumentNullException(nameof(checkpoints));
            if (checkpointEvery < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(checkpointEvery), checkpointEvery, "checkpoints every 1 tick or more");
            }

            if (endTick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(endTick), endTick, "the end tick is not negative");
            }

            CheckpointEvery = checkpointEvery;
            EndTick = endTick;
            FinalHash = finalHash;
        }

        /// <summary>What the match was built from.</summary>
        public ReplayHeader Header { get; }

        /// <summary>Stable command names; commands refer to them by index.</summary>
        public IReadOnlyList<string> CommandNames { get; }

        /// <summary>Applied commands in the order they were applied.</summary>
        public IReadOnlyList<ReplayCommand> Commands { get; }

        /// <summary>Ticks between checkpoints.</summary>
        public int CheckpointEvery { get; }

        /// <summary>Hash checkpoints in tick order.</summary>
        public IReadOnlyList<ReplayCheckpoint> Checkpoints { get; }

        /// <summary>Ticks completed when recording stopped.</summary>
        public long EndTick { get; }

        /// <summary>State hash at <see cref="EndTick"/>.</summary>
        public uint FinalHash { get; }
    }
}
