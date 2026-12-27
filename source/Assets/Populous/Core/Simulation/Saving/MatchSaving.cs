using System;
using Populous.Core.Serialization;
using Populous.Simulation.Matches;

namespace Populous.Simulation.Saving
{
    /// <summary>
    /// The simulation part of a match save (plan F17.3 S.2/S.3): a full snapshot of the world and of the commands
    /// waiting, taken between ticks. <see cref="Restore"/> overwrites a match built from the same setup and checks the
    /// world hash the save recorded: a mismatch refuses the load.
    /// </summary>
    public static class MatchSaving
    {
        /// <summary>Layout version of the simulation part.</summary>
        public const ushort Version = 1;

        /// <summary>The simulation state of <paramref name="match"/>, between two ticks (during one throws <see cref="InvalidOperationException"/>).</summary>
        public static byte[] Capture(Match match)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match));
            }

            if (match.Loop.IsStepping)
            {
                throw new InvalidOperationException("a match is saved between ticks, not during one");
            }

            var writer = new StateWriter(1 << 20);
            writer.BeginBlock("simulation", Version);
            match.World.WriteState(writer);
            match.Commands.WriteState(writer);
            match.Loop.WriteState(writer);
            writer.Add(match.World.ComputeHash());
            writer.EndBlock();
            return writer.ToArray();
        }

        /// <summary>
        /// Overwrites <paramref name="match"/>, a new match built from the saved setup, with <paramref name="state"/>,
        /// converting older layouts. Throws <see cref="StateFormatException"/> when the data is bad, or, with
        /// <paramref name="verifyHashes"/> (a save of this very build and content), when the restored world's hash is not the
        /// saved one. A save of another build loads without that check: converted or run with other rules, it hashes otherwise.
        /// </summary>
        public static void Restore(Match match, byte[] state, bool verifyHashes = true)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match));
            }

            uint saved = ReadInto(match, state, verifyHashes);
            uint restored = match.World.ComputeHash();
            if (verifyHashes && restored != saved)
            {
                throw new StateFormatException("the restored world's hash " + restored.ToString("x8") + " is not the saved " + saved.ToString("x8"));
            }
        }

        /// <summary>Overwrites <paramref name="match"/> with <paramref name="state"/> and returns the hash it recorded, unchecked (tests).</summary>
        internal static uint ReadInto(Match match, byte[] state, bool verifyHashes = true,
            System.Collections.Generic.IDictionary<string, ushort> seenBlocks = null)
        {
            var reader = new StateReader(state ?? throw new ArgumentNullException(nameof(state))) { VerifyHashes = verifyHashes, SeenBlocks = seenBlocks };
            reader.EnterBlock("simulation", Version);
            match.World.ReadState(reader);
            match.Commands.ReadState(reader);
            match.Loop.ReadState(reader);
            uint saved = reader.ReadUInt();
            reader.LeaveBlock();
            return saved;
        }
    }
}
