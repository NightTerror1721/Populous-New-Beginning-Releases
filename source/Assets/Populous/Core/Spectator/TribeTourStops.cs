using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.Spectator
{
    /// <summary>
    /// Tour stops of a live match: each tribe in play with people, at its reincarnation site, or at its shaman when it has no
    /// site; its flyby (<see cref="ITribeFlyby"/>) goes over its buildings, planned ones left out.
    /// </summary>
    public sealed class TribeTourStops : ITourStops, ITribeFlyby
    {
        private readonly IWorldView _world;

        /// <summary>Stops read from <paramref name="world"/>.</summary>
        public TribeTourStops(IWorldView world)
        {
            _world = world ?? throw new System.ArgumentNullException(nameof(world));
        }

        /// <inheritdoc/>
        public bool TryGetStop(TribeId tribe, out WorldCoord at)
        {
            at = default;
            if (tribe.IsNeutral || _world.Tribes == null)
            {
                return false;
            }

            ref readonly Populous.Simulation.Tribes.TribeEconomyState state = ref _world.Tribes[tribe];
            if (!state.InPlay || state.Defeated || state.People <= 0)
            {
                return false;
            }

            if (_world.Sites != null && _world.Sites.TryGetCentre(tribe, out at))
            {
                return true;
            }

            return WorldLookup.TryShaman(_world, tribe, out at);
        }

        /// <inheritdoc/>
        public int Buildings(TribeId tribe, WorldCoord[] into)
        {
            if (into == null)
            {
                throw new System.ArgumentNullException(nameof(into));
            }

            IEntityView entities = _world.Entities;
            if (tribe.IsNeutral || entities == null || into.Length == 0)
            {
                return 0;
            }

            EntityPoolView<BuildingData> buildings = entities.Buildings;
            int count = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (Counts(buildings, slot, tribe))
                {
                    count++;
                }
            }

            // More than fit: every k-th one (k rounded up), so the flyby still spans the whole village.
            int every = (count + into.Length - 1) / into.Length;
            int seen = 0;
            int written = 0;
            for (int slot = 0; slot < buildings.HighWater && written < into.Length; slot++)
            {
                if (!Counts(buildings, slot, tribe))
                {
                    continue;
                }

                if (seen % every == 0)
                {
                    into[written++] = buildings.Read(slot).Transform.Position;
                }

                seen++;
            }

            return written;
        }

        private static bool Counts(EntityPoolView<BuildingData> buildings, int slot, TribeId tribe)
        {
            if (!buildings.IsAliveSlot(slot))
            {
                return false;
            }

            ref readonly BuildingData building = ref buildings.Read(slot);
            return building.Owner == tribe && (building.Phase == BuildingPhase.Construction || building.Phase == BuildingPhase.Active);
        }
    }
}
