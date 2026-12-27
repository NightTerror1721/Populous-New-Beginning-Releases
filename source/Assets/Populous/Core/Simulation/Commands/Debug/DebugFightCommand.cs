using System;
using Populous.Core.Identity;
using Populous.Simulation.Combat;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Starts a fight between two units (a cheat; plan F11.3, console <c>combat.fight</c>).</summary>
    public struct DebugFightCommand : ICommand
    {
        /// <summary>The attacker.</summary>
        public EntityId Attacker;

        /// <summary>The target.</summary>
        public EntityId Target;

        /// <summary>How they meet.</summary>
        public FightStartMode Mode;

        /// <summary>A fight command.</summary>
        public DebugFightCommand(EntityId attacker, EntityId target, FightStartMode mode = FightStartMode.WalkTo)
        {
            Attacker = attacker;
            Target = target;
            Mode = mode;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Attacker.Raw);
            payload.B = unchecked((long)Target.Raw);
            payload.C = (long)Mode;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Attacker = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId a) ? a : EntityId.None;
            Target = EntityId.TryFromRaw(unchecked((ulong)payload.B), out EntityId t) ? t : EntityId.None;
            Mode = payload.C >= 0 && payload.C <= (long)FightStartMode.Meet ? (FightStartMode)payload.C : FightStartMode.WalkTo;
        }
    }
}
