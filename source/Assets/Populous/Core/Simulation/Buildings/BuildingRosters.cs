using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Who works at or lives in each building (plan F9.7, D6): per building slot, a run of builders (with their task) and a run
    /// of occupants (F9.9) and its door queue, each at most <see cref="PerRun"/> long (sized from the definitions), in one
    /// array that grows with the buildings pool (never per tick). Kept in join order, so the coordinator is deterministic.
    /// Hashed.
    /// </summary>
    public sealed class BuildingRosters : IStateHashable, IBuildingRostersView
    {
        /// <summary>Run length when none is given (the largest original crew is 20).</summary>
        public const int DefaultPerRun = 32;

        private const int Kinds = 3;

        private EntityId[] _units;
        private BuilderTask[] _tasks;
        private int[] _counts;

        /// <summary>
        /// Rosters for <paramref name="buildingSlots"/> building slots (it grows when a slot past them is used), each run up to
        /// <paramref name="perRun"/> members.
        /// </summary>
        public BuildingRosters(int buildingSlots, int perRun = DefaultPerRun)
        {
            PerRun = Math.Max(1, perRun);
            Allocate(Math.Max(1, buildingSlots));
        }

        /// <summary>Most builders or occupants of one building.</summary>
        public int PerRun { get; }

        /// <summary>The run length <paramref name="definitions"/> need: their largest crew or room (at least 1).</summary>
        public static int PerRunFor(Populous.Simulation.Definitions.MatchDefinitions definitions)
        {
            int most = 1;
            for (int i = 0; i < definitions.BuildingCount; i++)
            {
                Populous.Data.Definitions.BuildingDefinition building = definitions.Building(Populous.Simulation.Entities.DefinitionIndex.FromInt(i)).Definition;
                most = Math.Max(most, Math.Max(building.MaxBuilders, building.Room));
            }

            return most;
        }

        /// <summary>Number of members of <paramref name="kind"/> at the building in <paramref name="slot"/>.</summary>
        public int Count(int slot, RosterKind kind) => slot < Slots ? _counts[(slot * Kinds) + (int)kind] : 0;

        /// <summary>The members of <paramref name="kind"/>, join order.</summary>
        public ReadOnlySpan<EntityId> Of(int slot, RosterKind kind) =>
            slot < Slots ? new ReadOnlySpan<EntityId>(_units, Base(slot, kind), Count(slot, kind)) : ReadOnlySpan<EntityId>.Empty;

        /// <summary>Adds <paramref name="unit"/> (once); returns its index, or −1 when the run is full.</summary>
        public int Add(int slot, RosterKind kind, EntityId unit)
        {
            EnsureSlot(slot);
            int existing = IndexOf(slot, kind, unit);
            if (existing >= 0)
            {
                return existing;
            }

            ref int count = ref _counts[(slot * Kinds) + (int)kind];
            if (count >= PerRun)
            {
                return -1;
            }

            int at = Base(slot, kind) + count;
            _units[at] = unit;
            _tasks[at] = BuilderTask.None;
            return count++;
        }

        /// <summary>Removes <paramref name="unit"/>, keeping the others' order; false when it was not there.</summary>
        public bool Remove(int slot, RosterKind kind, EntityId unit)
        {
            int index = IndexOf(slot, kind, unit);
            if (index < 0)
            {
                return false;
            }

            ref int count = ref _counts[(slot * Kinds) + (int)kind];
            int start = Base(slot, kind);
            for (int i = index; i < count - 1; i++)
            {
                _units[start + i] = _units[start + i + 1];
                _tasks[start + i] = _tasks[start + i + 1];
            }

            count--;
            _units[start + count] = EntityId.None;
            _tasks[start + count] = BuilderTask.None;
            return true;
        }

        /// <summary>The index of <paramref name="unit"/> in the run, or −1.</summary>
        public int IndexOf(int slot, RosterKind kind, EntityId unit)
        {
            int count = Count(slot, kind);
            int start = slot < Slots ? Base(slot, kind) : 0;
            for (int i = 0; i < count; i++)
            {
                if (_units[start + i] == unit)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>The task of builder <paramref name="index"/>.</summary>
        public BuilderTask TaskAt(int slot, int index) => _tasks[Base(slot, RosterKind.Builders) + index];

        /// <summary>The task of <paramref name="unit"/>, or none when it is not a builder there.</summary>
        public BuilderTask TaskOf(int slot, EntityId unit)
        {
            int index = IndexOf(slot, RosterKind.Builders, unit);
            return index < 0 ? BuilderTask.None : TaskAt(slot, index);
        }

        /// <summary>Gives builder <paramref name="index"/> a task.</summary>
        public void SetTask(int slot, int index, BuilderTask task) => _tasks[Base(slot, RosterKind.Builders) + index] = task;

        /// <summary>
        /// Empties one run of a building: the builders of a repaired, collapsing or dismantled building go, while the
        /// people inside stay listed until they leave.
        /// </summary>
        public void ClearRun(int slot, RosterKind kind)
        {
            if (slot >= Slots)
            {
                return;
            }

            int start = Base(slot, kind);
            for (int i = 0; i < PerRun; i++)
            {
                _units[start + i] = EntityId.None;
                _tasks[start + i] = BuilderTask.None;
            }

            _counts[(slot * Kinds) + (int)kind] = 0;
        }

        /// <summary>Empties both runs of a building (removed).</summary>
        public void Clear(int slot)
        {
            if (slot >= Slots)
            {
                return;
            }

            for (int k = 0; k < Kinds; k++)
            {
                int start = Base(slot, (RosterKind)k);
                for (int i = 0; i < PerRun; i++)
                {
                    _units[start + i] = EntityId.None;
                    _tasks[start + i] = BuilderTask.None;
                }

                _counts[(slot * Kinds) + k] = 0;
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Slots);
            for (int slot = 0; slot < Slots; slot++)
            {
                for (int k = 0; k < Kinds; k++)
                {
                    int count = _counts[(slot * Kinds) + k];
                    if (count == 0)
                    {
                        continue;
                    }

                    hasher.Add((slot * Kinds) + k);
                    int start = Base(slot, (RosterKind)k);
                    for (int i = 0; i < count; i++)
                    {
                        hasher.Add(_units[start + i].Raw);
                        hasher.Add((uint)_tasks[start + i]);
                    }
                }
            }
        }

        private int Slots => _counts.Length / Kinds;

        private int Base(int slot, RosterKind kind) => ((slot * Kinds) + (int)kind) * PerRun;

        private void EnsureSlot(int slot)
        {
            if (slot < Slots)
            {
                return;
            }

            int slots = Slots;
            while (slots <= slot)
            {
                slots *= 2;
            }

            EntityId[] units = _units;
            BuilderTask[] tasks = _tasks;
            int[] counts = _counts;
            Allocate(slots);
            Array.Copy(units, _units, units.Length);
            Array.Copy(tasks, _tasks, tasks.Length);
            Array.Copy(counts, _counts, counts.Length);
        }

        private void Allocate(int slots)
        {
            _units = new EntityId[slots * Kinds * PerRun];
            _tasks = new BuilderTask[slots * Kinds * PerRun];
            _counts = new int[slots * Kinds];
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_units);
            writer.Add(_tasks.Length);
            for (int i = 0; i < _tasks.Length; i++)
            {
                writer.Add((byte)_tasks[i]);
            }

            writer.AddArray(_counts);
            // not saved, fixed at build: PerRun
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _units, 1 << 24);
            int tasksCount = reader.ReadCount(1 << 24);
            if (_tasks.Length != tasksCount)
            {
                _tasks = new BuilderTask[tasksCount];
            }

            for (int i = 0; i < _tasks.Length; i++)
            {
                _tasks[i] = (Populous.Simulation.Buildings.BuilderTask)reader.ReadByte();
            }

            reader.ReadArray(ref _counts, 1 << 24);
        }
    }
}
