using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.AI.Claims
{
    /// <summary>
    /// Which task (or script) owns each unit of one tribe: one owner per unit (AI design, module "allocator"). Dense tables
    /// indexed by the unit's pool index; the full <see cref="EntityId"/> is kept, so a dead unit whose slot is reused is
    /// never mistaken for the new one. Grows only when a higher index is claimed (no garbage per tick).
    /// </summary>
    public sealed class UnitClaims : IStateHashable
    {
        private ulong[] _units;
        private uint[] _owners;
        private int _highWater;

        /// <summary>Creates the tables for <paramref name="initialCapacity"/> unit slots.</summary>
        public UnitClaims(int initialCapacity = 256)
        {
            int capacity = Math.Max(16, initialCapacity);
            _units = new ulong[capacity];
            _owners = new uint[capacity];
        }

        /// <summary>Units claimed right now.</summary>
        public int Count { get; private set; }

        /// <summary>Owner of <paramref name="unit"/>; <see cref="ClaimOwner.None"/> when free.</summary>
        public ClaimOwner OwnerOf(EntityId unit)
        {
            int index = unit.Index;
            return !unit.IsNone && index < _highWater && _units[index] == unit.Raw ? ClaimOwner.FromRaw(_owners[index]) : ClaimOwner.None;
        }

        /// <summary>True when free.</summary>
        public bool IsFree(EntityId unit) => OwnerOf(unit).IsNone;

        /// <summary>Gives <paramref name="unit"/> to <paramref name="owner"/> if it is free (or already theirs).</summary>
        public bool TryClaim(EntityId unit, ClaimOwner owner)
        {
            if (unit.IsNone || owner.IsNone)
            {
                return false;
            }

            ClaimOwner current = OwnerOf(unit);
            if (!current.IsNone)
            {
                return current == owner;
            }

            Set(unit, owner);
            return true;
        }

        /// <summary>Gives <paramref name="unit"/> to <paramref name="owner"/> whoever had it (scripts win; preemption).</summary>
        /// <returns>The previous owner.</returns>
        public ClaimOwner Take(EntityId unit, ClaimOwner owner)
        {
            if (unit.IsNone || owner.IsNone)
            {
                return ClaimOwner.None;
            }

            ClaimOwner previous = OwnerOf(unit);
            if (previous.IsNone)
            {
                Set(unit, owner);
            }
            else
            {
                _owners[unit.Index] = owner.Value;
            }

            return previous;
        }

        /// <summary>Frees <paramref name="unit"/> (no-op when free or when the slot holds another unit).</summary>
        public void Release(EntityId unit)
        {
            int index = unit.Index;
            if (!unit.IsNone && index < _highWater && _units[index] == unit.Raw && _owners[index] != 0)
            {
                _units[index] = 0;
                _owners[index] = 0;
                Count--;
            }
        }

        /// <summary>Frees every unit of <paramref name="owner"/>; returns how many.</summary>
        public int ReleaseAll(ClaimOwner owner)
        {
            if (owner.IsNone)
            {
                return 0;
            }

            int released = 0;
            for (int i = 0; i < _highWater; i++)
            {
                if (_owners[i] == owner.Value)
                {
                    _units[i] = 0;
                    _owners[i] = 0;
                    released++;
                }
            }

            Count -= released;
            return released;
        }

        /// <summary>Frees every unit.</summary>
        public void Clear()
        {
            Array.Clear(_units, 0, _highWater);
            Array.Clear(_owners, 0, _highWater);
            _highWater = 0;
            Count = 0;
        }

        /// <summary>Units of <paramref name="owner"/>, in pool order, into <paramref name="buffer"/>; returns how many (capped).</summary>
        public int Collect(ClaimOwner owner, EntityId[] buffer)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            int n = 0;
            for (int i = 0; i < _highWater && n < buffer.Length; i++)
            {
                if (_owners[i] == owner.Value && _owners[i] != 0)
                {
                    EntityId.TryFromRaw(_units[i], out buffer[n]);
                    n++;
                }
            }

            return n;
        }

        /// <summary>Units owned by <paramref name="owner"/>.</summary>
        public int CountOf(ClaimOwner owner)
        {
            int n = 0;
            for (int i = 0; i < _highWater; i++)
            {
                if (_owners[i] == owner.Value && _owners[i] != 0)
                {
                    n++;
                }
            }

            return n;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Count);
            for (int i = 0; i < _highWater; i++)
            {
                if (_owners[i] != 0)
                {
                    hasher.Add(_units[i]);
                    hasher.Add(_owners[i]);
                }
            }
        }

        private void Set(EntityId unit, ClaimOwner owner)
        {
            int index = unit.Index;
            if (index >= _units.Length)
            {
                int size = _units.Length;
                while (size <= index)
                {
                    size *= 2;
                }

                Array.Resize(ref _units, size);
                Array.Resize(ref _owners, size);
            }

            bool stale = _owners[index] != 0; // a dead unit of the same slot that was never released: replaced, not counted twice
            _units[index] = unit.Raw;
            _owners[index] = owner.Value;
            if (index >= _highWater)
            {
                _highWater = index + 1;
            }

            if (!stale)
            {
                Count++;
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_units);
            writer.AddArray(_owners);
            writer.Add(_highWater);
            writer.Add(Count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _units, 1 << 24);
            reader.ReadArray(ref _owners, 1 << 24);
            _highWater = reader.ReadInt();
            Count = reader.ReadInt();
        }
    }
}
