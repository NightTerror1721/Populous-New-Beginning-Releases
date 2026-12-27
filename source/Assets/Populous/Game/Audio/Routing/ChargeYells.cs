using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;

namespace Populous.Audio.Routing
{
    /// <summary>
    /// The charge yells: every <c>everyTurns</c> turns each attacker walking to its target (not firewarriors) joins the group
    /// of that target, counted again only after <c>cooldownTurns</c> unseen, and the group keeps its smallest distance; a new
    /// group needs one farther than <c>far</c> (at most <c>groups</c>). A group whose nearest attacker comes within <c>near</c>
    /// yells by its size (1, 2, 3, 4+) at its first attacker and is dropped. Presentation state only: the simulation never sees
    /// it.
    /// </summary>
    public sealed class ChargeYells
    {
        private readonly Group[] _groups;
        private readonly int _near;
        private readonly int _far;
        private readonly int _everyTurns;
        private readonly int _cooldownTurns;
        private long[] _seen = Array.Empty<long>();
        private EntityId[] _seenId = Array.Empty<EntityId>();
        private int _count;

        /// <summary>Yells with the original's numbers unless given.</summary>
        public ChargeYells(int near = 0x600, int far = 0xa00, int groups = 8, int everyTurns = 4, int cooldownTurns = 16)
        {
            _near = near;
            _far = far;
            _everyTurns = Math.Max(1, everyTurns);
            _cooldownTurns = Math.Max(1, cooldownTurns);
            _groups = new Group[Math.Max(1, groups)];
        }

        /// <summary>Groups open now.</summary>
        public int Groups => _count;

        /// <summary>Forgets every group (a new match).</summary>
        public void Reset()
        {
            _count = 0;
            Array.Clear(_seen, 0, _seen.Length);
            Array.Clear(_seenId, 0, _seenId.Length);
        }

        /// <summary>
        /// One turn: gathers the attackers and calls <paramref name="yell"/> (first attacker, group size) for each group that
        /// reached its target.
        /// </summary>
        public void Turn(IWorldView world, long turn, Action<EntityId, int> yell)
        {
            EntityPoolView<UnitData> units = world.Entities.Units;
            if (_seen.Length < units.Capacity)
            {
                Array.Resize(ref _seen, units.Capacity);
                Array.Resize(ref _seenId, units.Capacity);
            }

            MapMetrics metrics = world.Map.Metrics;
            int high = units.HighWater;
            for (int slot = 0; slot < high; slot++)
            {
                // Each person's attack update runs every 4 of its turns; the slot spreads them like the original's counters.
                if (((slot + turn) % _everyTurns) != 0 || !units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData u = ref units.Read(slot);
                if (u.Activity.Kind != ActivityKinds.Attack
                    || (u.Activity.Step != (byte)AttackStep.GoToUnit && u.Activity.Step != (byte)AttackStep.GoToEntrance)
                    || world.Definitions.Unit(u.Definition).Role == UnitRole.Firewarrior
                    || !TryPosition(world, u.Activity.Target, out WorldCoord target))
                {
                    continue;
                }

                Gather(units.IdAt(slot), slot, u.Activity.Target, metrics.DistanceUnits(u.Transform.Position, target), turn);
            }

            for (int i = 0; i < _count;)
            {
                if (_groups[i].Nearest < _near)
                {
                    yell(_groups[i].First, _groups[i].Size);
                    _groups[i] = _groups[--_count];
                    continue;
                }

                i++;
            }
        }

        // a person is counted when its own counter has run out, and every visit sets it again to 16 turns, so a steady attacker
        // counts once. _seen holds the turn of the last visit + 1 (0 = never).
        private void Gather(EntityId attacker, int slot, EntityId target, int distance, long turn)
        {
            if (_seenId[slot] != attacker)
            {
                _seenId[slot] = attacker; // a new person in a reused slot starts unseen
                _seen[slot] = 0;
            }

            bool fresh = _seen[slot] == 0 || turn + 1 - _seen[slot] >= _cooldownTurns;
            _seen[slot] = turn + 1;
            for (int i = 0; i < _count; i++)
            {
                ref Group g = ref _groups[i];
                if (g.Target == target)
                {
                    g.Size += fresh ? 1 : 0;
                    g.Nearest = Math.Min(g.Nearest, distance);
                    return;
                }
            }

            if (distance > _far && _count < _groups.Length)
            {
                _groups[_count++] = new Group { Target = target, First = attacker, Size = 1, Nearest = distance };
            }
        }

        private static bool TryPosition(IWorldView world, EntityId id, out WorldCoord at)
        {
            at = default;
            IEntityView entities = world.Entities;
            if (entities.Units.TryRead(id, out int slot))
            {
                at = entities.Units.Read(slot).Transform.Position;
                return true;
            }

            if (entities.Buildings.TryRead(id, out slot))
            {
                at = entities.Buildings.Read(slot).Transform.Position;
                return true;
            }

            return false;
        }

        private struct Group
        {
            public EntityId Target;
            public EntityId First;
            public int Size;
            public int Nearest;
        }
    }
}
