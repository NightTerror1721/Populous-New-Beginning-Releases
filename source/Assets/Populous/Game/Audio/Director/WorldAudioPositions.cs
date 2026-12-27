using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.Audio.Director
{
    /// <summary>
    /// The sources' positions read from the match (never written): units, buildings, vehicles, scenery and effects at their
    /// tick position. Sound needs no blend between ticks: the pan follows smoothly anyway (plan F14.4).
    /// </summary>
    public sealed class WorldAudioPositions : IAudioSourcePositions
    {
        /// <summary>The match read from; null = nothing has a position.</summary>
        public IWorldView World { get; set; }

        /// <inheritdoc />
        public bool TryGetPosition(EntityId id, out WorldCoord at)
        {
            at = default;
            IEntityView entities = World?.Entities;
            if (entities == null)
            {
                return false;
            }

            int slot;
            switch (id.Kind)
            {
                case EntityKind.Unit when entities.Units.TryRead(id, out slot):
                    at = entities.Units.Read(slot).Transform.Position;
                    return true;
                case EntityKind.Building when entities.Buildings.TryRead(id, out slot):
                    at = entities.Buildings.Read(slot).Transform.Position;
                    return true;
                case EntityKind.Vehicle when entities.Vehicles.TryRead(id, out slot):
                    at = entities.Vehicles.Read(slot).Transform.Position;
                    return true;
                case EntityKind.Scenery when entities.Scenery.TryRead(id, out slot):
                    at = entities.Scenery.Read(slot).Transform.Position;
                    return true;
                case EntityKind.Effect when entities.Effects.TryRead(id, out slot):
                    at = entities.Effects.Read(slot).Transform.Position;
                    return true;
                default:
                    return false;
            }
        }
    }
}
