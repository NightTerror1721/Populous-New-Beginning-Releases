using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Armageddon
{
    /// <summary>
    /// The one Armageddon of a match: its phase and timers, and per tribe its slot, its army's size and the people still to
    /// line up, in rank order. Only <see cref="ArmageddonStarter"/> and the Armageddon system write it; every other system
    /// reads <see cref="IsActive"/>. Hashed only while the mode runs, so matches without it keep their hashes. Saved by hand.
    /// </summary>
    public sealed class ArmageddonState : IStateHashable, IArmageddonView
    {
        /// <summary>Layout of <see cref="WriteState"/>.</summary>
        public const int SaveVersion = 1;

        private const int Slots = TribeId.MaxTribes + 1;
        private const int MaxPeople = 1 << 16;

        private readonly sbyte[] _order = new sbyte[Slots];
        private readonly short[] _heading = new short[Slots];
        private readonly int[] _population = new int[Slots];
        private readonly int[] _movePerTurn = new int[Slots];
        private readonly List<EntityId>[] _pending = new List<EntityId>[Slots];
        private readonly int[] _pendingHead = new int[Slots];

        /// <summary>A state with the mode off.</summary>
        public ArmageddonState()
        {
            for (int i = 0; i < Slots; i++)
            {
                _pending[i] = new List<EntityId>();
            }

            Clear();
        }

        /// <summary>The phase; <see cref="ArmageddonPhase.Off"/> when the mode is not running.</summary>
        public ArmageddonPhase Phase { get; private set; }

        /// <summary>True while the mode runs.</summary>
        public bool IsActive => Phase != ArmageddonPhase.Off;

        /// <summary>Turns since the phase began.</summary>
        public int PhaseTurns { get; private set; }

        /// <summary>The arena's centre (the cast cell's centre).</summary>
        public WorldCoord Centre { get; private set; }

        /// <summary>The tribe that cast it (neutral for a command or a script).</summary>
        public TribeId Caster { get; private set; }

        /// <summary>Tribes with a slot.</summary>
        public int SlotCount { get; private set; }

        /// <summary>The camera rumble level (cue only).</summary>
        public int Rumble { get; internal set; }

        /// <summary>The phase's own countdown, −1 when not running: line-up the turns left once all stand (100), fight the
        /// silence before the charge (38).</summary>
        public int Countdown { get; internal set; }

        /// <summary>Turns to the next shaman duel.</summary>
        public int DuelCountdown { get; internal set; }

        /// <summary>The slot of the last duel caster, −1 before the first (the 1.5's <c>LastShamanCastingIdx</c>).</summary>
        public int LastCaster { get; internal set; }

        /// <summary>Turns of war cries left.</summary>
        public int CryTurns { get; internal set; }

        /// <summary>True once the charge was given.</summary>
        public bool Charged { get; internal set; }

        /// <summary>True when the armies were drawn at random (the option).</summary>
        public bool RandomArmies { get; private set; }

        /// <summary>The slot of <paramref name="tribe"/>, −1 when it has none.</summary>
        public int OrderOf(TribeId tribe) => _order[tribe.Raw];

        /// <summary>The heading of <paramref name="tribe"/>'s slot from the centre, 2,048ths of a turn.</summary>
        public int HeadingOf(TribeId tribe) => _heading[tribe.Raw];

        /// <summary>Its people after the muster (sizes its rows).</summary>
        public int PopulationOf(TribeId tribe) => _population[tribe.Raw];

        /// <summary>People of <paramref name="tribe"/> sent to the arena per batch (<c>NumPeopleMovePerTurn</c>).</summary>
        public int MovePerTurnOf(TribeId tribe) => _movePerTurn[tribe.Raw];

        /// <summary>People of <paramref name="tribe"/> not yet lined up.</summary>
        public int PendingCount(TribeId tribe) => Math.Max(0, _pending[tribe.Raw].Count - _pendingHead[tribe.Raw]);

        /// <summary>The <paramref name="i"/>-th person still to line up (0 = next), its rank = lined-up count + i + 1.</summary>
        public EntityId PendingAt(TribeId tribe, int i) => _pending[tribe.Raw][_pendingHead[tribe.Raw] + i];

        /// <summary>The rank (1-based) the next person of <paramref name="tribe"/> to line up takes.</summary>
        public int NextRank(TribeId tribe) => _pendingHead[tribe.Raw] + 1;

        /// <summary>Starts the mode at <paramref name="centre"/> (phase <see cref="ArmageddonPhase.Land"/>, every tribe slotless).</summary>
        internal void Begin(WorldCoord centre, TribeId caster, bool randomArmies)
        {
            Clear();
            Phase = ArmageddonPhase.Land;
            Centre = centre;
            Caster = caster;
            RandomArmies = randomArmies;
        }

        /// <summary>Gives <paramref name="tribe"/> the next slot with <paramref name="heading"/>.</summary>
        internal void AddSlot(TribeId tribe, int heading)
        {
            _order[tribe.Raw] = (sbyte)SlotCount;
            _heading[tribe.Raw] = (short)heading;
            SlotCount++;
        }

        /// <summary>Sets <paramref name="tribe"/>'s army size and batch.</summary>
        internal void SetArmy(TribeId tribe, int population, int movePerTurn)
        {
            _population[tribe.Raw] = population;
            _movePerTurn[tribe.Raw] = movePerTurn;
        }

        /// <summary>Adds <paramref name="unit"/> at the back of <paramref name="tribe"/>'s line-up (its next rank).</summary>
        internal void AddPending(TribeId tribe, EntityId unit)
        {
            _pending[tribe.Raw].Add(unit);
        }

        /// <summary>Takes the next person of <paramref name="tribe"/>'s line-up; false when none is left.</summary>
        internal bool TryTakePending(TribeId tribe, out EntityId unit)
        {
            int head = _pendingHead[tribe.Raw];
            if (head >= _pending[tribe.Raw].Count)
            {
                unit = EntityId.None;
                return false;
            }

            unit = _pending[tribe.Raw][head];
            _pendingHead[tribe.Raw] = head + 1;
            return true;
        }

        /// <summary>Moves to <paramref name="phase"/> (its turn count back to 0).</summary>
        internal void Enter(ArmageddonPhase phase)
        {
            Phase = phase;
            PhaseTurns = 0;
            Countdown = -1;
        }

        /// <summary>One turn of the phase.</summary>
        internal void Tick() => PhaseTurns++;

        /// <summary>The mode goes off.</summary>
        internal void End() => Clear();

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            if (!IsActive)
            {
                return; // matches that never run it keep their hashes
            }

            hasher.Add((int)Phase | (PhaseTurns << 8));
            hasher.Add(Countdown);
            hasher.Add(Centre.RawX);
            hasher.Add(Centre.RawZ);
            hasher.Add(Caster.Raw | (SlotCount << 8) | (Populous.Core.Mathematics.IntMath.Bit(RandomArmies) << 16) | (Populous.Core.Mathematics.IntMath.Bit(Charged) << 17));
            hasher.Add(Rumble);
            hasher.Add(DuelCountdown);
            hasher.Add(LastCaster);
            hasher.Add(CryTurns);
            for (int t = 0; t < Slots; t++)
            {
                hasher.Add(_order[t] | (_heading[t] << 8));
                hasher.Add(_population[t]);
                hasher.Add(_movePerTurn[t]);
                hasher.Add(_pendingHead[t]);
                hasher.Add(_pending[t].Count);
                for (int i = _pendingHead[t]; i < _pending[t].Count; i++)
                {
                    hasher.Add(_pending[t][i].Raw);
                }
            }
        }

        /// <summary>Writes the state (plan F17.3; every field, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(SaveVersion);
            writer.Add((byte)Phase);
            writer.Add(PhaseTurns);
            writer.Add(Countdown);
            writer.Add(Centre);
            writer.Add(Caster);
            writer.Add(SlotCount);
            writer.Add(Rumble);
            writer.Add(DuelCountdown);
            writer.Add(LastCaster);
            writer.Add(CryTurns);
            writer.Add(Charged);
            writer.Add(RandomArmies);
            writer.Add(Slots);
            for (int t = 0; t < Slots; t++)
            {
                writer.Add((byte)_order[t]);
                writer.Add(unchecked((ushort)_heading[t]));
                writer.Add(_population[t]);
                writer.Add(_movePerTurn[t]);
                writer.Add(_pendingHead[t]);
                writer.Add(_pending[t].Count);
                for (int i = 0; i < _pending[t].Count; i++)
                {
                    writer.Add(_pending[t][i]);
                }
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        /// <exception cref="StateFormatException">An unknown layout or bad data.</exception>
        public void ReadState(StateReader reader)
        {
            int version = reader.ReadInt();
            if (version != SaveVersion)
            {
                throw new StateFormatException("armageddon: unknown layout " + version);
            }

            Clear();
            byte phase = reader.ReadByte();
            if (phase > (byte)ArmageddonPhase.Fight)
            {
                throw new StateFormatException("armageddon: unknown phase " + phase);
            }

            Phase = (ArmageddonPhase)phase;
            PhaseTurns = reader.ReadInt();
            Countdown = reader.ReadInt();
            Centre = reader.ReadWorldCoord();
            Caster = reader.ReadTribeId();
            SlotCount = reader.ReadInt();
            Rumble = reader.ReadInt();
            DuelCountdown = reader.ReadInt();
            LastCaster = reader.ReadInt();
            CryTurns = reader.ReadInt();
            Charged = reader.ReadBool();
            RandomArmies = reader.ReadBool();
            int slots = reader.ReadCount(Slots);
            for (int t = 0; t < slots; t++)
            {
                _order[t] = (sbyte)reader.ReadByte();
                _heading[t] = (short)reader.ReadUShort();
                _population[t] = reader.ReadInt();
                _movePerTurn[t] = reader.ReadInt();
                int head = reader.ReadInt();
                int count = reader.ReadCount(MaxPeople);
                List<EntityId> pending = _pending[t];
                pending.Clear();
                for (int i = 0; i < count; i++)
                {
                    pending.Add(reader.ReadEntityId());
                }

                if (head < 0)
                {
                    throw new StateFormatException("armageddon: bad pending head " + head); // past the list = all placed (safe)
                }

                _pendingHead[t] = head;
            }
        }

        private void Clear()
        {
            Phase = ArmageddonPhase.Off;
            PhaseTurns = 0;
            Countdown = -1;
            Centre = default;
            Caster = TribeId.Neutral;
            SlotCount = 0;
            Rumble = 0;
            DuelCountdown = 0;
            LastCaster = -1;
            CryTurns = 0;
            Charged = false;
            RandomArmies = false;
            for (int t = 0; t < Slots; t++)
            {
                _order[t] = -1;
                _heading[t] = 0;
                _population[t] = 0;
                _movePerTurn[t] = 0;
                _pendingHead[t] = 0;
                _pending[t].Clear();
            }
        }
    }
}
