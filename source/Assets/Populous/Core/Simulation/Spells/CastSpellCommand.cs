using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Pieces;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Spells
{
    /// <summary>
    /// A tribe casts a spell at a point (plan F10.10, D19): the one command for the player, the AI and scripts. Normally the
    /// tribe's shaman walks into range and casts; <see cref="CastFlags.FromSky"/> and <see cref="CastFlags.Free"/> need cheats.
    /// </summary>
    public struct CastSpellCommand : ICommand
    {
        /// <summary>Spell index.</summary>
        public int Spell;

        /// <summary>Target point.</summary>
        public WorldCoord Target;

        /// <summary>Targeted entity, or none.</summary>
        public EntityId TargetEntity;

        /// <summary>Flags.</summary>
        public CastFlags Flags;

        /// <summary>A command.</summary>
        public CastSpellCommand(int spell, WorldCoord target, EntityId targetEntity = default, CastFlags flags = CastFlags.None)
        {
            Spell = spell;
            Target = target;
            TargetEntity = targetEntity;
            Flags = flags;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Spell | ((long)(byte)Flags << 16);
            payload.B = Target.RawX;
            payload.C = Target.RawZ;
            payload.D = unchecked((long)TargetEntity.Raw);
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Spell = (int)(payload.A & 0xFFFF);
            Flags = (CastFlags)((payload.A >> 16) & 0xFF);
            Target = WorldCoord.FromRaw((int)payload.B, (int)payload.C);
            TargetEntity = EntityId.TryFromRaw(unchecked((ulong)payload.D), out EntityId id) ? id : EntityId.None;
        }
    }
}
