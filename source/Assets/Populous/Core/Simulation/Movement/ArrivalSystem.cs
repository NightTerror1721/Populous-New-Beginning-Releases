using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// <c>movers.arrival</c> (plan F7.11): every 4 ticks, cells whose people changed lay them out again after their delay
    /// (each walks to its new place); every tick, standing vehicles slide straight to their settle point at 12 units per
    /// turn without turning, then every 32 turns turn their body toward the shore direction at 11 steps per turn
    /// (snapping under 12); in open water they keep their heading (D27).
    /// </summary>
    public sealed class ArrivalSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "movers.arrival";

        private const int SnapSteps = 12;

        private readonly World _world;
        private readonly MoveRules _rules;

        /// <summary>Arrival for the movers of <paramref name="world"/>.</summary>
        public ArrivalSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _rules = new MoveRules(world.Navigation, new Terrain.TerrainSampler(world.Map));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if ((context.Tick & 3) == 0)
            {
                Relayout(context.Tick);
            }

            Settle(context);
        }

        private void Relayout(long tick)
        {
            WaitingSpaces waiting = _world.Waiting;
            int cells = _world.Map.Metrics.CellCount;
            for (int cell = 0; cell < cells; cell++)
            {
                int due = waiting.RelayoutAt(cell);
                if (due == 0 || due > tick)
                {
                    continue;
                }

                waiting.ClearRelayout(cell);
                int count = waiting.CountAt(cell);
                for (int i = 0; i < count; i++)
                {
                    if (!_world.Movers.TryGet(waiting.MemberAt(cell, i), out IMoverPool pool, out int slot))
                    {
                        continue;
                    }

                    ref MoverState m = ref pool.Mover(slot);
                    if (m.Status != MoveStatus.Idle && m.Status != MoveStatus.ToSlot)
                    {
                        continue;
                    }

                    m.SlotIndex = (byte)i;
                    m.Goal = waiting.SlotPoint(cell, i, count);
                    if (pool.Transform(slot).Position != m.Goal)
                    {
                        m.Route = RouteRef.Direct;
                        m.Status = MoveStatus.ToSlot;
                        m.FaceTicks = 0;
                        m.Speed = m.CruiseSpeed > 0 ? m.CruiseSpeed : pool.Stats(slot).BaseSpeed;
                        pool.SetMoving(slot, true, tick);
                    }
                }
            }
        }

        private void Settle(SimContext context)
        {
            EntityRegistry entities = _world.Entities;
            VehicleMotionRules rules = entities.Definitions.Source.VehicleMotion;
            MapMetrics map = _world.Map.Metrics;
            IMoverPool pool = _world.Movers[1];
            for (int slot = 0; slot < entities.Vehicles.HighWater; slot++)
            {
                if (!entities.Vehicles.IsAliveSlot(slot))
                {
                    continue;
                }

                ref VehicleData vehicle = ref entities.Vehicles.AtSlot(slot);
                if (vehicle.Motion.Motion != VehicleMotion.Stand || vehicle.Motion.SubState == 0 || vehicle.Movement.IsMoving)
                {
                    continue;
                }

                int ticks = pool.Stats(slot).TicksPerTurn;
                WorldCoord at = vehicle.Transform.Position;
                if (vehicle.Motion.SubState == 1)
                {
                    // Straight slide, no turning.
                    long step = (long)rules.SettleSpeed * 256 / ticks;
                    WorldOffset to = map.Offset(at, vehicle.Motion.SettlePoint);
                    long distance = (long)IntMath.Sqrt((ulong)(((long)to.RawX * to.RawX) + ((long)to.RawZ * to.RawZ)));
                    WorldCoord next = distance <= step
                        ? vehicle.Motion.SettlePoint
                        : map.Wrap(at + WorldOffset.FromRaw((int)(to.RawX * step / distance), (int)(to.RawZ * step / distance)));
                    if (distance <= step)
                    {
                        vehicle.Motion.SubState = 2;
                    }

                    Definitions.MovementStats stats = pool.Stats(slot);
                    if (stats.Domain == MovementDomain.Sea && _rules.Check(stats.Domain, stats.LayerIndex, true, at, next) != MoveBlock.None)
                    {
                        // A boat that glided to a stop by the shore slides no further than a sailing step may go (MoveRules, as on
                        // its approach leg): the straight line to its shore point can cut the corner of a land cell, where it
                        // would be stranded.
                        vehicle.Motion.SubState = 2;
                        continue;
                    }

                    pool.Move(slot, next, vehicle.Transform.Altitude, vehicle.Movement.BodyHeading, context.Tick);
                    continue;
                }

                // Shore alignment every AlignEveryTurns.
                if (vehicle.Motion.AlignTimer > 0)
                {
                    vehicle.Motion.AlignTimer--;
                    continue;
                }

                Angle body = vehicle.Movement.BodyHeading;
                Angle shore = Arrival.ShoreDirection(_world.Map, map.CellOf(at), body);
                int diff = body.DeltaTo(shore);
                if (Math.Abs(diff) < SnapSteps)
                {
                    body = shore;
                    vehicle.Motion.AlignTimer = (ushort)(rules.AlignEveryTurns * ticks);
                }
                else
                {
                    int k = (int)((context.Tick + slot) % ticks);
                    body = body + Definitions.TurnSpread.Share(Math.Sign(diff) * rules.AlignRate, k, ticks);
                }

                vehicle.Movement.BodyHeading = body;
                vehicle.Movement.MoveHeading = body;
                pool.Move(slot, at, vehicle.Transform.Altitude, body, context.Tick);
            }
        }
    }
}
