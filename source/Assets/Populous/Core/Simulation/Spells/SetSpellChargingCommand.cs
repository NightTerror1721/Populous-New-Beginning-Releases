using System;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Spells
{
    /// <summary>
    /// The player switches the charging of spells on or off (right click on a spell button). The sender computes the new value
    /// (for a toggle: not the current one), as the original's packets carry it (+8).
    /// </summary>
    public struct SetSpellChargingCommand : ICommand
    {
        /// <summary>Spell index (the pressed button; unused for <see cref="SpellChargingScope.All"/>).</summary>
        public int Spell;

        /// <summary>Which spells.</summary>
        public SpellChargingScope Scope;

        /// <summary>True = charging on (<see cref="SpellChargingScope.One"/> and <see cref="SpellChargingScope.All"/>).</summary>
        public bool On;

        /// <summary>A command.</summary>
        public SetSpellChargingCommand(int spell, SpellChargingScope scope, bool on)
        {
            Spell = spell;
            Scope = scope;
            On = on;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Spell;
            payload.B = (long)Scope;
            payload.C = On ? 1 : 0;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Spell = (int)Math.Max(0, Math.Min(65535, payload.A));
            Scope = (SpellChargingScope)Math.Max(0, Math.Min((long)SpellChargingScope.Only, payload.B));
            On = payload.C != 0;
        }
    }
}
