using System;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.AI.Squads
{
    /// <summary>The squads of one tribe (plan F15.8a): a fixed array of slots, found by the task that owns each.</summary>
    public sealed class SquadStore : IStateHashable
    {
        /// <summary>Most squads at once.</summary>
        public const int Capacity = 16;

        private readonly Squad[] _squads = new Squad[Capacity];
        private readonly bool[] _used = new bool[Capacity];

        /// <summary>Number of squads.</summary>
        public int Count { get; private set; }

        /// <summary>True when slot <paramref name="slot"/> holds a squad.</summary>
        public bool IsUsed(int slot) => slot >= 0 && slot < Capacity && _used[slot];

        /// <summary>Slot <paramref name="slot"/>.</summary>
        public ref Squad At(int slot) => ref _squads[slot];

        /// <summary>The slot of the squad <paramref name="task"/> owns, or -1.</summary>
        public int IndexOf(AiTaskId task)
        {
            for (int slot = 0; slot < Capacity; slot++)
            {
                if (_used[slot] && _squads[slot].Task == task)
                {
                    return slot;
                }
            }

            return -1;
        }

        /// <summary>Stores <paramref name="squad"/> in a free slot; false when full or the task already has one.</summary>
        public bool TryAdd(in Squad squad, out int slot)
        {
            slot = -1;
            if (squad.Task.IsNone || IndexOf(squad.Task) >= 0)
            {
                return false;
            }

            for (int i = 0; i < Capacity; i++)
            {
                if (!_used[i])
                {
                    _squads[i] = squad;
                    _used[i] = true;
                    Count++;
                    slot = i;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Drops the squad <paramref name="task"/> owns; false when it has none.</summary>
        public bool Remove(AiTaskId task)
        {
            int slot = IndexOf(task);
            if (slot < 0)
            {
                return false;
            }

            _used[slot] = false;
            _squads[slot] = default;
            Count--;
            return true;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Count);
            for (int slot = 0; slot < Capacity; slot++)
            {
                if (!_used[slot])
                {
                    continue;
                }

                ref readonly Squad squad = ref _squads[slot];
                hasher.Add(slot);
                hasher.Add(squad.Task.Value);
                hasher.Add((int)squad.Role);
                hasher.Add((int)squad.State);
                hasher.Add(squad.Rally.RawX);
                hasher.Add(squad.Rally.RawZ);
                hasher.Add(squad.Target.RawX);
                hasher.Add(squad.Target.RawZ);
                hasher.Add(unchecked((long)squad.TargetEntity.Raw));
                hasher.Add(squad.Enemy.Raw);
                hasher.Add(squad.HoldUntil);
                hasher.Add(unchecked((long)squad.Focus.Raw));
                hasher.Add(squad.FocusTick);
                hasher.Add(squad.Home.RawX);
                hasher.Add(squad.Home.RawZ);
                hasher.Add(squad.StartStrength);
                hasher.Add(squad.Since);
                hasher.Add(squad.Ordered);
                hasher.Add(squad.Centre.RawX);
                hasher.Add(squad.Centre.RawZ);
                hasher.Add(squad.WithShaman);
                hasher.Add(squad.HasOpener);
                hasher.Add(squad.Opener);
                hasher.Add(squad.OpenerCasts);
                hasher.Add(squad.OpenerUntil);
                hasher.Add(squad.OpenerDone);
                hasher.Add(squad.SpellPlan);
                hasher.Add(squad.SpellSent);
                hasher.Add((int)squad.Mode);
                hasher.Add(squad.Landing.RawX);
                hasher.Add(squad.Landing.RawZ);
                hasher.Add(squad.RideUntil);
                hasher.Add(squad.RideLate);
                hasher.Add(squad.RegroupAfter);
                hasher.Add(squad.PreacherTick);
                hasher.Add(squad.OpenerAt.RawX);
                hasher.Add(squad.OpenerAt.RawZ);
                hasher.Add(squad.LastStopDistance);
                hasher.Add(squad.Staged);
                hasher.Add(squad.StopUntil);
                hasher.Add(squad.OrderTick);
                if (squad.Homeward || squad.NoRetreat)
                {
                    // Only for a wave that could not walk home from overseas (older states hash as before).
                    int bits = squad.Homeward ? 1 : 0;
                    if (squad.NoRetreat)
                    {
                        bits |= 2;
                    }

                    hasher.Add(0x484F4D45 ^ bits);
                }

                if (squad.KnowsBase)
                {
                    hasher.Add(squad.EnemyBase.RawX);
                    hasher.Add(squad.EnemyBase.RawZ);
                }

                if (squad.ProgressTick != 0 || squad.StallTick != 0)
                {
                    // Attack plan PR 1 watchdogs (older states hash as before).
                    hasher.Add(squad.ProgressTick);
                    hasher.Add(squad.BestDistance);
                    hasher.Add(squad.StallTick);
                    hasher.Add(squad.StallWood);
                }

                if (squad.DetachTick != 0)
                {
                    hasher.Add(squad.DetachTick); // attack plan PR 3
                }

                if (!squad.Escaped.IsNone)
                {
                    hasher.Add(unchecked((long)squad.Escaped.Raw)); // huntRemnant (older states hash as before)
                    hasher.Add(squad.EscapedUntil);
                }
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_squads.Length);
            for (int i = 0; i < _squads.Length; i++)
            {
                _squads[i].WriteState(writer);
            }

            writer.AddArray(_used);
            writer.Add(Count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader, ushort version)
        {
            reader.ExpectCount(_squads.Length);
            for (int i = 0; i < _squads.Length; i++)
            {
                _squads[i].ReadState(reader, version);
            }

            reader.ReadArray(_used.AsSpan());
            Count = reader.ReadInt();
        }
    }
}
