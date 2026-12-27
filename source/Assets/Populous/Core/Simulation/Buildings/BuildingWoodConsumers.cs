using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Plans and buildings under construction as wood consumers: only the site's own fetchers put wood in (a plan up to its
    /// <c>startWoodUnits</c>, the original's "a plan never holds more than one load", a building up to its cost). Gatherers
    /// drop their loads as piles at the door, and their need is the cost less the wood in, what carriers bring and the wood
    /// lying at the door; the fetchers then carry the piles in. The F8 debug sinks stay behind this (a sink wins for its own
    /// ids). Results in slot order, then the sinks'. No allocation.
    /// </summary>
    public sealed class BuildingWoodConsumers : IWoodConsumers
    {
        private readonly EntityRegistry _entities;
        private readonly DebugWoodConsumers _debug;

        /// <summary>Consumers over <paramref name="entities"/>, with the F8 sinks of <paramref name="debug"/>.</summary>
        public BuildingWoodConsumers(EntityRegistry entities, DebugWoodConsumers debug)
        {
            _entities = entities ?? throw new ArgumentNullException(nameof(entities));
            _debug = debug ?? throw new ArgumentNullException(nameof(debug));
        }

        /// <summary>True when <paramref name="id"/> is a live plan or building under construction (not a debug sink).</summary>
        public bool IsSite(EntityId id)
        {
            if (id.Kind != EntityKind.Building || !_entities.Buildings.IsAlive(id) || _entities.Buildings.IsDestroyRequested(id) || _debug.Has(id))
            {
                return false;
            }

            return BuildingRepair.IsSite(_entities.Definitions, in _entities.Buildings.Get(id));
        }

        /// <summary>
        /// True when <paramref name="id"/> is a finished vehicle hut (in the original: any building of the vehicle flag takes
        /// wood, up to its vehicle's cost); <paramref name="cost"/> = that cost. It asks for wood only while it has workers
        /// (<see cref="BuildingData.VehicleWorkers"/>).
        /// </summary>
        public bool IsVehicleHut(EntityId id, out int cost)
        {
            cost = 0;
            if (id.Kind != EntityKind.Building || !_entities.Buildings.IsAlive(id) || _entities.Buildings.IsDestroyRequested(id) || _debug.Has(id))
            {
                return false;
            }

            ref readonly BuildingData building = ref _entities.Buildings.ReadAtSlot(id.Index);
            string makes = _entities.Definitions.Building(building.Definition).Definition.Makes;
            if (makes == null || building.Phase != BuildingPhase.Active || !_entities.Definitions.TryFindVehicle(makes, out DefinitionIndex vehicle))
            {
                return false;
            }

            cost = _entities.Definitions.Vehicle(vehicle).Definition.WoodCost;
            return true;
        }

        /// <inheritdoc />
        public int Find(TribeId tribe, WorldCoord around, int radiusUnits, Span<WoodConsumerInfo> dest)
        {
            int written = 0;
            EntityPool<BuildingData> buildings = _entities.Buildings;
            MapMetrics metrics = _entities.Metrics;
            for (int slot = 0; slot < buildings.HighWater && written < dest.Length; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = buildings.IdAt(slot);
                ref BuildingData building = ref buildings.AtSlot(slot);
                if (building.Owner != tribe || !(IsSite(id) || IsVehicleHut(id, out _)) || NeedOf(id) <= 0)
                {
                    continue;
                }

                WorldOffset offset = metrics.Offset(around, building.Transform.Position);
                long limit = (long)radiusUnits << WorldCoord.SubUnitBits;
                if (Math.Abs((long)offset.RawX) > limit || Math.Abs((long)offset.RawZ) > limit)
                {
                    continue;
                }

                if (TryGetInfo(id, out WoodConsumerInfo info))
                {
                    dest[written++] = info;
                }
            }

            return written + _debug.Find(tribe, around, radiusUnits, dest.Slice(written));
        }

        /// <inheritdoc />
        public int NeedOf(EntityId consumer)
        {
            if (IsVehicleHut(consumer, out int cost))
            {
                ref readonly BuildingData hut = ref _entities.Buildings.ReadAtSlot(consumer.Index);
                return hut.VehicleWorkers == 0 ? 0 : Math.Max(0, cost - hut.VehicleWood - hut.WoodIncoming);
            }

            if (!IsSite(consumer))
            {
                return _debug.NeedOf(consumer);
            }

            ref BuildingData building = ref _entities.Buildings.Get(consumer);
            return Math.Max(0, _entities.Definitions.Building(building.Definition).WoodCost - building.Wood - building.WoodIncoming
                - WoodAtDoor(_entities, in building));
        }

        /// <inheritdoc />
        public int FetchNeedOf(EntityId consumer)
        {
            if (IsVehicleHut(consumer, out _))
            {
                return NeedOf(consumer);
            }

            if (!IsSite(consumer))
            {
                return _debug.FetchNeedOf(consumer);
            }

            ref BuildingData building = ref _entities.Buildings.Get(consumer);
            return Math.Max(0, Capacity(in building) - building.Wood - building.WoodIncoming);
        }

        /// <summary>The wood units of the piles on the door's cell of <paramref name="building"/>.</summary>
        public static int WoodAtDoor(EntityRegistry entities, in BuildingData building)
        {
            MapMetrics metrics = entities.Metrics;
            CellCoord cell = metrics.CellOf(BuildingPoints.Door(entities.Definitions, metrics, in building));
            EntityPool<SceneryData> scenery = entities.Scenery;
            int found = 0;
            for (int s = entities.SceneryIndex.First(metrics.CellIndex(cell)); s >= 0; s = entities.SceneryIndex.Next(s))
            {
                if (!scenery.IsAliveSlot(s) || scenery.IsDestroyRequested(scenery.IdAt(s)))
                {
                    continue;
                }

                ref readonly SceneryData item = ref scenery.ReadAtSlot(s);
                if (item.Wood > 0 && (entities.Definitions.Scenery(item.Definition).Roles & SceneryRoles.Pile) != 0)
                {
                    found += item.Wood;
                }
            }

            return found;
        }

        // What its fetchers fill it to: a plan its starting wood, a building its cost.
        private int Capacity(in BuildingData building)
        {
            BuildingStats stats = _entities.Definitions.Building(building.Definition);
            return building.Phase == BuildingPhase.Plan ? Math.Min(stats.WoodCost, stats.Definition.StartWoodUnits) : stats.WoodCost;
        }

        /// <inheritdoc />
        public bool TryGetInfo(EntityId consumer, out WoodConsumerInfo info)
        {
            if (IsVehicleHut(consumer, out _))
            {
                // Carriers take the wood in to the work point, where the vehicle is built: no piles.
                BuildingPoints.DoorPoints(_entities, consumer, out WorldCoord hutDoor, out WorldCoord hutDrop);
                WorldCoord work = VehicleWork.ExitPoint(_entities.Definitions, _entities.Metrics, in _entities.Buildings.Get(consumer));
                info = new WoodConsumerInfo(consumer, NeedOf(consumer), 1, hutDoor, hutDrop, handOver: work, handOverInside: true);
                return true;
            }

            if (!IsSite(consumer))
            {
                return _debug.TryGetInfo(consumer, out info);
            }

            BuildingPoints.DoorPoints(_entities, consumer, out WorldCoord door, out WorldCoord drop);
            ref BuildingData building = ref _entities.Buildings.Get(consumer);
            WorldCoord centre = BuildingPoints.Spawn(_entities.Definitions, _entities.Metrics, in building);
            info = new WoodConsumerInfo(consumer, NeedOf(consumer), 1, door, drop, pilesAtDoor: true, handOver: centre,
                handOverInside: building.Phase != BuildingPhase.Plan);
            return true;
        }

        /// <inheritdoc />
        public void AddIncoming(EntityId consumer, int units)
        {
            if (!IsSite(consumer) && !IsVehicleHut(consumer, out _))
            {
                _debug.AddIncoming(consumer, units);
                return;
            }

            ref BuildingData building = ref _entities.Buildings.Get(consumer);
            building.WoodIncoming = Math.Max(0, building.WoodIncoming + units);
        }

        /// <inheritdoc />
        public int Deliver(EntityId consumer, TribeId tribe, int units)
        {
            if (IsVehicleHut(consumer, out int cost))
            {
                ref BuildingData hut = ref _entities.Buildings.Get(consumer);
                if (hut.Owner != tribe || units <= 0)
                {
                    return 0;
                }

                int taken = Math.Min(units, Math.Max(0, cost - hut.VehicleWood)); // capped at the vehicle's cost
                hut.VehicleWood += taken;
                return taken;
            }

            if (!IsSite(consumer))
            {
                return _debug.Deliver(consumer, tribe, units);
            }

            ref BuildingData building = ref _entities.Buildings.Get(consumer);
            if (building.Owner != tribe || units <= 0)
            {
                return 0;
            }

            return BuildingWood.Add(_entities, consumer, Math.Min(units, Math.Max(0, Capacity(in building) - building.Wood)));
        }

        /// <inheritdoc />
        public void SetNoWood(EntityId consumer, bool value)
        {
            if (!IsSite(consumer) && !IsVehicleHut(consumer, out _))
            {
                _debug.SetNoWood(consumer, value);
                return;
            }

            _entities.Buildings.Get(consumer).NoWood = value;
        }
    }
}
