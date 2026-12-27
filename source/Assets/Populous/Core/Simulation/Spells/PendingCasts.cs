using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Spells
{
    /// <summary>
    /// Paid casts whose shaman left her trance before the shot (so a shaman pulled into a fight or given a new order mid-trance
    /// still casts). The shot leaves on the shaman's turn when the trance would have ended, still after the thing it follows; a
    /// dead shaman's cast is lost.
    /// </summary>
    public sealed class PendingCasts
    {
        /// <summary>Casts that can wait at once.</summary>
        public const int Capacity = 16;

        // The saved state has had 32 records since 0.1.0, one a cast, far more than eight shamans can leave waiting. The first half
        // holds the casts; record Capacity + i holds, as its caster, the thing cast i goes after. So the state keeps its layout: a
        // save of any version loads in any other, an older one finds no targets there and an older game does not look at them.
        private readonly World _world;
        private readonly Entry[] _entries = new Entry[2 * Capacity];
        private int _count;

        internal PendingCasts(World world)
        {
            _world = world;
        }

        /// <summary>Casts waiting.</summary>
        public int Count => _count;

        /// <summary>
        /// Keeps the cast of <paramref name="caster"/> at <paramref name="aim"/> (and at <paramref name="target"/>, the thing
        /// pointed at, or none) going: its shot leaves after <paramref name="turnsLeft"/> of her turns.
        /// </summary>
        internal void Add(EntityId caster, TribeId tribe, int spell, WorldCoord aim, EntityId target, int turnsLeft)
        {
            if (_count >= Capacity)
            {
                return;
            }

            _entries[Capacity + _count] = new Entry { Caster = target };
            _entries[_count++] = new Entry { Caster = caster, Tribe = tribe, Spell = spell, Aim = aim, TurnsLeft = turnsLeft };
        }

        /// <summary>Counts the waiting casts down on their shamans' turns and launches the ones that are due (once per tick).</summary>
        internal void Advance(long tick)
        {
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            EntityPool<UnitData> units = _world.Entities.Units;
            int i = 0;
            while (i < _count)
            {
                ref Entry e = ref _entries[i];
                if (!units.IsAlive(e.Caster) || units.Get(e.Caster).Life != Units.UnitLife.Alive)
                {
                    RemoveAt(i); // no shaman, the spell dies
                    continue;
                }

                ref UnitData shaman = ref units.Get(e.Caster);
                if (!UnitTurn.IsTurnTick(tick, shaman.TurnSeed, ticksPerTurn))
                {
                    i++;
                    continue;
                }

                EntityId target = TargetOf(i);
                e.Aim = Casting.FollowedPoint(_world, e.Spell, target, e.Aim);
                if (e.TurnsLeft > 0)
                {
                    e.TurnsLeft--;
                    i++;
                    continue;
                }

                Entry due = e;
                RemoveAt(i);
                Launch(_world, due.Caster, due.Tribe, due.Spell, due.Aim, target);
            }
        }

        /// <summary>
        /// The shot of a paid cast (the end of the trance, <see cref="Behaviours.Activities.CastActivity"/>) toward
        /// <paramref name="aim"/>, after <paramref name="target"/> when the spell follows it. The caster's cell is remembered
        /// for the tribe's sky shots.
        /// </summary>
        internal static bool Launch(World world, EntityId caster, TribeId tribe, int spell, WorldCoord aim, EntityId target)
        {
            if (!Casting.Launch(world, tribe, spell, caster, aim, target, true))
            {
                return false;
            }

            ref UnitData shaman = ref world.Entities.Units.Get(caster);
            MapMetrics metrics = world.Map.Metrics;
            world.ShamanLife.RecordCast(tribe, metrics.CellOf(shaman.Transform.Position));

            // At the launch the shaman hops 0x30 up unless she stands on a building's cell.
            if (!world.Footprints.TryGetBuilding(metrics.CellOf(shaman.Transform.Position), out _))
            {
                MoverPush.Hop(world, caster, world.Definitions.Source.SpellRules.LaunchHop);
            }

            return true;
        }

        /// <summary>Adds the waiting casts to <paramref name="hasher"/> (nothing when none wait).</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < _count; i++)
            {
                ref Entry e = ref _entries[i];
                hasher.Add(e.Caster.Raw);
                hasher.Add((uint)e.Tribe.Raw | ((uint)e.Spell << 8));
                hasher.Add(e.Aim.RawX);
                hasher.Add(e.Aim.RawZ);
                hasher.Add(e.TurnsLeft);
                EntityId target = TargetOf(i);
                if (!target.IsNone)
                {
                    hasher.Add(target.Raw);
                }
            }
        }

        // The thing cast index goes after, or none. With more casts than Capacity (a save of an older game) the second half holds casts.
        private EntityId TargetOf(int index) => _count <= Capacity ? _entries[Capacity + index].Caster : EntityId.None;

        private void RemoveAt(int index)
        {
            // Keeps the order (casts launch in the order they were left).
            Shift(index, _count);
            if (_count <= Capacity)
            {
                Shift(Capacity + index, Capacity + _count);
            }

            _count--;
        }

        private void Shift(int index, int end)
        {
            for (int j = index + 1; j < end; j++)
            {
                _entries[j - 1] = _entries[j];
            }

            _entries[end - 1] = default;
        }

        private struct Entry
        {
            public EntityId Caster;
            public TribeId Tribe;
            public int Spell;
            public WorldCoord Aim;
            public int TurnsLeft;

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                writer.Add(Caster);
                writer.Add(Tribe);
                writer.Add(Spell);
                writer.Add(Aim);
                writer.Add(TurnsLeft);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader)
            {
                Caster = reader.ReadEntityId();
                Tribe = reader.ReadTribeId();
                Spell = reader.ReadInt();
                Aim = reader.ReadWorldCoord();
                TurnsLeft = reader.ReadInt();
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_entries.Length);
            for (int i = 0; i < _entries.Length; i++)
            {
                _entries[i].WriteState(writer);
            }

            writer.Add(_count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_entries.Length);
            for (int i = 0; i < _entries.Length; i++)
            {
                _entries[i].ReadState(reader);
            }

            _count = reader.ReadInt();
        }
    }
}
