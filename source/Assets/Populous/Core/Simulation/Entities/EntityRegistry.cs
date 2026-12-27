using System;
using Populous.Core.Collections;
using Populous.Core.Diagnostics;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Definitions;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Every entity of a match: one pool and one spatial index per kind (F5: units, buildings, scenery), the destroy
    /// queue, and the single entrance for creating, placing and moving entities (plan F5, D11), so the transform, the
    /// previous transform and the index always change together. Systems read and write the rest of an entity's data by
    /// <c>ref</c> through the pools. Owned by <see cref="World"/>.
    /// </summary>
    /// <remarks>
    /// Destruction is deferred (D5): <see cref="RequestDestroy"/> only queues the id; the <see cref="EntityReleaseSystem"/>
    /// releases the queue at the end of the tick, in request order. Within a tick an id stays valid and no slot is
    /// reused, so a system that iterates never meets a half-dead entity or a slot that changed owner.
    /// </remarks>
    public sealed class EntityRegistry : IStateHashable, IEntityView
    {
        /// <summary>Initial room of the destroy queue (it doubles when a tick destroys more).</summary>
        public const int InitialDestroyQueueCapacity = 256;

        private readonly RingBuffer<EntityId> _destroyQueue;
        private readonly ILog _log;
        private ISimEventWriter _events;
        private IWorldView _clock;
        private IUnitReleaseListener _unitRelease;

        // Rolling turn seed of new units (plan F8, D4): level units, created in slot order, get their slot's phase.
        private byte _nextTurnSeed;
        private IMoverReleaseListener _moverRelease;
        private IBuildingReleaseListener _buildingRelease;
        private ISceneryListener _sceneryListener;
        private IEffectReleaseListener _effectRelease;
        private byte _nextBuildingSeed;

        // Seed of the start-life rolls (the match seed; 0 outside a match).
        private ulong _lifeSeed;

        internal EntityRegistry(MapMetrics metrics, EntityCapacities capacities, MatchDefinitions definitions, ILog log)
        {
            if (!metrics.IsValid)
            {
                throw new ArgumentException("the map metrics are not valid", nameof(metrics));
            }

            Definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            Metrics = metrics;
            Units = new EntityPool<UnitData>(EntityKind.Unit, capacities.Units, log);
            Buildings = new EntityPool<BuildingData>(EntityKind.Building, capacities.Buildings, log);
            Scenery = new EntityPool<SceneryData>(EntityKind.Scenery, capacities.Scenery, log);
            UnitIndex = new SpatialIndex(metrics, Units.Capacity, capacities.Units.PageSize);
            UnitTribes = new TribePresence(metrics);
            BuildingTribes = new TribePresence(metrics);
            BuildingIndex = new SpatialIndex(metrics, Buildings.Capacity, capacities.Buildings.PageSize);
            SceneryIndex = new SpatialIndex(metrics, Scenery.Capacity, capacities.Scenery.PageSize);
            Vehicles = new EntityPool<VehicleData>(EntityKind.Vehicle, capacities.Vehicles, log);
            VehicleIndex = new SpatialIndex(metrics, Vehicles.Capacity, capacities.Vehicles.PageSize);
            Effects = new EntityPool<EffectData>(EntityKind.Effect, capacities.Effects, log);
            EffectIndex = new SpatialIndex(metrics, Effects.Capacity, capacities.Effects.PageSize);
            _destroyQueue = new RingBuffer<EntityId>(InitialDestroyQueueCapacity);
        }

        /// <inheritdoc />
        EntityPoolView<UnitData> IEntityView.Units => new EntityPoolView<UnitData>(Units);

        /// <inheritdoc />
        EntityPoolView<BuildingData> IEntityView.Buildings => new EntityPoolView<BuildingData>(Buildings);

        /// <inheritdoc />
        EntityPoolView<SceneryData> IEntityView.Scenery => new EntityPoolView<SceneryData>(Scenery);

        /// <inheritdoc />
        public int FirstSceneryAt(int cellIndex) => SceneryIndex.First(cellIndex);

        /// <inheritdoc />
        public int NextSceneryAt(int slot) => SceneryIndex.Next(slot);

        /// <inheritdoc />
        EntityPoolView<VehicleData> IEntityView.Vehicles => new EntityPoolView<VehicleData>(Vehicles);

        /// <inheritdoc />
        EntityPoolView<EffectData> IEntityView.Effects => new EntityPoolView<EffectData>(Effects);

        /// <summary>Live effects (plan F10.2).</summary>
        public EntityPool<EffectData> Effects { get; }

        /// <summary>Which effects stand in each cell.</summary>
        public SpatialIndex EffectIndex { get; }

        /// <summary>The map the entities stand on.</summary>
        public MapMetrics Metrics { get; }

        /// <summary>The match's definitions (stats by index).</summary>
        public MatchDefinitions Definitions { get; }

        /// <summary>People and other units.</summary>
        public EntityPool<UnitData> Units { get; }

        /// <summary>Buildings.</summary>
        public EntityPool<BuildingData> Buildings { get; }

        /// <summary>Trees, rocks, heads and other scenery.</summary>
        public EntityPool<SceneryData> Scenery { get; }

        /// <summary>Boats and balloons (plan F7.7).</summary>
        public EntityPool<VehicleData> Vehicles { get; }

        /// <summary>Which vehicles are in each cell.</summary>
        public SpatialIndex VehicleIndex { get; }

        /// <summary>Which units stand in each cell.</summary>
        public SpatialIndex UnitIndex { get; }

        /// <summary>The tribes with people in each block of cells, a superset kept with the units index (plan F18.1 P0.5).</summary>
        public TribePresence UnitTribes { get; }

        /// <summary>The tribes with buildings in each block of cells, a superset kept with the buildings index (plan F18.1 P0.5).</summary>
        public TribePresence BuildingTribes { get; }

        /// <summary>
        /// Recomputes <see cref="UnitTribes"/> and <see cref="BuildingTribes"/> from the indexes, clearing the bits of what left
        /// (once a tick; between rebuilds every placement and move sets its bit, so the masks stay supersets).
        /// </summary>
        public void RebuildTribePresence()
        {
            UnitTribes.Clear();
            for (int slot = 0; slot < Units.HighWater; slot++)
            {
                int cell = Units.IsAliveSlot(slot) ? UnitIndex.CellOf(slot) : SpatialIndex.None;
                if (cell != SpatialIndex.None)
                {
                    UnitTribes.Mark(cell, Units.AtSlot(slot).Owner);
                }
            }

            BuildingTribes.Clear();
            for (int slot = 0; slot < Buildings.HighWater; slot++)
            {
                int cell = Buildings.IsAliveSlot(slot) ? BuildingIndex.CellOf(slot) : SpatialIndex.None;
                if (cell != SpatialIndex.None)
                {
                    BuildingTribes.Mark(cell, Buildings.AtSlot(slot).Owner);
                }
            }
        }

        /// <summary>Which buildings stand in each cell (by their centre).</summary>
        public SpatialIndex BuildingIndex { get; }

        /// <summary>Which scenery stands in each cell.</summary>
        public SpatialIndex SceneryIndex { get; }

        /// <summary>Live entities of every kind.</summary>
        public int Count => Units.Count + Buildings.Count + Scenery.Count + Vehicles.Count + Effects.Count;

        /// <summary>Pages added to any pool after the match was created.</summary>
        public int PageGrowths => Units.PageGrowths + Buildings.PageGrowths + Scenery.PageGrowths + Vehicles.PageGrowths + Effects.PageGrowths;

        /// <summary>Destructions requested this tick and not yet released.</summary>
        public int PendingDestroyCount => _destroyQueue.Count;

        /// <summary>Entities released since the match started (stats and tests).</summary>
        public long ReleasedTotal { get; private set; }

        /// <summary>Creations refused because a pool was at its ceiling (stats and tests).</summary>
        public long RefusedTotal { get; private set; }

        /// <summary>True when <paramref name="id"/> is a live entity of any kind.</summary>
        public bool IsAlive(EntityId id)
        {
            switch (id.Kind)
            {
                case EntityKind.Unit:
                    return Units.IsAlive(id);
                case EntityKind.Building:
                    return Buildings.IsAlive(id);
                case EntityKind.Scenery:
                    return Scenery.IsAlive(id);
                case EntityKind.Vehicle:
                    return Vehicles.IsAlive(id);
                case EntityKind.Effect:
                    return Effects.IsAlive(id);
                default:
                    return false;
            }
        }

        /// <summary>Sets who hears about units about to be released (the selection, set by <see cref="World"/>).</summary>
        internal void SetUnitReleaseListener(IUnitReleaseListener listener) => _unitRelease = listener;

        /// <summary>Sets who hears about buildings about to be released (the footprint map, set by <see cref="World"/>).</summary>
        internal void SetBuildingReleaseListener(IBuildingReleaseListener listener) => _buildingRelease = listener;

        /// <summary>Sets who hears about scenery created, moved or about to be released (the scenery obstacles, set by <see cref="World"/>).</summary>
        internal void SetSceneryListener(ISceneryListener listener) => _sceneryListener = listener;

        /// <summary>Sets who drops the routes of movers about to be released (movement, set by <see cref="World"/>).</summary>
        internal void SetMoverReleaseListener(IMoverReleaseListener listener) => _moverRelease = listener;

        /// <summary>Sets who frees the arena blocks of effects about to be released (the effect store, set by <see cref="World"/>).</summary>
        internal void SetEffectReleaseListener(IEffectReleaseListener listener) => _effectRelease = listener;

        /// <summary>
        /// From now on, creations, releases, page growths and refusals are written to <paramref name="events"/>, stamped
        /// with <paramref name="clock"/>'s tick. Called by the match factory after the level's entities exist, so the
        /// starting entities raise no events (they exist before tick 0).
        /// </summary>
        internal void AttachEvents(ISimEventWriter events, IWorldView clock)
        {
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>
        /// Asks for <paramref name="id"/> to be destroyed at the end of the tick. A second request for the same entity, a
        /// stale id and <see cref="EntityId.None"/> are ignored (false). The entity stays alive and valid until then.
        /// </summary>
        public bool RequestDestroy(EntityId id)
        {
            bool marked;
            switch (id.Kind)
            {
                case EntityKind.Unit:
                    marked = Units.MarkDestroyRequested(id);
                    break;
                case EntityKind.Building:
                    marked = Buildings.MarkDestroyRequested(id);
                    break;
                case EntityKind.Scenery:
                    marked = Scenery.MarkDestroyRequested(id);
                    break;
                case EntityKind.Vehicle:
                    marked = Vehicles.MarkDestroyRequested(id);
                    break;
                case EntityKind.Effect:
                    marked = Effects.MarkDestroyRequested(id);
                    break;
                default:
                    return false;
            }

            if (!marked)
            {
                return false;
            }

            if (_destroyQueue.IsFull)
            {
                _destroyQueue.EnsureCapacity(_destroyQueue.Capacity * 2);
                if (_log.IsEnabled(LogLevel.Info))
                {
                    _log.Info(LogCategories.Simulation, "Destroy queue grew to " + _destroyQueue.Capacity + " entries.");
                }
            }
            _destroyQueue.TryEnqueue(id);
            return true;
        }

        /// <summary>Seeds the start-life rolls of new units with the match seed (before the level's units are created).</summary>
        internal void SeedLife(ulong matchSeed) => _lifeSeed = matchSeed ^ 0x11FE5EEDUL;

        // Life × 3 / 4 + rand % (life / 4) for a spread of 4 (any d: life × (d − 1) / d + rand % (life / d)); the roll is the
        // unit's own (match seed, id), so it does not depend on what else was created first.
        private int StartLife(in UnitStats definition, EntityId id)
        {
            int life = definition.Life;
            int spread = definition.Combat.LifeSpread;
            int part = spread > 0 ? life / spread : 0;
            if (part <= 0)
            {
                return life;
            }

            uint roll = Populous.Simulation.Effects.EffectRandom.Seed(_lifeSeed, id.Raw);
            return (int)((long)life * (spread - 1) / spread) + (int)(roll % (uint)part);
        }

        /// <summary>
        /// A new unit standing at <paramref name="position"/> (wrapped), with full life and the standing pose since
        /// <paramref name="tick"/>. False when the units pool is at its ceiling.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A definition index outside the match's units.</exception>
        public bool TryCreateUnit(DefinitionIndex definition, TribeId owner, WorldCoord position, Angle heading, int altitude,
            long tick, out EntityId id)
        {
            if (definition.Value >= Definitions.UnitCount)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), definition.Value, "No such unit definition.");
            }
            if (!TryCreate(Units, UnitIndex, definition, owner, out id))
            {
                return false;
            }

            WorldCoord wrapped = Metrics.Wrap(position);
            ref UnitData unit = ref Units.AtSlot(id.Index);
            unit.Transform = EntityTransform.Placed(wrapped, altitude, heading);
            unit.Definition = definition;
            unit.Owner = owner;
            unit.MaxHealth = StartLife(Definitions.Unit(definition), id);
            unit.Health = unit.MaxHealth;
            UnitPoses.Set(ref unit, UnitPose.Standing, tick);
            unit.Destination = wrapped;
            unit.Movement = default;
            unit.Activity = default;
            unit.TurnSeed = _nextTurnSeed++;
            unit.CarriedWood = 0;
            unit.Needs = default;
            unit.Inside = EntityId.None;
            unit.Statuses = default;
            unit.GoesHome = false;
            unit.IdleDueTurn = 0;
            unit.NavFailedCounter = 0;
            unit.NavFailedCell = 0;
            unit.StallCell = 0;
            unit.StallTurns = 0;
            Populous.Simulation.Units.LifeMachine.Born(ref unit);
            unit.Movement.MoveHeading = heading;
            unit.Movement.BodyHeading = heading;
            int cell = CellIndexOf(wrapped);
            UnitIndex.Insert(id.Index, cell);
            UnitTribes.Mark(cell, owner);
            EmitCreated(id, definition, owner);
            return true;
        }

        /// <summary>
        /// A new building at <paramref name="position"/> (wrapped), in <paramref name="phase"/> (level buildings are active,
        /// plans start as <see cref="BuildingPhase.Plan"/>: their footprint is stamped but does not block walking yet).
        /// A complete building holds its definition's wood. False when the pool is at its ceiling.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A definition index outside the match's buildings.</exception>
        public bool TryCreateBuilding(DefinitionIndex definition, TribeId owner, WorldCoord position, Angle heading, int altitude,
            int variant, out EntityId id, BuildingPhase phase = BuildingPhase.Active)
        {
            if (definition.Value >= Definitions.BuildingCount)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), definition.Value, "No such building definition.");
            }
            if (!TryCreate(Buildings, BuildingIndex, definition, owner, out id))
            {
                return false;
            }

            WorldCoord wrapped = Metrics.Wrap(position);
            ref BuildingData building = ref Buildings.AtSlot(id.Index);
            building.Transform = EntityTransform.Placed(wrapped, altitude, heading);
            building.Definition = definition;
            building.Owner = owner;
            building.Variant = variant;
            bool complete = phase == BuildingPhase.Active;
            Populous.Simulation.Buildings.BuildingMachine.Born(ref building, phase);
            Populous.Simulation.Buildings.BuildingWood.Born(ref building, complete ? Definitions.Building(definition).WoodCost : 0, complete);
            building.WoodIncoming = 0;
            building.TargetHeight = altitude;
            building.TurnSeed = _nextBuildingSeed++;
            building.SiteNeeds = default;
            building.IdleChecks = 0;
            building.NoWood = false;
            building.SprogCounter = 0;
            building.UpgradeProgress = 0;
            building.OccupantsIncoming = 0;
            building.DamageMeter = 0;
            building.Doomed = false;
            building.Uneven = false;
            building.WaterPoints = 0;
            building.WaterGrace = 0;
            building.CollapseCause = CollapseCause.None;
            building.CollapseTurns = 0;
            building.DismantleMode = false;
            building.RepairDelay = 0;
            int cell = CellIndexOf(wrapped);
            BuildingIndex.Insert(id.Index, cell);
            BuildingTribes.Mark(cell, owner);
            _buildingRelease?.OnBuildingCreated(id.Index, building);
            EmitCreated(id, definition, owner);
            return true;
        }

        /// <summary>
        /// Where a piece of scenery put at <paramref name="position"/> stands: a worship site on the centre of its cell, as the
        /// original puts it, because its pray positions are laid out from there; any other, there (wrapped).
        /// </summary>
        public WorldCoord SceneryPlace(DefinitionIndex definition, WorldCoord position) =>
            Definitions.Scenery(definition).Worship != null ? Metrics.CellCenter(Metrics.CellOf(position)) : Metrics.Wrap(position);

        /// <summary>
        /// A new piece of scenery at <paramref name="position"/> (<see cref="SceneryPlace"/>: take <paramref name="altitude"/>
        /// there), holding its definition's wood.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A definition index outside the match's scenery.</exception>
        public bool TryCreateScenery(DefinitionIndex definition, TribeId owner, WorldCoord position, Angle heading, int altitude,
            int variant, out EntityId id)
        {
            if (definition.Value >= Definitions.SceneryCount)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), definition.Value, "No such scenery definition.");
            }
            if (!TryCreate(Scenery, SceneryIndex, definition, owner, out id))
            {
                return false;
            }

            WorldCoord place = SceneryPlace(definition, position);
            ref SceneryData item = ref Scenery.AtSlot(id.Index);
            item.Transform = EntityTransform.Placed(place, altitude, heading);
            item.Definition = definition;
            item.Owner = owner;
            item.Variant = variant;
            item.Wood = Definitions.Scenery(definition).Wood;
            item.Growth = 0;
            item.Reserved = 0;
            item.Age = 0;
            item.Break = SceneryBreak.Whole;
            item.BreakStage = 0;
            item.Sinking = false;
            item.Pitch = 0;
            item.Roll = 0;
            SceneryIndex.Insert(id.Index, CellIndexOf(place));
            _sceneryListener?.OnSceneryCreated(id.Index, item);
            EmitCreated(id, definition, owner);
            return true;
        }

        /// <summary>A new vehicle standing at <paramref name="position"/> (wrapped). False when the pool is at its ceiling.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A definition index outside the match's vehicles.</exception>
        public bool TryCreateVehicle(DefinitionIndex definition, TribeId owner, WorldCoord position, Angle heading, int altitude, out EntityId id)
        {
            if (definition.Value >= Definitions.VehicleCount)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), definition.Value, "No such vehicle definition.");
            }
            if (!TryCreate(Vehicles, VehicleIndex, definition, owner, out id))
            {
                return false;
            }

            WorldCoord wrapped = Metrics.Wrap(position);
            ref VehicleData vehicle = ref Vehicles.AtSlot(id.Index);
            vehicle.Transform = EntityTransform.Placed(wrapped, altitude, heading);
            vehicle.Definition = definition;
            vehicle.Owner = owner;
            vehicle.Health = Definitions.Vehicle(definition).Life;
            vehicle.Riders = 0;
            vehicle.Flags = Populous.Simulation.Vehicles.VehicleFlags.None;
            vehicle.BoardTicks = 0;
            vehicle.Movement = default;
            vehicle.Movement.MoveHeading = heading;
            vehicle.Movement.BodyHeading = heading;
            vehicle.Motion = default;
            VehicleIndex.Insert(id.Index, CellIndexOf(wrapped));
            EmitCreated(id, definition, owner);
            return true;
        }

        /// <summary>
        /// A new effect at <paramref name="position"/> (wrapped), age 0, phase 0; the effect store fills the rest. False when the
        /// pool is at its ceiling.
        /// </summary>
        public bool TryCreateEffect(DefinitionIndex definition, TribeId owner, WorldCoord position, int altitude, out EntityId id)
        {
            if (!TryCreate(Effects, EffectIndex, definition, owner, out id))
            {
                return false;
            }

            WorldCoord wrapped = Metrics.Wrap(position);
            ref EffectData effect = ref Effects.AtSlot(id.Index);
            effect = default;
            effect.Transform = EntityTransform.Placed(wrapped, altitude, default);
            effect.Definition = definition;
            effect.Owner = owner;
            effect.Beneficiary = owner;
            effect.StateOffset = -1;
            effect.ArgsOffset = -1;
            EffectIndex.Insert(id.Index, CellIndexOf(wrapped));
            EmitCreated(id, definition, owner);
            return true;
        }

        /// <summary>Moves a live effect, like <see cref="MoveUnit"/>.</summary>
        public void MoveEffect(EntityId id, WorldCoord position, int altitude, Angle heading, long tick) =>
            Move<EffectData, EffectFields>(Effects, EffectIndex, id, position, altitude, heading, tick);

        /// <summary>Moves a live vehicle, like <see cref="MoveUnit"/>.</summary>
        public void MoveVehicle(EntityId id, WorldCoord position, int altitude, Angle heading, long tick) =>
            Move<VehicleData, VehicleFields>(Vehicles, VehicleIndex, id, position, altitude, heading, tick);

        /// <summary>
        /// Moves a live unit to <paramref name="position"/> (wrapped) during <paramref name="tick"/>: the first move of a
        /// tick keeps the old transform as the previous one (for drawing between ticks; a turn on the spot during a turn step
        /// leaves that step's), and the index follows when the unit crosses into another cell. A stale id throws <see cref="InvalidOperationException"/>.
        /// </summary>
        public void MoveUnit(EntityId id, WorldCoord position, int altitude, Angle heading, long tick)
        {
            int cell = Move<UnitData, UnitFields>(Units, UnitIndex, id, position, altitude, heading, tick);
            UnitTribes.Mark(cell, Units.AtSlot(id.Index).Owner);
        }

        /// <summary>
        /// Turns unit <paramref name="id"/> to <paramref name="heading"/> where it stands, inside a building too (the drum tower's
        /// guard; plan F11.8); its previous heading is kept for the view's interpolation.
        /// </summary>
        public void TurnUnit(EntityId id, Angle heading, long tick)
        {
            ref EntityTransform transform = ref Units.Get(id).Transform;
            if (transform.MovedTick != tick)
            {
                transform.PreviousPosition = transform.Position;
                transform.PreviousAltitude = transform.Altitude;
                transform.PreviousHeading = transform.Heading;
                transform.MovedTick = tick;
            }

            transform.MoveSpan = 1; // any move of a tick is a one-tick move unless its mover says otherwise (locomotion's turn step)

            transform.Heading = heading;
        }

        /// <summary>
        /// Puts unit <paramref name="unit"/> inside <paramref name="building"/> (plan F9.9, D13): out of the units index;
        /// its transform keeps the last position. Nothing happens to a unit already inside.
        /// </summary>
        public void PutUnitInside(EntityId unit, EntityId building)
        {
            ref UnitData data = ref Units.Get(unit);
            if (!data.Inside.IsNone)
            {
                return;
            }

            data.Inside = building;
            UnitIndex.Remove(unit.Index);
        }

        /// <summary>
        /// Seats unit <paramref name="unit"/> in <paramref name="vehicle"/> (plan F12, D3): it stays in the units index where it
        /// is (its seat system places it), only its container changes. Nothing happens to a unit already inside something.
        /// </summary>
        internal void PutUnitInVehicle(EntityId unit, EntityId vehicle)
        {
            ref UnitData data = ref Units.Get(unit);
            if (!data.Inside.IsNone)
            {
                return;
            }

            data.Inside = vehicle;
        }

        /// <summary>Takes unit <paramref name="unit"/> off its vehicle where it sits (it is already in the units index).</summary>
        internal void TakeUnitOffVehicle(EntityId unit)
        {
            ref UnitData data = ref Units.Get(unit);
            if (data.Inside.Kind == EntityKind.Vehicle)
            {
                data.Inside = EntityId.None;
                data.Seat = 0;
            }
        }

        /// <summary>Takes unit <paramref name="unit"/> out of its building at <paramref name="position"/>: back in the units index.</summary>
        public void TakeUnitOut(EntityId unit, WorldCoord position, int altitude, long tick)
        {
            ref UnitData data = ref Units.Get(unit);
            if (data.Inside.Kind != EntityKind.Building)
            {
                return; // a rider is taken off by TakeUnitOffVehicle
            }

            data.Inside = EntityId.None;
            WorldCoord wrapped = Metrics.Wrap(position);
            ref EntityTransform transform = ref data.Transform;
            transform.PreviousPosition = wrapped;
            transform.PreviousAltitude = altitude;
            transform.PreviousHeading = transform.Heading;
            transform.MovedTick = tick;
            transform.MoveSpan = 1;
            transform.Position = wrapped;
            transform.Altitude = altitude;
            data.Destination = wrapped;
            int cell = CellIndexOf(wrapped);
            UnitIndex.Insert(unit.Index, cell);
            UnitTribes.Mark(cell, data.Owner);
        }

        /// <summary>Moves (or turns) a live building, like <see cref="MoveUnit"/>.</summary>
        public void PlaceBuilding(EntityId id, WorldCoord position, int altitude, Angle heading, long tick)
        {
            int cell = Move<BuildingData, BuildingFields>(Buildings, BuildingIndex, id, position, altitude, heading, tick);
            BuildingTribes.Mark(cell, Buildings.AtSlot(id.Index).Owner);
        }

        /// <summary>Moves (or turns) a live piece of scenery, like <see cref="MoveUnit"/>.</summary>
        public void PlaceScenery(EntityId id, WorldCoord position, int altitude, Angle heading, long tick)
        {
            if (_sceneryListener == null)
            {
                Move<SceneryData, SceneryFields>(Scenery, SceneryIndex, id, position, altitude, heading, tick);
                return;
            }

            CellCoord from = Metrics.CellOf(Scenery.Get(id).Transform.Position);
            Move<SceneryData, SceneryFields>(Scenery, SceneryIndex, id, position, altitude, heading, tick);
            CellCoord to = Metrics.CellOf(Scenery.Get(id).Transform.Position);
            if (from.X != to.X || from.Z != to.Z)
            {
                _sceneryListener.OnSceneryMoved(id.Index, from, to);
            }
        }

        /// <summary>Units within <paramref name="radiusUnits"/> of <paramref name="center"/> (see <see cref="SpatialQueries.InRadius{T,TAccess}"/>).</summary>
        public int UnitsInRadius(WorldCoord center, int radiusUnits, FixedList<EntityId> results, TribeId? owner = null) =>
            SpatialQueries.InRadius<UnitData, UnitFields>(Units, UnitIndex, center, radiusUnits, results, owner);

        /// <summary>Vehicles within <paramref name="radiusUnits"/> of <paramref name="center"/>.</summary>
        public int VehiclesInRadius(WorldCoord center, int radiusUnits, FixedList<EntityId> results, TribeId? owner = null) =>
            SpatialQueries.InRadius<VehicleData, VehicleFields>(Vehicles, VehicleIndex, center, radiusUnits, results, owner);

        /// <summary>Buildings whose centre is within <paramref name="radiusUnits"/> of <paramref name="center"/>.</summary>
        public int BuildingsInRadius(WorldCoord center, int radiusUnits, FixedList<EntityId> results, TribeId? owner = null) =>
            SpatialQueries.InRadius<BuildingData, BuildingFields>(Buildings, BuildingIndex, center, radiusUnits, results, owner);

        /// <summary>Scenery within <paramref name="radiusUnits"/> of <paramref name="center"/>.</summary>
        public int SceneryInRadius(WorldCoord center, int radiusUnits, FixedList<EntityId> results, TribeId? owner = null) =>
            SpatialQueries.InRadius<SceneryData, SceneryFields>(Scenery, SceneryIndex, center, radiusUnits, results, owner);

        /// <summary>
        /// Releases every entity whose destruction was requested, in request order (the <see cref="EntityReleaseSystem"/>
        /// only). Each released slot leaves its spatial index and gets a new generation.
        /// </summary>
        internal void ReleasePending(SimContext context)
        {
            while (_destroyQueue.TryDequeue(out EntityId id))
            {
                bool released;
                switch (id.Kind)
                {
                    case EntityKind.Unit:
                        if (_unitRelease != null && Units.IsAlive(id))
                        {
                            _unitRelease.OnUnitReleasing(ref Units.Get(id));
                        }

                        if (_moverRelease != null && Units.IsAlive(id))
                        {
                            _moverRelease.OnMoverReleasing(id, ref Units.Get(id).Movement);
                        }

                        released = Release(Units, UnitIndex, id);
                        break;
                    case EntityKind.Building:
                        if (_buildingRelease != null && Buildings.IsAlive(id))
                        {
                            _buildingRelease.OnBuildingReleasing(id.Index, Buildings.Get(id));
                        }

                        released = Release(Buildings, BuildingIndex, id);
                        break;
                    case EntityKind.Scenery:
                        if (_sceneryListener != null && Scenery.IsAlive(id))
                        {
                            _sceneryListener.OnSceneryReleasing(id.Index, Scenery.Get(id));
                        }

                        released = Release(Scenery, SceneryIndex, id);
                        break;
                    case EntityKind.Vehicle:
                        if (_moverRelease != null && Vehicles.IsAlive(id))
                        {
                            _moverRelease.OnMoverReleasing(id, ref Vehicles.Get(id).Movement);
                        }

                        released = Release(Vehicles, VehicleIndex, id);
                        break;
                    case EntityKind.Effect:
                        if (_effectRelease != null && Effects.IsAlive(id))
                        {
                            _effectRelease.OnEffectReleasing(id, ref Effects.Get(id));
                        }

                        released = Release(Effects, EffectIndex, id);
                        break;
                    default:
                        released = false;
                        break;
                }

                if (released)
                {
                    ReleasedTotal++;
                    if (_events != null)
                    {
                        _events.Emit(EntityDestroyedEvent.Create(_clock.Tick, id));
                    }
                }
            }
        }

        /// <summary>
        /// Adds every pool to a state hash, in a fixed order (units, buildings, scenery): allocator state (generations,
        /// free queue, high water) and every live entity field by field, then the pending destroy queue.
        /// </summary>
        public void AppendTo(ref StateHasher hasher)
        {
            int part = 0;
            AppendTo(ref hasher, null, ref part);
        }

        /// <summary>
        /// <see cref="AppendTo(ref StateHasher)"/> that also stores the running hash after each pool in
        /// <paramref name="prefixes"/> from <paramref name="part"/> on (<see cref="World.HashPartNames"/>, plan F18.1 P2).
        /// </summary>
        internal void AppendTo(ref StateHasher hasher, uint[] prefixes, ref int part)
        {
            Units.AppendTo(ref hasher, default(UnitFields));
            World.MarkPart(ref hasher, prefixes, ref part);
            hasher.Add((uint)_nextTurnSeed | ((uint)_nextBuildingSeed << 8));
            World.MarkPart(ref hasher, prefixes, ref part);
            Buildings.AppendTo(ref hasher, default(BuildingFields));
            World.MarkPart(ref hasher, prefixes, ref part);
            Scenery.AppendTo(ref hasher, default(SceneryFields));
            World.MarkPart(ref hasher, prefixes, ref part);
            Vehicles.AppendTo(ref hasher, default(VehicleFields));
            World.MarkPart(ref hasher, prefixes, ref part);
            Effects.AppendTo(ref hasher, default(EffectFields));
            World.MarkPart(ref hasher, prefixes, ref part);
            hasher.Add(_destroyQueue.Count);
            for (int i = 0; i < _destroyQueue.Count; i++)
            {
                hasher.Add(_destroyQueue[i].Raw);
            }

            World.MarkPart(ref hasher, prefixes, ref part);
        }

        /// <summary>
        /// Writes the registry (plan F17.3): the five pools with their spatial indexes, tribe presence, the seeds,
        /// the destroy queue and the counters.
        /// </summary>
        internal void WriteState(StateWriter writer)
        {
            writer.BeginBlock("entities", 1);
            Units.WriteState(writer, default(UnitStateCodec));
            UnitIndex.WriteState(writer);
            Buildings.WriteState(writer, default(BuildingStateCodec));
            BuildingIndex.WriteState(writer);
            Scenery.WriteState(writer, default(SceneryStateCodec));
            SceneryIndex.WriteState(writer);
            Vehicles.WriteState(writer, default(VehicleStateCodec));
            VehicleIndex.WriteState(writer);
            Effects.WriteState(writer, default(EffectStateCodec));
            EffectIndex.WriteState(writer);
            UnitTribes.WriteState(writer);
            BuildingTribes.WriteState(writer);
            writer.Add(_nextTurnSeed);
            writer.Add(_nextBuildingSeed);
            writer.Add(_lifeSeed);
            writer.Add(ReleasedTotal);
            writer.Add(RefusedTotal);
            writer.Add(_destroyQueue.Count);
            for (int i = 0; i < _destroyQueue.Count; i++)
            {
                writer.Add(_destroyQueue[i]);
            }

            writer.EndBlock();
        }

        /// <summary>Overwrites the registry with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.EnterBlock("entities", 1);
            Units.ReadState(reader, default(UnitStateCodec));
            UnitIndex.ReadState(reader);
            Buildings.ReadState(reader, default(BuildingStateCodec));
            BuildingIndex.ReadState(reader);
            Scenery.ReadState(reader, default(SceneryStateCodec));
            SceneryIndex.ReadState(reader);
            Vehicles.ReadState(reader, default(VehicleStateCodec));
            VehicleIndex.ReadState(reader);
            Effects.ReadState(reader, default(EffectStateCodec));
            EffectIndex.ReadState(reader);
            UnitTribes.ReadState(reader);
            BuildingTribes.ReadState(reader);
            _nextTurnSeed = reader.ReadByte();
            _nextBuildingSeed = reader.ReadByte();
            _lifeSeed = reader.ReadULong();
            ReleasedTotal = reader.ReadLong();
            RefusedTotal = reader.ReadLong();
            _destroyQueue.Clear();
            int queued = reader.ReadCount(1 << 24);
            _destroyQueue.EnsureCapacity(queued);
            for (int i = 0; i < queued; i++)
            {
                _destroyQueue.TryEnqueue(reader.ReadEntityId());
            }

            reader.LeaveBlock();
        }

        /// <summary>
        /// Checks that every index is consistent and lists exactly the live entities of its pool, each in the cell of
        /// its position. For tests and debug checks: walks everything, allocates.
        /// </summary>
        public bool Validate(out string problem) =>
            Validate<UnitData, UnitFields>(Units, UnitIndex, out problem)
            && Validate<BuildingData, BuildingFields>(Buildings, BuildingIndex, out problem)
            && Validate<SceneryData, SceneryFields>(Scenery, SceneryIndex, out problem)
            && Validate<VehicleData, VehicleFields>(Vehicles, VehicleIndex, out problem)
            && Validate<EffectData, EffectFields>(Effects, EffectIndex, out problem);

        private bool TryCreate<T>(EntityPool<T> pool, SpatialIndex index, DefinitionIndex definition, TribeId owner, out EntityId id)
            where T : struct
        {
            if (!pool.TryCreate(out id, out bool grew))
            {
                RefusedTotal++;
                if (_events != null)
                {
                    _events.Emit(EntitySpawnRefusedEvent.Create(_clock.Tick, pool.Kind, definition, owner));
                }
                if (_log.IsEnabled(LogLevel.Warning))
                {
                    _log.Warning(LogCategories.Simulation, pool.Kind + " pool is at its ceiling (" + pool.MaxCapacity + "): creation refused.");
                }
                return false;
            }
            if (grew)
            {
                index.Grow(pool.Capacity);
                if (_events != null)
                {
                    _events.Emit(EntityPoolGrownEvent.Create(_clock.Tick, pool.Kind, pool.Capacity));
                }
            }
            return true;
        }

        private void EmitCreated(EntityId id, DefinitionIndex definition, TribeId owner)
        {
            if (_events != null)
            {
                _events.Emit(EntityCreatedEvent.Create(_clock.Tick, id, definition, owner));
            }
        }

        // Returns the cell index the entity is on now.
        private int Move<T, TAccess>(EntityPool<T> pool, SpatialIndex index, EntityId id, WorldCoord position, int altitude,
            Angle heading, long tick)
            where T : struct
            where TAccess : struct, IEntityAccess<T>
        {
            TAccess access = default;
            ref EntityTransform transform = ref access.TransformOf(ref pool.Get(id));
            WorldCoord wrapped = Metrics.Wrap(position);
            if (transform.MovedTick != tick && transform.IsSliding(tick) && wrapped == transform.Position && altitude == transform.Altitude)
            {
                // Only turned while its turn step is still being drawn (a new walk ordered, a face): the step goes on sliding to its
                // end, or the view would jump there.
                transform.Heading = heading;
                return CellIndexOf(wrapped);
            }

            if (transform.MovedTick != tick)
            {
                transform.PreviousPosition = transform.Position;
                transform.PreviousAltitude = transform.Altitude;
                transform.PreviousHeading = transform.Heading;
                transform.MovedTick = tick;
            }

            transform.MoveSpan = 1; // any move of a tick is a one-tick move unless its mover says otherwise (locomotion's turn step)

            transform.Position = wrapped;
            transform.Altitude = altitude;
            transform.Heading = heading;
            int cell = CellIndexOf(wrapped);
            index.Move(id.Index, cell);
            return cell;
        }

        private static bool Release<T>(EntityPool<T> pool, SpatialIndex index, EntityId id) where T : struct
        {
            if (!pool.IsAlive(id))
            {
                return false;
            }
            index.Remove(id.Index);
            return pool.Release(id);
        }

        private bool Validate<T, TAccess>(EntityPool<T> pool, SpatialIndex index, out string problem)
            where T : struct
            where TAccess : struct, IEntityAccess<T>
        {
            if (!index.Validate(out problem))
            {
                problem = pool.Kind + " index: " + problem;
                return false;
            }
            TAccess access = default;
            int indexed = 0;
            for (int slot = 0; slot < pool.HighWater; slot++)
            {
                if (pool.IsAliveSlot(slot) && access.IsIndexed(in pool.AtSlot(slot)))
                {
                    indexed++;
                }
            }

            if (index.Count != indexed)
            {
                problem = pool.Kind + " index lists " + index.Count + " entries for " + indexed + " indexed live entities";
                return false;
            }

            for (int slot = 0; slot < pool.HighWater; slot++)
            {
                bool alive = pool.IsAliveSlot(slot) && access.IsIndexed(in pool.AtSlot(slot));
                int cell = index.CellOf(slot);
                if (alive != (cell != SpatialIndex.None))
                {
                    string state = alive ? " is alive but not indexed" : " is free but indexed";
                    problem = pool.Kind + " slot " + slot + state;
                    return false;
                }
                if (alive && cell != CellIndexOf(access.TransformOf(ref pool.AtSlot(slot)).Position))
                {
                    problem = pool.Kind + " slot " + slot + " is indexed in cell " + cell + ", not the cell of its position";
                    return false;
                }
            }

            problem = null;
            return true;
        }

        private int CellIndexOf(WorldCoord position) => Metrics.CellIndex(Metrics.CellOf(position));
    }
}
