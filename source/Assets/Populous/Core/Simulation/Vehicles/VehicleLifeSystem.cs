using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;
using Populous.Simulation.Movement;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Vehicles
{
    /// <summary>
    /// <c>vehicles.life</c>, after <c>vehicles.crew</c>, vehicle pool in slot order, once a turn. Life is the vehicle's health
    /// and its idle timer in one counter (D5): −1 a turn, back to full while it moves (an empty boat's drift to the shore too:
    /// speed ≠ 0) or carries anyone (<c>refillWhenMoving</c>), so an empty idle one dies after its life in turns and a manned
    /// one only to a hit that takes the rest (<see cref="Units.VehicleHarm"/>). At 0 it is wrecked (out of service, stopped): a
    /// boat on water sinks (<c>sinkStep</c> down and <c>sinkPitchStep</c> of pitch a turn up to <c>sinkPitchMax</c>, removed
    /// <c>sinkRemoveDepth</c> under the surface); a balloon rises <c>burstRise</c> a turn and blows up at <c>burstAt</c>; a
    /// boat on land blows up at once. Blowing up spawns the definition's <c>wreckEffect</c> (simple blast and its sound). On
    /// removal every rider is thrown out toward the disembark point: the water or the fall does the rest.
    /// </summary>
    public sealed class VehicleLifeSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "vehicles.life";

        private readonly World _world;

        /// <summary>Vehicles' life for <paramref name="world"/>.</summary>
        public VehicleLifeSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <summary>Suffix of a vehicle's ride cue after its id (<c>boat-ride</c>, <c>balloon-ride</c>; a recipe gives it its loop).</summary>
        public const string RideCueSuffix = "-ride";

        /// <summary>True while <paramref name="vehicle"/> is wrecked (sinking or rising to burst): out of everyone's hands.</summary>
        public static bool IsWrecked(in VehicleData vehicle) =>
            vehicle.Motion.Motion == VehicleMotion.Sinking || vehicle.Motion.Motion == VehicleMotion.Rising;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if (context.Tick % _world.ActivityTicksPerTurn != 0)
            {
                return;
            }

            EntityPool<VehicleData> vehicles = _world.Entities.Vehicles;
            VehicleRules rules = _world.Definitions.Source.VehicleRules;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!vehicles.IsAliveSlot(slot) || vehicles.IsDestroyRequested(vehicles.IdAt(slot)))
                {
                    continue;
                }

                ref VehicleData vehicle = ref vehicles.AtSlot(slot);
                switch (vehicle.Motion.Motion)
                {
                    case VehicleMotion.Sinking:
                        Sink(slot, ref vehicle, rules, context);
                        continue;
                    case VehicleMotion.Rising:
                        Rise(slot, ref vehicle, rules, context);
                        continue;
                }

                if (vehicle.Motion.Motion == VehicleMotion.Travel)
                {
                    RideSound(slot, in vehicle, context);
                }

                if (vehicle.Health > 0)
                {
                    if (rules.RefillWhenMoving != 0 && (vehicle.Movement.IsMoving || vehicle.Riders > 0))
                    {
                        vehicle.Health = _world.Definitions.Vehicle(vehicle.Definition).Definition.Life;
                    }
                    else
                    {
                        vehicle.Health--;
                    }
                }

                if (vehicle.Health <= 0)
                {
                    Wreck(slot, ref vehicle, context);
                }
            }
        }

        private void RideSound(int slot, in VehicleData vehicle, SimContext context)
        {
            int[] cues = _world.Definitions.Content.VehicleRideCues;
            int cue = vehicle.Definition.Value < cues.Length ? cues[vehicle.Definition.Value] : -1;
            if (context.Events != null && cue >= 0)
            {
                context.Events.Emit(Events.EffectEvents.CueEvent(context.Tick, _world.Entities.Vehicles.IdAt(slot), cue, 0, 0, vehicle.Transform.Position));
            }
        }

        // Life out: stopped, nobody may board; sinks, rises or blows up at once.
        private void Wreck(int slot, ref VehicleData vehicle, SimContext context)
        {
            EntityId id = _world.Entities.Vehicles.IdAt(slot);
            if (vehicle.Movement.IsMoving)
            {
                MovementOrders.Stop(_world, id, context.Tick);
                vehicle = ref _world.Entities.Vehicles.AtSlot(slot);
            }

            vehicle.Health = 0;
            vehicle.Flags |= VehicleFlags.OutOfService;
            vehicle.Flags &= ~VehicleFlags.LeaveAll;
            bool sinks = _world.Definitions.Vehicle(vehicle.Definition).Definition.Death == VehicleDefinition.SinkDeath;
            vehicle.Motion.SubState = 0;
            vehicle.Motion.Timer = 0;
            if (sinks && OnWater(id, in vehicle))
            {
                vehicle.Motion.Motion = VehicleMotion.Sinking;
                vehicle.Motion.Tilt = 0;
                context.Events?.Emit(VehicleEvents.WreckedEvent(context.Tick, id, vehicle.Owner, VehicleEvents.WreckSink));
                return;
            }

            vehicle.Motion.Motion = VehicleMotion.Rising;
            context.Events?.Emit(VehicleEvents.WreckedEvent(context.Tick, id, vehicle.Owner, VehicleEvents.WreckRise));
            if (sinks)
            {
                Remove(slot, ref vehicle, true, context); // a boat on land blows up at once
            }
        }

        private void Sink(int slot, ref VehicleData vehicle, VehicleRules rules, SimContext context)
        {
            EntityId id = _world.Entities.Vehicles.IdAt(slot);
            int surface = new TerrainSampler(_world.Map).HeightAt(vehicle.Transform.Position);
            int altitude = vehicle.Transform.Altitude - rules.SinkStep;
            vehicle.Motion.Tilt = (short)Math.Min(rules.SinkPitchMax, vehicle.Motion.Tilt + rules.SinkPitchStep);
            if (altitude < surface - rules.SinkRemoveDepth)
            {
                Remove(slot, ref vehicle, false, context);
                return;
            }

            _world.Entities.MoveVehicle(id, vehicle.Transform.Position, altitude, vehicle.Transform.Heading, context.Tick);
        }

        private void Rise(int slot, ref VehicleData vehicle, VehicleRules rules, SimContext context)
        {
            EntityId id = _world.Entities.Vehicles.IdAt(slot);
            int altitude = vehicle.Transform.Altitude + rules.BurstRise;
            if (altitude >= rules.BurstAt)
            {
                _world.Entities.MoveVehicle(id, vehicle.Transform.Position, Math.Min(altitude, rules.BurstAt), vehicle.Transform.Heading, context.Tick);
                vehicle = ref _world.Entities.Vehicles.AtSlot(slot);
                Remove(slot, ref vehicle, true, context);
                return;
            }

            _world.Entities.MoveVehicle(id, vehicle.Transform.Position, altitude, vehicle.Transform.Heading, context.Tick);
        }

        // Removal: every rider thrown out, the wreck effect when it blew up, then the vehicle released.
        private void Remove(int slot, ref VehicleData vehicle, bool exploded, SimContext context)
        {
            EntityId id = _world.Entities.Vehicles.IdAt(slot);
            TribeId owner = vehicle.Owner;
            WorldCoord at = vehicle.Transform.Position;
            string effect = _world.Definitions.Vehicle(vehicle.Definition).Definition.WreckEffect;
            _world.Crew.LeaveAll(_world, id, true, context.Tick, context.Events);
            if (exploded && effect != null && _world.Definitions.Content.TryFindEffect(effect, out int index))
            {
                _world.EffectServices.Spawner.Spawn(index, new EffectSpawn { Owner = owner, Target = at });
            }

            context.Events?.Emit(VehicleEvents.DestroyedEvent(context.Tick, id, owner, exploded));
            _world.Entities.RequestDestroy(id);
        }

        // A vessel's sea layer holds water under it.
        private bool OnWater(EntityId id, in VehicleData vehicle)
        {
            if (!_world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                return false;
            }

            MovementStats stats = pool.Stats(slot);
            return stats.Domain == MovementDomain.Sea
                && _world.Navigation[stats.LayerIndex].Grid.HasMedium(_world.Navigation.Metrics.NodeOf(vehicle.Transform.Position));
        }
    }
}
