using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.AI.Tasks
{
    /// <summary>
    /// Fixed-capacity pool of one tribe's tasks with generation-checked ids (0 GC after construction). Slots are reused
    /// lowest first, and iteration is by slot, so the order is deterministic.
    /// </summary>
    public sealed class AiTaskStore : IStateHashable
    {
        /// <summary>Default capacity (AI design: 64 tasks per tribe).</summary>
        public const int DefaultCapacity = 64;

        private readonly AiTask[] _tasks;
        private readonly ushort[] _generations;
        private readonly bool[] _used;
        private readonly int[] _countByClass = new int[4];

        /// <summary>Creates an empty store of <paramref name="capacity"/> slots (1 … 65535).</summary>
        public AiTaskStore(int capacity = DefaultCapacity)
        {
            if (capacity < 1 || capacity > 0xFFFF)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "1 … 65535 slots");
            }

            _tasks = new AiTask[capacity];
            _generations = new ushort[capacity];
            _used = new bool[capacity];
        }

        /// <summary>Number of slots.</summary>
        public int Capacity => _tasks.Length;

        /// <summary>Live tasks.</summary>
        public int Count { get; private set; }

        /// <summary>
        /// Live standing tasks (<see cref="IsStanding"/>): defence posts that hold their unit for as long as the post lasts.
        /// They do not count against <c>maxTasks</c> (eight manned towers blocked all other work).
        /// </summary>
        public int StandingCount { get; private set; }

        /// <summary>True for the kinds that hold a post indefinitely: Guard, Patrol and PopulateTower.</summary>
        public static bool IsStanding(AiTaskKind kind) =>
            kind == AiTaskKind.Guard || kind == AiTaskKind.Patrol || kind == AiTaskKind.PopulateTower;

        /// <summary>Live tasks of <paramref name="priorityClass"/>.</summary>
        public int CountOf(AiPriorityClass priorityClass) => _countByClass[(int)priorityClass];

        /// <summary>True when slot <paramref name="slot"/> holds a live task.</summary>
        public bool IsUsed(int slot) => _used[slot];

        /// <summary>The task in a used slot (iteration by slot).</summary>
        public ref AiTask At(int slot) => ref _tasks[slot];

        /// <summary>True when <paramref name="id"/> names a live task.</summary>
        public bool IsLive(AiTaskId id)
        {
            int slot = id.Slot;
            return !id.IsNone && slot < _tasks.Length && _used[slot] && _generations[slot] == id.Generation;
        }

        /// <summary>The live task <paramref name="id"/>.</summary>
        /// <exception cref="InvalidOperationException">The id is stale or none.</exception>
        public ref AiTask Get(AiTaskId id)
        {
            if (!IsLive(id))
            {
                throw new InvalidOperationException(id + " is not a live task");
            }

            return ref _tasks[id.Slot];
        }

        /// <summary>Tasks added since the store was made (diagnostics: the self-play bench's idle measure; not hashed).</summary>
        public long Added { get; private set; }

        /// <summary>Takes the lowest free slot for a new pending task; false when the store is full.</summary>
        public bool TryAdd(AiTaskKind kind, AiPriorityClass priorityClass, out AiTaskId id)
        {
            for (int slot = 0; slot < _tasks.Length; slot++)
            {
                if (_used[slot])
                {
                    continue;
                }

                int generation = _generations[slot] >= AiTaskId.MaxGeneration ? 1 : _generations[slot] + 1;
                _generations[slot] = (ushort)generation;
                _used[slot] = true;
                id = new AiTaskId(slot, generation);
                _tasks[slot] = new AiTask { Id = id, Kind = kind, Class = priorityClass, Status = AiTaskStatus.Pending, DefinitionId = -1 };
                _countByClass[(int)priorityClass]++;
                Count++;
                if (IsStanding(kind))
                {
                    StandingCount++;
                }

                Added++;
                return true;
            }

            id = AiTaskId.None;
            return false;
        }

        /// <summary>Frees the slot of <paramref name="id"/> (no-op when stale).</summary>
        public void Remove(AiTaskId id)
        {
            if (!IsLive(id))
            {
                return;
            }

            int slot = id.Slot;
            _countByClass[(int)_tasks[slot].Class]--;
            if (IsStanding(_tasks[slot].Kind))
            {
                StandingCount--;
            }

            _used[slot] = false;
            _tasks[slot] = default;
            Count--;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Count);
            for (int slot = 0; slot < _tasks.Length; slot++)
            {
                hasher.Add((uint)_generations[slot]);
                if (_used[slot])
                {
                    _tasks[slot].AppendTo(ref hasher);
                }
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_tasks.Length);
            for (int i = 0; i < _tasks.Length; i++)
            {
                _tasks[i].WriteState(writer);
            }

            writer.AddArray(_generations);
            writer.AddArray(_used);
            writer.AddArray(_countByClass);
            writer.Add(Count);
            writer.Add(StandingCount);
            writer.Add(Added);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_tasks.Length);
            for (int i = 0; i < _tasks.Length; i++)
            {
                _tasks[i].ReadState(reader);
            }

            reader.ReadArray(_generations.AsSpan());
            reader.ReadArray(_used.AsSpan());
            reader.ReadArray(_countByClass.AsSpan());
            Count = reader.ReadInt();
            StandingCount = reader.ReadInt();
            Added = reader.ReadLong();
        }
    }
}
