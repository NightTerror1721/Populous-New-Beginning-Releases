using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Spells
{
    /// <summary>Spell cheats of the console (plan F10.9: <c>spell.grant</c>, <c>spell.fill</c>, <c>spell.bonus</c>, <c>spell.revoke</c>, <c>spell.revoke-all</c>).</summary>
    public struct DebugSpellCommand : ICommand
    {
        /// <summary>What to do.</summary>
        public DebugSpellAction Action;

        /// <summary>Spell index (grant, bonus).</summary>
        public int Spell;

        /// <summary>Count (bonus).</summary>
        public int Count;

        /// <summary>A command.</summary>
        public DebugSpellCommand(DebugSpellAction action, int spell, int count)
        {
            Action = action;
            Spell = spell;
            Count = count;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = (long)Action;
            payload.B = Spell;
            payload.C = Count;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Action = (DebugSpellAction)(payload.A & 7);
            Spell = (int)Math.Max(0, Math.Min(65535, payload.B));
            Count = (int)Math.Max(0, Math.Min(255, payload.C));
        }
    }
}
