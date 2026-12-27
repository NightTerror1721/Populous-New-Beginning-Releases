using System;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Spells
{
    /// <summary>
    /// The cheat <c>spell.grant-all</c>: the acting tribe gets every spell with its full charges and a full mana pool, and
    /// optionally the infinite-spells cheat (a hashed tribe flag in <see cref="SpellBook"/>). A command, so it is deterministic
    /// and replayable.
    /// </summary>
    public struct GrantAllSpellsCommand : ICommand
    {
        /// <summary>What to do.</summary>
        public GrantAllSpellsMode Mode;

        /// <summary>A command.</summary>
        public GrantAllSpellsCommand(GrantAllSpellsMode mode)
        {
            Mode = mode;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = (long)Mode;

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) =>
            Mode = (GrantAllSpellsMode)Math.Max(0, Math.Min((long)GrantAllSpellsMode.Off, payload.A));
    }
}
