using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Pieces;
using Populous.Simulation.Terrain;
using Populous.Simulation.Units;

namespace Populous.Simulation.Hazards
{
    /// <summary>
    /// The things carriers (whirlwinds) carry round themselves: people in state 24, the wood piles and the tumbling branches
    /// they pick up. Each turn a carried thing is put on point n of its carrier's spiral (it moves with it) and n grows; at the
    /// end it is thrown at a random heading by its <see cref="SpiralLift"/>. People thrown are handed to <see cref="Falls"/>;
    /// piles and branches fly here until they land. Every carry draws from its own random stream (derived from its carrier's
    /// when caught). Hashed. No allocation a turn once warm. Things other stores keep (the plague's flies, the faces broken off
    /// buildings) ride through <see cref="ICarriedSet"/>: each turn, after its own, it advances every set added, in order.
    /// </summary>
    public sealed class WhirlwindCarries : ICarryQuery, IStateHashable
    {
        private readonly World _world;
        /// <summary>
        /// Room made when the match starts for the things carried or flying [P]: five whirlwinds over a crowd stay well under it, so the list never
        /// grows (allocates) during play; past it, it grows once.
        /// </summary>
        public const int InitialCapacity = 128;

        private const int MaxSets = 8;

        private readonly List<Carry> _carries = new List<Carry>(InitialCapacity);

        // Per unit slot: the unit carried there and its records (derived from _carries, not hashed), so a person's query
        // costs no scan. A record of a unit gone from its slot is not counted against the slot's new unit.
        private EntityId[] _carriedUnit;
        private int[] _carriedRecords;
        private readonly ICarriedSet[] _sets = new ICarriedSet[MaxSets];
        private int _setCount;

        internal WhirlwindCarries(World world)
        {
            _world = world;
            int slots = System.Math.Max(16, world.Entities.Units.Capacity);
            _carriedUnit = new EntityId[slots];
            _carriedRecords = new int[slots];
        }

        /// <summary>Things carried or flying.</summary>
        public int Count => _carries.Count;

        /// <inheritdoc />
        public int CarriedCount => _carries.Count;

        /// <inheritdoc />
        public EntityId CarriedAt(int index) => _carries[index].Thing;

        /// <summary>True when <paramref name="thing"/> is carried (or, for a pile or branch, flying after its throw).</summary>
        public bool IsCarried(EntityId thing)
        {
            if (thing.Kind == EntityKind.Unit)
            {
                int slot = thing.Index;
                return slot < _carriedUnit.Length && _carriedRecords[slot] > 0 && _carriedUnit[slot] == thing;
            }

            for (int i = 0; i < _carries.Count; i++)
            {
                if (_carries[i].Thing == thing)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// A person caught: it stops what it does, is deselected (Disarm), holds still (no mover, no activity), and from the
        /// next turn goes round <paramref name="carrier"/> from spiral point <paramref name="start"/> + 1.
        /// <paramref name="active"/> = the carrier's turns before it collapses (it lets go then); <paramref name="rng"/> its
        /// stream.
        /// </summary>
        internal void AddPerson(EntityId unit, EntityId carrier, int start, int active, int damage, int death, in FallRule rule, in SpiralLift lift, uint rng)
        {
            ref UnitData data = ref _world.Entities.Units.Get(unit);
            _world.Harm.Disarm(unit, ref data);
            data = ref _world.Entities.Units.Get(unit);
            data.Activity.SleepUntilTurn = long.MaxValue;
            _world.Falls.Forget(unit);
            if (_world.Movers.TryGet(unit, out IMoverPool pool, out int slot))
            {
                ref MoverState m = ref pool.Mover(slot);
                m.PushX = 0;
                m.PushY = 0;
                m.PushZ = 0;
                m.Spin = 0;
                BodyMachine.Carry(ref m, _world.Tick); // state 24 IN_WHIRLWIND: the whirlwind moves it
            }

            TribeId owner = _world.Entities.Effects.IsAlive(carrier) ? _world.Entities.Effects.Get(carrier).Owner : TribeId.Neutral;
            _carries.Add(new Carry
            {
                Thing = unit, Carrier = carrier, Owner = owner, Step = start, Active = active, Damage = damage, Death = death, Rule = rule, Lift = lift, Rng = rng,
            });
            MarkCarried(unit);
        }

        /// <summary>A wood pile or a tumbling branch taken by <paramref name="carrier"/>.</summary>
        internal void AddThing(EntityId thing, EntityId carrier, in SpiralLift lift, uint rng)
        {
            if (!IsCarried(thing))
            {
                _carries.Add(new Carry { Thing = thing, Carrier = carrier, Lift = lift, Rng = rng });
            }
        }

        /// <summary>
        /// Adds a store whose things carriers may hold (the match's wiring, before play). Sets advance in the order added.
        /// </summary>
        /// <exception cref="ArgumentNullException">No set.</exception>
        /// <exception cref="InvalidOperationException">More than the sets' room (8).</exception>
        internal void Add(ICarriedSet set)
        {
            if (set == null)
            {
                throw new ArgumentNullException(nameof(set));
            }

            if (_setCount >= MaxSets)
            {
                throw new InvalidOperationException("too many carried sets");
            }

            _sets[_setCount++] = set;
        }

        /// <summary>
        /// One turn: every carried person, pile and branch on its next spiral point, thrown or flying; then every
        /// <see cref="ICarriedSet"/> in the order added.
        /// </summary>
        internal void Advance()
        {
            AdvanceOwn();
            for (int i = 0; i < _setCount; i++)
            {
                _sets[i].AdvanceCarried(_world);
            }
        }

        private void AdvanceOwn()
        {
            for (int i = 0; i < _carries.Count;)
            {
                Carry carry = _carries[i];
                bool keep = carry.Thing.Kind == EntityKind.Unit ? StepPerson(ref carry) : StepThing(ref carry);
                if (keep)
                {
                    _carries[i] = carry;
                    i++;
                }
                else
                {
                    _carries.RemoveAt(i);
                    if (carry.Thing.Kind == EntityKind.Unit)
                    {
                        UnmarkCarried(carry.Thing);
                        if (_world.Movers.TryGet(carry.Thing, out IMoverPool pool, out int slot))
                        {
                            BodyMachine.EndCarry(ref pool.Mover(slot)); // thrown (lost control) or let go
                        }
                    }
                }
            }
        }

        private void MarkCarried(EntityId unit)
        {
            int slot = unit.Index;
            if (slot >= _carriedUnit.Length)
            {
                // The unit pool grew past the room made at the start (it allocated then too).
                int size = System.Math.Max(slot + 1, _carriedUnit.Length * 2);
                Array.Resize(ref _carriedUnit, size);
                Array.Resize(ref _carriedRecords, size);
            }

            if (_carriedUnit[slot] == unit)
            {
                _carriedRecords[slot]++;
            }
            else
            {
                _carriedUnit[slot] = unit;
                _carriedRecords[slot] = 1;
            }
        }

        private void UnmarkCarried(EntityId unit)
        {
            int slot = unit.Index;
            if (slot < _carriedUnit.Length && _carriedUnit[slot] == unit && --_carriedRecords[slot] <= 0)
            {
                _carriedUnit[slot] = EntityId.None;
                _carriedRecords[slot] = 0;
            }
        }

        /// <summary>True when <paramref name="carrier"/> still carries: alive, not going and not collapsing.</summary>
        internal static bool Carries(World world, EntityId carrier) =>
            world.Entities.Effects.IsAlive(carrier) && !world.Entities.Effects.IsDestroyRequested(carrier)
            && (world.Entities.Effects.Get(carrier).Flags & EffectFlags.Ending) == 0;

        // while below the last point, the carrier alive and not collapsing, on its spiral; else thrown.
        private bool StepPerson(ref Carry carry)
        {
            if (!_world.Harm.IsHarmable(carry.Thing))
            {
                return false;
            }

            ref UnitData unit = ref _world.Entities.Units.Get(carry.Thing);
            if (!unit.Inside.IsNone)
            {
                unit.Activity.SleepUntilTurn = 0;
                return false;
            }

            carry.Step++;
            bool alive = Carries(_world, carry.Carrier);
            if (carry.Step < carry.Lift.Turns && alive && _world.Entities.Effects.Get(carry.Carrier).AgeTurns < carry.Active)
            {
                WorldCoord at = unit.Transform.Position;
                int altitude = unit.Transform.Altitude;
                ref EffectData carrier = ref _world.Entities.Effects.Get(carry.Carrier);
                carry.Lift.Point(_world.Map.Metrics, carrier.Transform.Position, carrier.Transform.Altitude, carry.Step, ref carry.Rng, ref at, ref altitude);
                _world.Entities.MoveUnit(carry.Thing, at, altitude, unit.Transform.Heading, _world.Tick);
                return true;
            }

            // The throw: at a random heading, up, the kill credited to the carrier's owner, kept from the catch.
            carry.Lift.Throw(ref carry.Rng, out int vx, out int vz);
            if (MoverPush.Apply(_world, carry.Thing, vx, carry.Lift.ThrowUp, vz))
            {
                // Knocked off its feet like every push: only its landing rule and credit are the whirlwind's.
                _world.Falls.Add(carry.Thing, carry.Damage, new DamageSource(carry.Owner, carry.Carrier, carry.Death, true), in carry.Rule);
                return false;
            }

            unit = ref _world.Entities.Units.Get(carry.Thing);
            _world.Entities.MoveUnit(carry.Thing, unit.Transform.Position, new TerrainSampler(_world.Map).HeightAt(unit.Transform.Position),
                unit.Transform.Heading, _world.Tick);
            unit.Activity.SleepUntilTurn = 0;
            return false;
        }

        // while linked and n below the last point, spiral point n, then n + 1; then (or the carrier gone) thrown.
        private bool StepThing(ref Carry carry)
        {
            if (!TryTransform(carry.Thing, out EntityTransform t))
            {
                return false;
            }

            WorldCoord at = t.Position;
            int altitude = t.Altitude;
            if (!carry.Thrown)
            {
                if (carry.Step < carry.Lift.Turns && Carries(_world, carry.Carrier))
                {
                    ref EffectData carrier = ref _world.Entities.Effects.Get(carry.Carrier);
                    carry.Lift.Point(_world.Map.Metrics, carrier.Transform.Position, carrier.Transform.Altitude, carry.Step, ref carry.Rng, ref at, ref altitude);
                    carry.Step++;
                    Place(carry.Thing, at, altitude, t.Heading);
                    return true;
                }

                carry.Lift.Throw(ref carry.Rng, out carry.Vx, out carry.Vz);
                carry.Vy = carry.Lift.ThrowUp;
                carry.Thrown = true;
            }

            at = _world.Map.Metrics.Wrap(WorldCoord.FromUnits(at.UnitsX + carry.Vx, at.UnitsZ + carry.Vz));
            altitude += carry.Vy;
            carry.Vy = Math.Max(-carry.Lift.MaxFall, carry.Vy - carry.Lift.Gravity);
            int ground = new TerrainSampler(_world.Map).HeightAt(at);
            if (altitude > ground || carry.Vy > 0)
            {
                Place(carry.Thing, at, altitude, t.Heading);
                return true;
            }

            if (carry.Thing.Kind == EntityKind.Effect)
            {
                _world.EffectServices.End(carry.Thing);
            }
            else
            {
                // Dropped on the sea, it sinks (the scenery's state 2, Terrain.ScenerySinking; the wood pile at once).
                Place(carry.Thing, at, ground, t.Heading);
                Terrain.ScenerySinking.TryStart(_world, carry.Thing);
            }

            return false;
        }

        private bool TryTransform(EntityId thing, out EntityTransform transform)
        {
            EntityRegistry e = _world.Entities;
            if (thing.Kind == EntityKind.Scenery && e.Scenery.IsAlive(thing) && !e.Scenery.IsDestroyRequested(thing))
            {
                transform = e.Scenery.Get(thing).Transform;
                return true;
            }

            if (thing.Kind == EntityKind.Effect && Carries(_world, thing))
            {
                transform = e.Effects.Get(thing).Transform;
                return true;
            }

            transform = default;
            return false;
        }

        private void Place(EntityId thing, WorldCoord at, int altitude, Core.Mathematics.Angle heading)
        {
            if (thing.Kind == EntityKind.Scenery)
            {
                _world.Entities.PlaceScenery(thing, at, altitude, heading, _world.Tick);
            }
            else
            {
                _world.Entities.MoveEffect(thing, at, altitude, heading, _world.Tick);
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_carries.Count);
            foreach (Carry c in _carries)
            {
                hasher.Add(c.Thing.Raw);
                hasher.Add(c.Carrier.Raw);
                hasher.Add((uint)c.Owner.Raw);
                hasher.Add(c.Step | (c.Thrown ? 1 << 16 : 0));
                hasher.Add(c.Active);
                hasher.Add(c.Damage);
                hasher.Add(c.Death);
                hasher.Add(c.Vx);
                hasher.Add(c.Vy);
                hasher.Add(c.Vz);
                hasher.Add(c.Rng);
                c.Rule.AppendTo(ref hasher);
                c.Lift.AppendTo(ref hasher);
            }
        }

        private struct Carry
        {
            public EntityId Thing;
            public EntityId Carrier;
            public TribeId Owner;
            public int Step;
            public int Active;
            public int Damage;
            public int Death;
            public bool Thrown;
            public int Vx;
            public int Vy;
            public int Vz;
            public uint Rng;
            public FallRule Rule;
            public SpiralLift Lift;

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                writer.Add(Thing);
                writer.Add(Carrier);
                writer.Add(Owner);
                writer.Add(Step);
                writer.Add(Active);
                writer.Add(Damage);
                writer.Add(Death);
                writer.Add(Thrown);
                writer.Add(Vx);
                writer.Add(Vy);
                writer.Add(Vz);
                writer.Add(Rng);
                Rule.WriteState(writer);
                Lift.WriteState(writer);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader)
            {
                Thing = reader.ReadEntityId();
                Carrier = reader.ReadEntityId();
                Owner = reader.ReadTribeId();
                Step = reader.ReadInt();
                Active = reader.ReadInt();
                Damage = reader.ReadInt();
                Death = reader.ReadInt();
                Thrown = reader.ReadBool();
                Vx = reader.ReadInt();
                Vy = reader.ReadInt();
                Vz = reader.ReadInt();
                Rng = reader.ReadUInt();
                Rule.ReadState(reader);
                Lift.ReadState(reader);
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_carriedUnit);
            writer.AddArray(_carriedRecords);
            writer.Add(_carries.Count);
            for (int i = 0; i < _carries.Count; i++)
            {
                _carries[i].WriteState(writer);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _carriedUnit, 1 << 24);
            reader.ReadArray(ref _carriedRecords, 1 << 24);
            _carries.Clear();
            int carriesCount = reader.ReadCount(1 << 20);
            for (int i = 0; i < carriesCount; i++)
            {
                var item = default(Carry);
                item.ReadState(reader);
                _carries.Add(item);
            }
        }
    }
}
