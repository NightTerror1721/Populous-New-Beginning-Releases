using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>
    /// Cheat ("debug.walk", plan F5.10): the units of a tribe (or one of its units) walk in a straight line to a point,
    /// ignoring the terrain. A development aid that proves units move smoothly between ticks; real movement is F7.
    /// </summary>
    public struct DebugWalkCommand : ICommand
    {
        /// <summary>Raw id of the tribe whose units walk, 1 … <see cref="TribeId.MaxTribes"/>.</summary>
        public int Tribe;

        /// <summary>Destination (wrapped when applied).</summary>
        public WorldCoord Destination;

        /// <summary>Only this unit (of that tribe); <see cref="EntityId.None"/> = every unit of the tribe.</summary>
        public EntityId Unit;

        /// <summary>A command.</summary>
        public DebugWalkCommand(int tribe, WorldCoord destination, EntityId unit = default)
        {
            Tribe = tribe;
            Destination = destination;
            Unit = unit;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Tribe;
            payload.B = Destination.RawX;
            payload.C = Destination.RawZ;
            payload.D = unchecked((long)Unit.Raw);
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Tribe = payload.A < 0 || payload.A > TribeId.MaxTribes ? -1 : (int)payload.A;
            Destination = WorldCoord.FromRaw(unchecked((int)payload.B), unchecked((int)payload.C));
            Unit = EntityId.TryFromRaw(unchecked((ulong)payload.D), out EntityId unit) ? unit : InvalidUnit;
        }

        // A unit id that names nothing alive (kind Unit, generation never handed out), so a corrupt id is rejected.
        private static EntityId InvalidUnit => EntityId.Create(EntityKind.Unit, EntityId.MaxIndex, EntityId.MaxGeneration);
    }
}
