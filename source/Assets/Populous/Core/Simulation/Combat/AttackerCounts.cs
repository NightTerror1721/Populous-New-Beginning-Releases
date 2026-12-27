using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// How many people have set out to attack each unit lately: a unit takes <c>maxAttackersPerUnit</c> (3); the count lapses
    /// <c>attackerDecayTurns</c> (48) turns after the last attacker. An attack pick's first pass skips full targets. Buildings
    /// have no limit here (their per-type limit is not in our data yet). Grows with the units pool; hashed.
    /// </summary>
    public sealed class AttackerCounts : IStateHashable
    {
        private readonly World _world;
        private byte[] _count = new byte[64];
        private long[] _lastTurn = new long[64];

        internal AttackerCounts(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>Attackers of <paramref name="unit"/> now (0 once the count lapsed).</summary>
        public int Count(EntityId unit)
        {
            if (unit.Kind != EntityKind.Unit || unit.Index >= _count.Length || _count[unit.Index] == 0)
            {
                return 0;
            }

            return Turn - _lastTurn[unit.Index] >= _world.Definitions.Source.Behaviour.Combat.AttackerDecayTurns ? 0 : _count[unit.Index];
        }

        /// <summary>True when <paramref name="target"/> has as many attackers as it takes.</summary>
        public bool IsFull(EntityId target) =>
            target.Kind == EntityKind.Unit && Count(target) >= _world.Definitions.Source.Behaviour.Combat.MaxAttackersPerUnit;

        /// <summary>One more attacker sets out for <paramref name="target"/> (nothing for a building).</summary>
        internal void Add(EntityId target)
        {
            if (target.Kind != EntityKind.Unit)
            {
                return;
            }

            if (target.Index >= _count.Length)
            {
                int size = Math.Max(target.Index + 1, _count.Length * 2);
                Array.Resize(ref _count, size);
                Array.Resize(ref _lastTurn, size);
            }

            int now = Count(target);
            _count[target.Index] = (byte)Math.Min(byte.MaxValue, now + 1);
            _lastTurn[target.Index] = Turn;
        }

        /// <summary>Forgets the slot of a unit that is gone (a new unit in the slot starts with none).</summary>
        internal void Forget(int unitSlot)
        {
            if (unitSlot < _count.Length)
            {
                _count[unitSlot] = 0;
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < _count.Length; i++)
            {
                if (_count[i] != 0)
                {
                    hasher.Add(i | (_count[i] << 24));
                    hasher.Add(_lastTurn[i]);
                }
            }
        }

        private long Turn => _world.Tick / Math.Max(1, _world.ActivityTicksPerTurn);

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_count);
            writer.AddArray(_lastTurn);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _count, 1 << 24);
            reader.ReadArray(ref _lastTurn, 1 << 24);
        }
    }
}
