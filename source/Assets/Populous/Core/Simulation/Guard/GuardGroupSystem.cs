using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Guard
{
    /// <summary>
    /// <c>guard.groups</c>: once per game turn, counts each ring's guards near their post, moves the ring on
    /// (<see cref="GuardGroups.Update"/>) and sends the guards after their slots in a straight line. Only when their number
    /// changes, or one takes another's place, do they take new slots, each the nearest one free, in unit slot order; between
    /// changes a guard keeps its slot, so the ring turns as one. A ring without guards is freed; every 2 turns it scans each
    /// guarded area for enemies (F11.4). Runs after the activities.
    /// </summary>
    public sealed class GuardGroupSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "guard.groups";

        /// <summary>Turns between two scans of a guarded area for enemies (plan F11.4).</summary>
        public const int ScanEveryTurns = 2;

        private readonly World _world;
        private readonly WorldCoord[] _slots = new WorldCoord[GuardGroups.MaxSlots];
        private readonly bool[] _taken = new bool[GuardGroups.MaxSlots];
        private int[] _counts = new int[16];
        private int[] _first = new int[16];
        private int[] _last = new int[16];
        private int[] _next = new int[64];
        private bool[] _joined = new bool[16];

        /// <summary>The system for <paramref name="world"/>.</summary>
        public GuardGroupSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if (context.Tick % _world.ActivityTicksPerTurn != 0 || !_world.GuardGroups.AnyActive)
            {
                return;
            }

            GuardGroups groups = _world.GuardGroups;
            Gather(groups);
            bool scan = (context.Tick / _world.ActivityTicksPerTurn) % ScanEveryTurns == 0;
            int area = _world.Armageddon.Charged ? _world.Definitions.Source.Armageddon.ChargeCells : groups.Rules.AreaCells;
            for (int i = 0; i < groups.Capacity; i++)
            {
                if (!groups[i].Active)
                {
                    continue;
                }

                ref GuardGroup g = ref groups[i];
                bool changed = g.Guards != _counts[i] || _joined[i];
                int wave = GuardGroups.WaveSlot(in g);
                bool moved = groups.Update(i, _counts[i], _world.Rng);
                if (_counts[i] > 0 && (moved || changed))
                {
                    Place(groups, i, changed, wave, context.Tick);
                }

                if (scan)
                {
                    // An enemy in the guarded area sets the group's alert.
                    g.Alerted = _world.AttackTargets.TryFirst(g.Tribe, Populous.Data.Definitions.UnitRole.Brave, false, true,
                        Orders.AttackOptions.None, g.Point, area, out _);
                }
            }
        }

        // The guards of each ring near its post, as a list by unit slot.
        private void Gather(GuardGroups groups)
        {
            EntityPool<UnitData> units = _world.Entities.Units;
            if (_counts.Length < groups.Capacity)
            {
                _counts = new int[groups.Capacity];
                _first = new int[groups.Capacity];
                _last = new int[groups.Capacity];
                _joined = new bool[groups.Capacity];
            }

            if (_next.Length < units.HighWater)
            {
                _next = new int[Math.Max(units.HighWater, _next.Length * 2)];
            }

            Array.Clear(_counts, 0, _counts.Length);
            Array.Clear(_joined, 0, _joined.Length);
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref UnitData unit = ref units.AtSlot(slot);
                int group = unit.Activity.SubTimer - 1;
                if (unit.Activity.Kind != ActivityKinds.Guard || unit.Activity.Step == GuardActivity.ToPostStep || group < 0 || group >= groups.Capacity
                    || !groups[group].Active || !GuardActivity.IsNearPost(_world, unit.Transform.Position, groups[group].Point))
                {
                    continue;
                }

                if (_counts[group]++ == 0)
                {
                    _first[group] = slot;
                }
                else
                {
                    _next[_last[group]] = slot;
                }

                _last[group] = slot;
                _joined[group] |= GuardActivity.SlotOf(in unit.Activity) == GuardActivity.NoSlot;
            }
        }

        private void Place(GuardGroups groups, int index, bool changed, int wave, long tick)
        {
            EntityPool<UnitData> units = _world.Entities.Units;
            ref GuardGroup g = ref groups[index];
            int slots = GuardGroups.SlotsOf(g.Guards);
            GuardRing ring = GuardRing.Around(_world, g.Point, g.Radius);
            for (int i = 0; i < slots; i++)
            {
                _slots[i] = groups.SlotOf(index, i, _world.Map.Metrics, in ring);
                _taken[i] = false;
            }

            int free = slots;
            int unitSlot = _first[index];
            for (int n = 0; n < _counts[index]; n++, unitSlot = _next[unitSlot])
            {
                ref UnitData unit = ref units.AtSlot(unitSlot);
                if (changed)
                {
                    GuardActivity.SetSlot(ref unit.Activity, free > 0 ? TakeNearest(unit.Transform.Position, slots) : _world.Rng.NextInt(slots));
                    free--;
                }

                int own = GuardActivity.SlotOf(in unit.Activity) % slots;
                EntityId id = units.IdAt(unitSlot);
                if (!IdleMoves.WithinBox(_world, unit.Transform.Position, _slots[own], GuardActivity.OnSlotUnits))
                {
                    MovementOrders.BeginStraight(_world, id, _slots[own], tick, throughWalls: false);
                    GuardActivity.Follow(ref unit);
                }
                else if (own == wave && unit.Activity.Step == GuardActivity.StandStep)
                {
                    GuardActivity.Hop(ref unit, tick);
                }
            }
        }

        private int TakeNearest(WorldCoord from, int slots)
        {
            int best = 0;
            long bestDistance = long.MaxValue;
            for (int i = 0; i < slots; i++)
            {
                if (_taken[i])
                {
                    continue;
                }

                WorldOffset d = _world.Map.Metrics.Offset(from, _slots[i]);
                long distance = ((long)d.RawX * d.RawX) + ((long)d.RawZ * d.RawZ);
                if (distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            _taken[best] = true;
            return best;
        }
    }
}
