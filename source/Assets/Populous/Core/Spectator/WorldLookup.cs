using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.Spectator
{
    /// <summary>Where things are in a live match (read only).</summary>
    internal static class WorldLookup
    {
        /// <summary>The position and owner of the unit or building <paramref name="raw"/> (an event's raw id).</summary>
        public static bool TryEntity(IWorldView world, long raw, out WorldCoord at, out TribeId owner)
        {
            at = default;
            owner = TribeId.Neutral;
            if (raw == 0 || !EntityId.TryFromRaw((ulong)raw, out EntityId id))
            {
                return false;
            }

            return TryEntity(world, id, out at, out owner);
        }

        /// <summary>The position and owner of the unit or building <paramref name="id"/>.</summary>
        public static bool TryEntity(IWorldView world, EntityId id, out WorldCoord at, out TribeId owner)
        {
            at = default;
            owner = TribeId.Neutral;
            IEntityView entities = world.Entities;
            if (id.IsNone || entities == null)
            {
                return false;
            }

            if (entities.Units.TryRead(id, out int slot))
            {
                ref readonly UnitData u = ref entities.Units.Read(slot);
                at = u.Transform.Position;
                owner = u.Owner;
                return true;
            }

            if (entities.Buildings.TryRead(id, out slot))
            {
                ref readonly BuildingData b = ref entities.Buildings.Read(slot);
                at = b.Transform.Position;
                owner = b.Owner;
                return true;
            }

            return false;
        }

        /// <summary>Where <paramref name="tribe"/>'s shaman stands now.</summary>
        public static bool TryShaman(IWorldView world, TribeId tribe, out WorldCoord at)
        {
            at = default;
            EntityId shaman = world.ShamanLife != null ? world.ShamanLife.ShamanOf(tribe) : EntityId.None;
            return TryEntity(world, shaman, out at, out _);
        }

        /// <summary>A tribe from an event's raw value (out of range: Neutral).</summary>
        public static TribeId Tribe(long raw) => raw > 0 && raw <= TribeId.MaxTribes ? TribeId.FromRaw((int)raw) : TribeId.Neutral;
    }
}
