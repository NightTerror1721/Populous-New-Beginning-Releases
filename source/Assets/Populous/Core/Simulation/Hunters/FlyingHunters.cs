using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Hunters
{
    /// <summary>
    /// The flying hunters' state (the Angel of Death, the original person state 28): one <see cref="HunterState"/> per hunter
    /// unit, kept by unit slot, and the services others use on them: a whirlwind knocking one, a shot hitting one, its tribe
    /// defeated or giving up, a statue waking one. Their health changes only here, through UnitHarm.Wound / SetHealth (no death
    /// test: a hunter low on health explodes on its own turn). Hashed. No allocation a turn (the slots are made for the unit
    /// pool's room and grow only when the pool does).
    /// </summary>
    public sealed class FlyingHunters : IFlyingHuntersView, IStateHashable
    {
        private readonly World _world;
        private HunterState[] _states;
        private int _count;

        internal FlyingHunters(World world)
        {
            _world = world;
            _states = new HunterState[Math.Max(16, world.Entities.Units.Capacity)];
        }

        /// <summary>Hunters alive.</summary>
        public int Count => _count;

        /// <summary>True when <paramref name="unit"/> is a hunter.</summary>
        public bool IsHunter(EntityId unit) => unit.Kind == EntityKind.Unit && unit.Index < _states.Length && _states[unit.Index].Unit == unit;

        /// <summary>A copy of the state of <paramref name="unit"/> (for views and tests); false when it is no hunter.</summary>
        public bool TryGet(EntityId unit, out HunterState state)
        {
            if (IsHunter(unit))
            {
                state = _states[unit.Index];
                return true;
            }

            state = default;
            return false;
        }

        /// <summary>Slots a view scans (<see cref="Read"/>).</summary>
        public int SlotCount => _states.Length;

        /// <summary>The state in slot <paramref name="slot"/>, read only (none when <see cref="HunterState.Unit"/> is none; for views).</summary>
        public ref readonly HunterState Read(int slot) => ref _states[slot];

        /// <summary>The state of hunter <paramref name="unit"/> (it must be one).</summary>
        internal ref HunterState Of(EntityId unit) => ref _states[unit.Index];

        /// <summary>The state in slot <paramref name="slot"/> (none when <see cref="HunterState.Unit"/> is none).</summary>
        internal ref HunterState AtSlot(int slot) => ref _states[slot];

        /// <summary>Slots to scan.</summary>
        internal int Slots => _states.Length;

        /// <summary>Starts the state of <paramref name="unit"/> at sub-state 0.</summary>
        internal ref HunterState Start(EntityId unit, int death)
        {
            if (unit.Index >= _states.Length)
            {
                Array.Resize(ref _states, Math.Max(unit.Index + 1, _states.Length * 2)); // the unit pool grew past its first room
            }

            ref HunterState s = ref _states[unit.Index];
            if (s.Unit != unit)
            {
                _count++;
            }

            HunterRules rules = _world.Definitions.Source.Behaviour.Hunter;
            s = default;
            s.Unit = unit;
            s.SubEntry = true;
            s.Lifetime = rules.Lifetime;
            s.Cruise = rules.Cruise;
            s.Death = death;
            ref UnitData data = ref _world.Entities.Units.Get(unit);
            s.Body = data.Transform.Heading.Steps;
            s.MoveHeading = s.Body;
            s.AlongHeading = s.MoveHeading;
            s.Goal = data.Transform.Position;
            s.TargetPoint = s.Goal;
            s.HeightGoal = data.Transform.Altitude;
            HunterBody.Start(ref s);
            return ref s;
        }

        /// <summary>Forgets <paramref name="unit"/> (its activity ended or it went).</summary>
        internal void Remove(EntityId unit)
        {
            if (IsHunter(unit))
            {
                _states[unit.Index] = default;
                _count--;
            }
        }

        /// <summary>
        /// A whirlwind over <paramref name="unit"/> (in the original: a non-ghost angel in its cell): it spins on its next turn
        /// unless it appears, fades, splits, spins already or dives or carries. False for no hunter.
        /// </summary>
        internal bool Disturb(EntityId unit)
        {
            if (!IsHunter(unit) || _world.Entities.Units.Get(unit).Statuses.Has(Statuses.StatusModifierKind.Ghost))
            {
                return false;
            }

            _states[unit.Index].Flags |= HunterFlags.WhirlwindAffected;
            return true;
        }

        /// <summary>
        /// A shot of <paramref name="damage"/> from <paramref name="shooter"/> hits hunter <paramref name="unit"/> (so 400 →
        /// 39): one more hit (up to 200); unless it is low on health, exploding, appearing, fading, gone, diving or carrying,
        /// or already after a firewarrior, it turns on the shooter (inside a building only from a garrison). False for no
        /// hunter.
        /// </summary>
        internal bool OnShot(EntityId unit, EntityId shooter, int damage)
        {
            if (!IsHunter(unit) || !_world.Harm.IsHarmable(unit))
            {
                return false;
            }

            HunterRules rules = _world.Definitions.Source.Behaviour.Hunter;
            ref HunterState s = ref _states[unit.Index];
            Wound(unit, (int)((long)Math.Max(0, damage) * rules.ShotFactor / 256));
            s.Hits = (byte)Math.Min(rules.HitCap, s.Hits + 1);
            if (!_world.Harm.IsHarmable(shooter) || shooter.Kind != EntityKind.Unit)
            {
                return true;
            }

            ref UnitData by = ref _world.Entities.Units.Get(shooter);
            if (!by.Inside.IsNone && !Buildings.HutOccupancy.IsShown(_world, by.Inside))
            {
                return true;
            }

            int health = _world.Entities.Units.Get(unit).Health;
            bool busy = s.Sub == HunterState.Appear || s.Sub == HunterState.Fade || s.Sub == HunterState.End || s.Committed;
            if (health >= rules.ExplodeBelow && (s.Flags & HunterFlags.ExplodePending) == 0 && !busy
                && (!_world.Harm.IsHarmable(s.Prey) || _world.Definitions.Unit(_world.Entities.Units.Get(s.Prey).Definition).Role != UnitRole.Firewarrior))
            {
                s.Enter(HunterState.Attack);
                s.Prey = shooter;
            }

            return true;
        }

        /// <summary>Its tribe is defeated: every hunter of <paramref name="tribe"/> is left 2 health and explodes.</summary>
        internal void OnTribeDefeated(TribeId tribe) => SetHealthOf(tribe, -1);

        /// <summary>
        /// Its tribe's computer player gives up: every hunter of <paramref name="tribe"/> is left rand &amp; 0x3f + 32 health
        /// (the gameplay stream).
        /// </summary>
        internal void OnTribeSulks(TribeId tribe) => SetHealthOf(tribe, 1);

        /// <summary>
        /// A statue drives the hunter it woke (phase 4 → 2: it is free). False while the hunter is not out of the statue yet
        /// (sub-state 11), so the statue tries again next turn.
        /// </summary>
        internal bool SignalStatue(EntityId unit, int phase)
        {
            if (!IsHunter(unit) || _states[unit.Index].Sub != HunterState.StatueRise)
            {
                return false;
            }

            _states[unit.Index].EnterPhase((byte)phase);
            return true;
        }

        /// <summary>
        /// Turns the hunter's body (and the unit) to <paramref name="heading"/> steps now, as a statue shakes the angel it
        /// holds. False when it is no hunter.
        /// </summary>
        internal bool SetHeading(EntityId unit, int heading)
        {
            if (!IsHunter(unit))
            {
                return false;
            }

            heading &= Angle.StepMask;
            _states[unit.Index].Body = heading;
            ref UnitData data = ref _world.Entities.Units.Get(unit);
            _world.Entities.MoveUnit(unit, data.Transform.Position, data.Transform.Altitude, Angle.FromSteps(heading), _world.Tick);
            return true;
        }

        /// <summary>Takes <paramref name="amount"/> of the hunter's health (no lower than 0, no death test).</summary>
        internal void Wound(EntityId unit, int amount) => _world.Harm.Wound(unit, amount);

        /// <summary>Sets the hunter's health (the invulnerable ones each turn).</summary>
        internal void SetHealth(EntityId unit, int health) => _world.Harm.SetHealth(unit, health);

        /// <summary>True when a hunter other than <paramref name="except"/> hunts <paramref name="unit"/>.</summary>
        internal bool IsHunted(EntityId unit, EntityId except)
        {
            if (_count <= 1)
            {
                return false; // nobody else hunts
            }

            for (int i = 0; i < _states.Length; i++)
            {
                if (!_states[i].Unit.IsNone && _states[i].Unit != except && _states[i].Prey == unit)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The hunter of <paramref name="owner"/> with statue index <paramref name="index"/>, or none.</summary>
        internal EntityId FindCopy(TribeId owner, int index)
        {
            for (int i = 0; i < _states.Length; i++)
            {
                EntityId unit = _states[i].Unit;
                if (!unit.IsNone && _states[i].StatueIndex == index && _world.Entities.Units.IsAlive(unit)
                    && _world.Entities.Units.Get(unit).Owner == owner)
                {
                    return unit;
                }
            }

            return EntityId.None;
        }

        // −1: 2 health (defeated); 1: rand & 0x3f + 32 (sulk).
        private void SetHealthOf(TribeId tribe, int rule)
        {
            HunterRules rules = _world.Definitions.Source.Behaviour.Hunter;
            for (int i = 0; i < _states.Length; i++)
            {
                EntityId unit = _states[i].Unit;
                if (unit.IsNone || !_world.Entities.Units.IsAlive(unit) || _world.Entities.Units.Get(unit).Owner != tribe)
                {
                    continue;
                }

                SetHealth(unit, rule < 0 ? rules.DefeatedHealth : rules.SulkHealth + _world.Rng.NextInt(rules.SulkHealthRandom));
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_count);
            for (int i = 0; i < _states.Length; i++)
            {
                if (!_states[i].Unit.IsNone)
                {
                    _states[i].AppendTo(ref hasher);
                }
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_states.Length);
            for (int i = 0; i < _states.Length; i++)
            {
                _states[i].WriteState(writer);
            }

            writer.Add(_count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            int statesCount = reader.ReadCount(1 << 24);
            if (_states.Length != statesCount)
            {
                _states = new HunterState[statesCount];
            }

            for (int i = 0; i < _states.Length; i++)
            {
                _states[i].ReadState(reader);
            }

            _count = reader.ReadInt();
        }
    }
}
