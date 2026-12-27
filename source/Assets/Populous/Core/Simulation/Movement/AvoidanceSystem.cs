using System;
using Populous.Core.Collections;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Loop;
using Populous.Simulation.Navigation;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// <c>movers.avoidance</c> (plan F7.14, D29–D31), after the locomotion, moving movers only, slot order, per avoidance
    /// group. Walkers: another walker (moving, or standing as an obstacle) whose closest approach in the next 3 turns falls
    /// within the radius bends the course to the right by up to the turn rate (standing people are never pushed; members of
    /// one walking group ignore each other; the move rules still check every step). Vessels: sidestep the same way within
    /// 384 units; another vessel still ahead within 384 holds the vessel (it waits) for up to 12 turns, then it plans again. Flyers: another
    /// flyer in the same cell that is not bouncing sends it away ±256 steps (random side) for 9 turns at 24/32 speed.
    /// </summary>
    public sealed class AvoidanceSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "movers.avoidance";

        private const int Neighbours = 32;

        private readonly World _world;
        private readonly FixedList<EntityId> _near = new FixedList<EntityId>(Neighbours);

        /// <summary>Avoidance for the movers of <paramref name="world"/>.</summary>
        public AvoidanceSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            AvoidanceRules rules = _world.Entities.Definitions.Source.Avoidance;
            if (!rules.Enabled)
            {
                return;
            }

            MoverPools pools = _world.Movers;
            for (int p = 0; p < pools.Count; p++)
            {
                IMoverPool pool = pools[p];
                for (int slot = 0; slot < pool.HighWater; slot++)
                {
                    if (!pool.IsAliveSlot(slot))
                    {
                        continue;
                    }

                    ref MoverState m = ref pool.Mover(slot);
                    if (m.Status != MoveStatus.Following && m.Status != MoveStatus.WaitingForRoute)
                    {
                        continue;
                    }

                    MovementStats stats = pool.Stats(slot);
                    switch (stats.Profile.Avoidance)
                    {
                        case AvoidanceGroup.Walkers:
                            Walker(pool, slot, ref m, stats, rules);
                            break;
                        case AvoidanceGroup.Vessels:
                            Vessel(pool, slot, ref m, stats, rules, context.Tick);
                            break;
                        case AvoidanceGroup.Flyers:
                            Flyer(pool, slot, ref m, stats, rules);
                            break;
                    }
                }
            }
        }

        private void Walker(IMoverPool pool, int slot, ref MoverState m, MovementStats stats, AvoidanceRules rules)
        {
            if (m.Speed == 0 || m.ThroughWalls)
            {
                return; // waiting in its group (an obstacle), or walking straight into or out of a building
            }

            int lookAhead = rules.LookAheadTurns * stats.TicksPerTurn;
            if (Threat(pool, slot, in m, stats.Profile.AvoidanceRadius, lookAhead, AvoidanceGroup.Walkers, out _))
            {
                m.MoveHeading = m.MoveHeading + Math.Max(1, stats.Profile.TurnRate / stats.TicksPerTurn);
            }
        }

        private void Vessel(IMoverPool pool, int slot, ref MoverState m, MovementStats stats, AvoidanceRules rules, long tick)
        {
            // Sidestep first, as walkers do (D30) ...
            int lookAhead = rules.LookAheadTurns * stats.TicksPerTurn;
            if (m.Speed > 0 && Threat(pool, slot, in m, stats.Profile.AvoidanceRadius, lookAhead, AvoidanceGroup.Vessels, out _))
            {
                m.MoveHeading = m.MoveHeading + Math.Max(1, stats.Profile.TurnRate / stats.TicksPerTurn);
            }

            // ... and wait while another vessel is still in the way within 384 units (the lower id gives way, so two
            // vessels never wait for each other); after 12 turns plan again.
            WorldCoord at = pool.Transform(slot).Position;
            _near.Clear();
            int count = Math.Min(_world.Entities.VehiclesInRadius(at, stats.Profile.AvoidanceRadius, _near), _near.Count);
            EntityId self = pool.IdAt(slot);
            bool blocked = false;
            for (int i = 0; i < count && !blocked; i++)
            {
                EntityId other = _near[i];
                if (other == self || !_world.Movers.TryGet(other, out IMoverPool otherPool, out int otherSlot))
                {
                    continue;
                }

                blocked = otherPool.Stats(otherSlot).Profile.Avoidance == AvoidanceGroup.Vessels && other.Raw < self.Raw
                    && Ahead(at, m.MoveHeading, otherPool.Transform(otherSlot).Position);
            }

            if (!blocked)
            {
                m.WaitTicks = 0;
                return;
            }

            if (++m.WaitTicks > rules.VesselWaitTurns * stats.TicksPerTurn)
            {
                m.WaitTicks = 0;
                MovementOrders.Request(_world, self, ref m, stats, pool.Owner(slot), PathRequestKind.Replan);
            }
        }

        // Closest approach (F7.14 walkers and vessels): another mover of the group — moving, or standing as an obstacle —
        // that comes within the radius in the next lookAhead ticks, or is within it now and ahead. Members of the same
        // walking group keep their places instead and are ignored.
        private bool Threat(IMoverPool pool, int slot, in MoverState m, int radius, int lookAhead, AvoidanceGroup group, out EntityId threat)
        {
            threat = EntityId.None;
            WorldCoord at = pool.Transform(slot).Position;
            int reach = radius + (int)(((long)m.Speed * lookAhead * 2) >> WorldCoord.SubUnitBits);
            _near.Clear();
            int count = pool.Kind == EntityKind.Unit
                ? _world.Entities.UnitsInRadius(at, reach, _near)
                : _world.Entities.VehiclesInRadius(at, reach, _near);
            count = Math.Min(count, _near.Count);
            EntityId self = pool.IdAt(slot);
            long vx = ((long)m.MoveHeading.Sin().Raw * m.Speed) >> 16;
            long vz = ((long)m.MoveHeading.Cos().Raw * m.Speed) >> 16;
            long r = (long)radius << WorldCoord.SubUnitBits;
            long best = long.MaxValue;
            for (int i = 0; i < count; i++)
            {
                EntityId other = _near[i];
                if (other == self || !_world.Movers.TryGet(other, out IMoverPool otherPool, out int otherSlot)
                    || otherPool.Stats(otherSlot).Profile.Avoidance != group)
                {
                    continue;
                }

                MoverState o = otherPool.Mover(otherSlot);
                if (m.Formation != 0 && o.Formation == m.Formation)
                {
                    continue;
                }

                WorldOffset p = _world.Map.Metrics.Offset(at, otherPool.Transform(otherSlot).Position);
                long ovx = 0;
                long ovz = 0;
                if (o.IsMoving)
                {
                    ovx = ((long)o.MoveHeading.Sin().Raw * o.Speed) >> 16;
                    ovz = ((long)o.MoveHeading.Cos().Raw * o.Speed) >> 16;
                }

                long rvx = ovx - vx;
                long rvz = ovz - vz;
                long dot = (p.RawX * rvx) + (p.RawZ * rvz);
                long speed2 = (rvx * rvx) + (rvz * rvz);
                long t = speed2 > 0 && dot < 0 ? Math.Min(-dot / speed2, lookAhead) : 0;
                long cx = p.RawX + (rvx * t);
                long cz = p.RawZ + (rvz * t);
                if ((cx * cx) + (cz * cz) >= r * r)
                {
                    continue;
                }

                if (t == 0 && !Ahead(at, m.MoveHeading, otherPool.Transform(otherSlot).Position))
                {
                    continue; // overlapping but behind: it is the other one's turn to give way
                }

                if (t < best)
                {
                    best = t;
                    threat = other;
                }
            }

            return !threat.IsNone;
        }
        private void Flyer(IMoverPool pool, int slot, ref MoverState m, MovementStats stats, AvoidanceRules rules)
        {
            if (m.BounceTicks > 0)
            {
                return;
            }

            WorldCoord at = pool.Transform(slot).Position;
            MapMetrics map = _world.Map.Metrics;
            CellCoord cell = map.CellOf(at);
            _near.Clear();
            int count = Math.Min(_world.Entities.VehiclesInRadius(at, MapMetrics.UnitsPerCell, _near), _near.Count);
            EntityId self = pool.IdAt(slot);
            for (int i = 0; i < count; i++)
            {
                EntityId other = _near[i];
                if (other == self || !_world.Movers.TryGet(other, out IMoverPool otherPool, out int otherSlot))
                {
                    continue;
                }

                if (otherPool.Stats(otherSlot).Profile.Avoidance != AvoidanceGroup.Flyers || otherPool.Mover(otherSlot).BounceTicks > 0
                    || map.CellOf(otherPool.Transform(otherSlot).Position) != cell)
                {
                    continue;
                }

                m.BounceTicks = (byte)Math.Min(255, rules.BounceTurns * stats.TicksPerTurn);
                m.MoveHeading = m.MoveHeading + (_world.Rng.NextBool() ? 256 : -256);
                return;
            }
        }

        // True when <paramref name="other"/> is in front of a mover at <paramref name="at"/> facing <paramref name="heading"/>.
        private bool Ahead(WorldCoord at, Angle heading, WorldCoord other)
        {
            WorldOffset d = _world.Map.Metrics.Offset(at, other);
            long dot = ((long)heading.Sin().Raw * d.RawX) + ((long)heading.Cos().Raw * d.RawZ);
            return dot > 0;
        }
    }
}
