using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Navigation;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// <c>vehicles.motion</c> (plan F7.12, D28), vehicle pool in slot order. Stand ↔ Travel follow the movement (orders and
    /// arrival). Every 64 turns an empty vessel (always empty in F7) standing away from a shore spot drifts to the nearest one
    /// at speed 8 (or to a random point 4,096 away when there is none), re-targeting after 128 or 64 turns; an order wins. A
    /// vessel left on land is <see cref="VehicleMotion.Stranded"/>: it stops and rolls onto its side (in the original: the roll
    /// it had, or ±1 at random, grows at 8 per turn to 512 or 1,536, a quarter turn), and stands upright again when water
    /// returns (the original keeps the roll until it turns). A wrecked one (sinking, rising) is <c>vehicles.life</c>'s. A
    /// balloon at rest keeps climbing or sinking to its cruise height.
    /// </summary>
    public sealed class VehicleMotionSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "vehicles.motion";

        private const int ShoreSearchRing = 64;
        private const int OnItsSide = Angle.StepsPerTurn / 4;

        private readonly World _world;
        private readonly Terrain.TerrainSampler _ground;

        /// <summary>Vehicle states for <paramref name="world"/>.</summary>
        public VehicleMotionSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _ground = new Terrain.TerrainSampler(world.Map);
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            EntityRegistry entities = _world.Entities;
            IMoverPool pool = _world.Movers[1];
            VehicleMotionRules rules = entities.Definitions.Source.VehicleMotion;
            for (int slot = 0; slot < entities.Vehicles.HighWater; slot++)
            {
                if (!entities.Vehicles.IsAliveSlot(slot))
                {
                    continue;
                }

                ref VehicleData vehicle = ref entities.Vehicles.AtSlot(slot);
                if (Vehicles.VehicleLifeSystem.IsWrecked(in vehicle))
                {
                    continue; // sinking or rising to burst: vehicles.life moves it
                }

                MovementStats stats = pool.Stats(slot);
                if (stats.Domain != MovementDomain.Sea)
                {
                    if (stats.Profile.Height == HeightMode.Flight && !vehicle.Movement.IsMoving)
                    {
                        Hover(pool, slot, ref vehicle, stats, context.Tick);
                    }

                    continue;
                }

                int ticks = stats.TicksPerTurn;
                NavLayer sea = _world.Navigation[stats.LayerIndex];
                int node = _world.Navigation.Metrics.NodeOf(vehicle.Transform.Position);
                // On water: water at the node and not a land-class cell (in the original: a boat on a land-class cell is
                // stranded; a coast cell is fine). Sailing never takes it onto one (MoveRules); a push can.
                bool water = sea.Grid.HasMedium(node) && !IsLandCell(vehicle.Transform.Position);
                switch (vehicle.Motion.Motion)
                {
                    case VehicleMotion.Stranded:
                        if (water)
                        {
                            vehicle.Motion.Motion = VehicleMotion.Stand;
                            vehicle.Movement.Roll = 0;
                        }
                        else
                        {
                            vehicle.Movement.Roll = RollOntoSide(vehicle.Movement.Roll, TurnSpread.Share(rules.StrandTiltRate, (int)((context.Tick + slot) % ticks), ticks));
                        }

                        continue;
                    case VehicleMotion.DriftToShore:
                        if (!water)
                        {
                            Strand(pool, slot, ref vehicle, context.Tick, context.Events);
                        }
                        else if (vehicle.Motion.Timer > 0 && --vehicle.Motion.Timer == 0 && vehicle.Movement.IsMoving)
                        {
                            StartDrift(pool, slot, ref vehicle, sea, node, rules, ticks, context.Tick);
                        }

                        continue;
                }

                if (!water)
                {
                    Strand(pool, slot, ref vehicle, context.Tick, context.Events);
                    continue;
                }

                if (vehicle.Motion.Motion != VehicleMotion.Stand || vehicle.Movement.IsMoving || vehicle.Riders > 0)
                {
                    continue; // only an empty vessel drifts to the shore (F12: one with riders waits for them)
                }

                if (vehicle.Motion.IdleCheck > 0)
                {
                    vehicle.Motion.IdleCheck--;
                    continue;
                }

                vehicle.Motion.IdleCheck = (ushort)(rules.IdleCheckTurns * ticks);
                if (!sea.Regions.IsShoreNode(node))
                {
                    StartDrift(pool, slot, ref vehicle, sea, node, rules, ticks, context.Tick);
                }
            }
        }

        // A balloon at rest keeps to its cruise height like one travelling (and it sets it again until the height is reached;
        // standing, its look-ahead is its own point): ground + cruise height (over building cells the structure one), and ours,
        // the models' tops around it (FlightClearance). So one made at a hut, set down by a blast, under ground that rose or
        // left by its riders climbs back instead of staying low, inside a building.
        private void Hover(IMoverPool pool, int slot, ref VehicleData vehicle, MovementStats stats, long tick)
        {
            ref MoverState m = ref vehicle.Movement;
            int ticks = Math.Max(1, stats.TicksPerTurn);
            if (m.PushX != 0 || m.PushZ != 0 || m.PushY != 0 || m.Spin != 0 || m.IsOffFeet || ((tick + pool.TurnPhase(slot)) % ticks) != 0)
            {
                return; // a push flies it (PushPhysics); the height is kept once a turn, on its turn tick
            }

            FlightProfile flight = stats.Profile.Flight;
            WorldCoord at = vehicle.Transform.Position;
            int target = Math.Max(HeightControl.FlightTarget(in _ground, flight, at, m.MoveHeading, 0),
                FlightClearance.Target(_world, flight, at, m.MoveHeading, 0));
            int altitude = vehicle.Transform.Altitude;
            int climb = HeightControl.FlightClimb(flight, altitude, target);
            if (climb == 0)
            {
                return;
            }

            pool.Move(slot, at, Math.Max(_ground.HeightAt(at), altitude + climb), m.BodyHeading, tick);
            pool.Transform(slot).MoveSpan = (byte)Math.Min(byte.MaxValue, ticks); // slid over the turn, as a travelling step
        }

        private void Strand(IMoverPool pool, int slot, ref VehicleData vehicle, long tick, ISimEventWriter events)
        {
            if (vehicle.Movement.IsMoving)
            {
                MovementOrders.Stop(_world, pool.IdAt(slot), tick);
            }

            vehicle.Motion.Motion = VehicleMotion.Stranded;
            vehicle.Motion.SubState = 0;
            if (vehicle.Riders > 0)
            {
                _world.Crew.LeaveAll(_world, pool.IdAt(slot), true, tick, events); // Everyone off
            }

            if (vehicle.Movement.Roll == 0)
            {
                vehicle.Movement.Roll = (short)(_world.Rng.NextInt(2) == 0 ? -1 : 1); // A side at random
            }
        }

        private bool IsLandCell(WorldCoord at)
        {
            Terrain.CellTerrain cell = _world.Map.Cells[_world.Map.Metrics.CellOf(at)];
            return Terrain.ShoreShapes.ClassOf(cell.Shore) == Terrain.TerrainClass.Land;
        }

        /// <summary>A roll (signed steps) <paramref name="rate"/> closer to lying on its side, the side it already leans to.</summary>
        internal static short RollOntoSide(short roll, int rate)
        {
            if (roll > 0)
            {
                return (short)Math.Min(OnItsSide, roll + rate);
            }

            return roll < 0 ? (short)Math.Max(-OnItsSide, roll - rate) : roll;
        }

        private void StartDrift(IMoverPool pool, int slot, ref VehicleData vehicle, NavLayer sea, int node, VehicleMotionRules rules, int ticks, long tick)
        {
            NavMetrics m = _world.Navigation.Metrics;
            int shore = sea.Regions.ClosestShoreNode(node, node, ShoreSearchRing);
            WorldCoord target;
            if (shore >= 0)
            {
                target = m.CenterOf(shore);
                vehicle.Motion.Timer = (ushort)(rules.DriftRetargetFoundTurns * ticks);
            }
            else
            {
                Angle angle = Angle.FromSteps(_world.Rng.NextInt(Angle.StepsPerTurn));
                long range = (long)rules.DriftRange << WorldCoord.SubUnitBits;
                target = _world.Map.Metrics.Wrap(vehicle.Transform.Position + WorldOffset.FromRaw(
                    (int)((angle.Sin().Raw * range) >> 16), (int)((angle.Cos().Raw * range) >> 16)));
                vehicle.Motion.Timer = (ushort)(rules.DriftRetargetTurns * ticks);
            }

            ref MoverState mover = ref vehicle.Movement;
            MovementOrders.ReleaseRoute(_world, pool.IdAt(slot), ref mover);
            mover.Goal = target;
            mover.RequestedGoal = target;
            mover.Approach = shore >= 0;
            mover.Route = RouteRef.Direct;
            mover.Status = MoveStatus.Following;
            mover.CruiseSpeed = rules.DriftSpeed * 256 / ticks;
            vehicle.Motion.Motion = VehicleMotion.DriftToShore;
            vehicle.Motion.SubState = 0;
            vehicle.Motion.DriftTarget = target;
        }
    }
}
