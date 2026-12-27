using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Cheat: creates one entity of any kind (unit, vehicle, building, scenery) at a point.</summary>
    public struct DebugSpawnCommand : ICommand
    {
        /// <summary>Kind of entity.</summary>
        public EntityKind Kind;

        /// <summary>Definition index within its kind.</summary>
        public DefinitionIndex Definition;

        /// <summary>Owner tribe raw value (0 = neutral).</summary>
        public int Tribe;

        /// <summary>Where.</summary>
        public WorldCoord Position;

        /// <summary>A spawn.</summary>
        public DebugSpawnCommand(EntityKind kind, DefinitionIndex definition, int tribe, WorldCoord position)
        {
            Kind = kind;
            Definition = definition;
            Tribe = tribe;
            Position = position;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = (long)Kind | ((long)Tribe << 8) | ((long)Definition.Value << 16);
            payload.B = Position.RawX;
            payload.C = Position.RawZ;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Kind = (EntityKind)(payload.A & 0xff);
            Tribe = (int)((payload.A >> 8) & 0xff);
            Definition = DefinitionIndex.FromInt((int)((payload.A >> 16) & 0xffff));
            Position = WorldCoord.FromRaw(unchecked((int)payload.B), unchecked((int)payload.C));
        }
    }
}