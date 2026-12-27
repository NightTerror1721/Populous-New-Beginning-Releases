using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// The match's fights (plan F11.3, D1; <c>World.Fights</c>): fight records with six fighter slots each, a free list reused
    /// first in, first out, and the side table unit → fight. Grows when full (rare); no allocation otherwise. Hashed.
    /// Written by <see cref="FightStarter"/> and <see cref="FightSystem"/> only.
    /// </summary>
    public sealed class FightStore : IStateHashable, IFightStoreView
    {
        /// <summary>Fighter slots per fight (the original's <c>MAX_FIGHTERS_PER_FIGHT</c>).</summary>
        public const int SlotsPerFight = 6;

        private Fight[] _fights;
        private FighterSlot[] _slots;
        private int[] _free;
        private int _freeHead;
        private int _freeCount;
        private int[] _unitFight = new int[256]; // unit slot → fight index + 1 (0: none)
        private int _serial;

        /// <summary>A store with room for <paramref name="capacity"/> fights before it grows.</summary>
        public FightStore(int capacity = 64)
        {
            capacity = Math.Max(4, capacity);
            _fights = new Fight[capacity];
            _slots = new FighterSlot[capacity * SlotsPerFight];
            _free = new int[capacity];
            for (int i = 0; i < capacity; i++)
            {
                _free[i] = i;
            }

            _freeCount = capacity;
        }

        /// <summary>Fight records (in use or not).</summary>
        public int Capacity => _fights.Length;

        /// <summary>Fights in use.</summary>
        public int ActiveCount => _fights.Length - _freeCount;

        /// <summary>True when record <paramref name="fight"/> is in use.</summary>
        public bool IsActive(int fight) => fight >= 0 && fight < _fights.Length && _fights[fight].Active;

        /// <summary>Record <paramref name="fight"/>.</summary>
        public ref Fight Get(int fight) => ref _fights[fight];

        /// <summary>A copy of record <paramref name="fight"/>; false when it is not in use.</summary>
        public bool TryGet(int fight, out Fight value)
        {
            if (!IsActive(fight))
            {
                value = default;
                return false;
            }

            value = _fights[fight];
            return true;
        }

        /// <summary>Fighter slot <paramref name="slot"/> (0 … 5) of <paramref name="fight"/>.</summary>
        public ref FighterSlot Slot(int fight, int slot) => ref _slots[(fight * SlotsPerFight) + slot];

        /// <summary>The fight <paramref name="unit"/> is in, or −1.</summary>
        public int FightOf(EntityId unit)
        {
            int index = unit.Index;
            if (index < 0 || index >= _unitFight.Length || _unitFight[index] == 0)
            {
                return -1;
            }

            int fight = _unitFight[index] - 1;
            if (!_fights[fight].Active)
            {
                return -1;
            }

            for (int i = 0; i < _fights[fight].Count; i++)
            {
                if (_slots[(fight * SlotsPerFight) + i].Unit == unit)
                {
                    return fight;
                }
            }

            return -1;
        }

        /// <summary>The slot of <paramref name="unit"/> in <paramref name="fight"/>, or −1.</summary>
        public int SlotOf(int fight, EntityId unit)
        {
            if (!IsActive(fight))
            {
                return -1;
            }

            for (int i = 0; i < _fights[fight].Count; i++)
            {
                if (_slots[(fight * SlotsPerFight) + i].Unit == unit)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Opens a fight between <paramref name="sideA"/> and <paramref name="sideB"/> at <paramref name="centre"/>.</summary>
        internal int Open(TribeId sideA, TribeId sideB, WorldCoord centre, FightStartMode mode, ulong seed)
        {
            if (_freeCount == 0)
            {
                Grow();
            }

            int fight = _free[_freeHead];
            _freeHead = (_freeHead + 1) % _free.Length;
            _freeCount--;
            int serial = ++_serial;
            _fights[fight] = new Fight
            {
                Active = true,
                Status = FightPhase.Forming,
                Mode = mode,
                SideA = sideA,
                SideB = sideB,
                Centre = centre,
                Rng = FightRandom.Seed(seed, serial),
                Serial = serial,
            };
            for (int i = 0; i < SlotsPerFight; i++)
            {
                _slots[(fight * SlotsPerFight) + i] = default;
            }

            return fight;
        }

        /// <summary>Adds <paramref name="unit"/> to <paramref name="fight"/>'s next slot; −1 when full.</summary>
        internal int Add(int fight, EntityId unit, FighterStep step)
        {
            ref Fight f = ref _fights[fight];
            if (f.Count >= SlotsPerFight)
            {
                return -1;
            }

            int slot = f.Count++;
            _slots[(fight * SlotsPerFight) + slot] = new FighterSlot { Unit = unit, Step = step };
            EnsureUnit(unit.Index);
            _unitFight[unit.Index] = fight + 1;
            return slot;
        }

        /// <summary>
        /// Takes <paramref name="unit"/> out of its fight: its slot is emptied now and compacted on the fight's next turn
        /// (<see cref="Compact"/>), so a fighter can leave in the middle of a fight's turn (a death during a blow).
        /// </summary>
        internal bool Leave(EntityId unit)
        {
            int fight = FightOf(unit);
            if (fight < 0)
            {
                return false;
            }

            Slot(fight, SlotOf(fight, unit)).Unit = EntityId.None;
            _unitFight[unit.Index] = 0;
            return true;
        }

        /// <summary>Drops the emptied slots of <paramref name="fight"/>, keeping the others in order; opponents reset to the anchor.</summary>
        internal void Compact(int fight)
        {
            ref Fight f = ref _fights[fight];
            int kept = 0;
            for (int i = 0; i < f.Count; i++)
            {
                FighterSlot slot = _slots[(fight * SlotsPerFight) + i];
                if (slot.Unit.IsNone)
                {
                    continue;
                }

                if (kept != i)
                {
                    slot.Opponent = 0;
                }

                _slots[(fight * SlotsPerFight) + kept++] = slot;
            }

            for (int i = kept; i < f.Count; i++)
            {
                _slots[(fight * SlotsPerFight) + i] = default;
            }

            f.Count = (byte)kept;
        }

        /// <summary>Swaps slots <paramref name="a"/> and <paramref name="b"/> of <paramref name="fight"/> (the anchor rule).</summary>
        internal void Swap(int fight, int a, int b)
        {
            int ia = (fight * SlotsPerFight) + a;
            int ib = (fight * SlotsPerFight) + b;
            FighterSlot t = _slots[ia];
            _slots[ia] = _slots[ib];
            _slots[ib] = t;
        }

        /// <summary>Frees <paramref name="fight"/>: its remaining fighters are released (no fight any more).</summary>
        internal void Close(int fight)
        {
            ref Fight f = ref _fights[fight];
            for (int i = 0; i < f.Count; i++)
            {
                EntityId unit = _slots[(fight * SlotsPerFight) + i].Unit;
                if (!unit.IsNone && unit.Index < _unitFight.Length && _unitFight[unit.Index] == fight + 1)
                {
                    _unitFight[unit.Index] = 0;
                }

                _slots[(fight * SlotsPerFight) + i] = default;
            }

            f = default;
            _free[(_freeHead + _freeCount) % _free.Length] = fight;
            _freeCount++;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_serial);
            for (int i = 0; i < _fights.Length; i++)
            {
                if (!_fights[i].Active)
                {
                    continue;
                }

                hasher.Add(i);
                _fights[i].AppendTo(ref hasher);
                for (int s = 0; s < _fights[i].Count; s++)
                {
                    _slots[(i * SlotsPerFight) + s].AppendTo(ref hasher);
                }
            }
        }

        private void EnsureUnit(int index)
        {
            if (index < _unitFight.Length)
            {
                return;
            }

            int size = _unitFight.Length;
            while (size <= index)
            {
                size *= 2;
            }

            Array.Resize(ref _unitFight, size);
        }

        // Doubles the records; the free queue gets the new ones after the old free ones (in order).
        private void Grow()
        {
            int old = _fights.Length;
            int size = old * 2;
            Array.Resize(ref _fights, size);
            Array.Resize(ref _slots, size * SlotsPerFight);
            var free = new int[size];
            for (int i = 0; i < _freeCount; i++)
            {
                free[i] = _free[(_freeHead + i) % _free.Length];
            }

            int count = _freeCount;
            for (int i = old; i < size; i++)
            {
                free[count++] = i;
            }

            _free = free;
            _freeHead = 0;
            _freeCount = count;
        }

        /// <inheritdoc />
        ref readonly Fight IFightStoreView.Get(int fight) => ref Get(fight);

        /// <inheritdoc />
        ref readonly FighterSlot IFightStoreView.Slot(int fight, int slot) => ref Slot(fight, slot);

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_fights.Length);
            for (int i = 0; i < _fights.Length; i++)
            {
                _fights[i].WriteState(writer);
            }

            writer.Add(_slots.Length);
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].WriteState(writer);
            }

            writer.AddArray(_free);
            writer.Add(_freeHead);
            writer.Add(_freeCount);
            writer.AddArray(_unitFight);
            writer.Add(_serial);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            int fightsCount = reader.ReadCount(1 << 24);
            if (_fights.Length != fightsCount)
            {
                _fights = new Fight[fightsCount];
            }

            for (int i = 0; i < _fights.Length; i++)
            {
                _fights[i].ReadState(reader);
            }

            int slotsCount = reader.ReadCount(1 << 24);
            if (_slots.Length != slotsCount)
            {
                _slots = new FighterSlot[slotsCount];
            }

            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].ReadState(reader);
            }

            reader.ReadArray(ref _free, 1 << 24);
            _freeHead = reader.ReadInt();
            _freeCount = reader.ReadInt();
            reader.ReadArray(ref _unitFight, 1 << 24);
            _serial = reader.ReadInt();
        }
    }
}
