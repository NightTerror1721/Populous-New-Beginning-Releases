using System;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The tribe's defence posts and wanted tower sites (plan F15.7b, design part <c>DefencePlan</c>); the Defence manager
    /// keeps the AI's own (origin <see cref="DefencePostOrigin.Ai"/>, not locked) in step with the map, and staffs them all;
    /// Construction builds the tower sites.
    /// </summary>
    public sealed class DefencePlan : IStateHashable
    {
        /// <summary>Most posts.</summary>
        public const int Capacity = 32;

        /// <summary>Most wanted tower sites.</summary>
        public const int MaxTowerSites = 4;

        private readonly DefencePost[] _posts = new DefencePost[Capacity];
        private readonly CellCoord[] _towerSites = new CellCoord[MaxTowerSites];

        private int _lastId;

        /// <summary>Number of posts.</summary>
        public int Count { get; private set; }

        /// <summary>Number of tower sites wanted.</summary>
        public int TowerSiteCount { get; private set; }

        /// <summary>Signature of the approach cells the AI's posts were made for (0 = not made yet).</summary>
        public int Signature { get; internal set; }

        /// <summary>The base centre the AI's posts were made for.</summary>
        public WorldCoord Centre { get; internal set; }

        /// <summary>Post <paramref name="index"/>.</summary>
        public ref DefencePost At(int index) => ref _posts[index];

        /// <summary>Tower site <paramref name="index"/>.</summary>
        public CellCoord TowerSite(int index) => _towerSites[index];

        /// <summary>Adds <paramref name="post"/> with a new id; false when full.</summary>
        public bool Add(in DefencePost post)
        {
            if (Count >= Capacity)
            {
                return false;
            }

            _posts[Count] = post;
            _posts[Count].Id = NextId();
            Count++;
            return true;
        }

        /// <summary>The index of the post with <paramref name="id"/>, or -1.</summary>
        public int IndexOf(int id)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_posts[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>The index of the post <paramref name="task"/> takes units to, or -1.</summary>
        public int IndexOfTask(AiTaskId task)
        {
            for (int i = 0; task.Value != 0 && i < Count; i++)
            {
                if (_posts[i].Task == task)
                {
                    return i;
                }
            }

            return -1;
        }

        // 1 … 65535, wrapping, never one still in use (at most Capacity are, so Capacity + 1 tries always find one).
        private ushort NextId()
        {
            for (int tries = 0; tries <= Capacity; tries++)
            {
                _lastId = _lastId >= ushort.MaxValue ? 1 : _lastId + 1;
                if (IndexOf(_lastId) < 0)
                {
                    break;
                }
            }

            return (ushort)_lastId;
        }

        /// <summary>Removes post <paramref name="index"/> (the last one takes its place).</summary>
        public void RemoveAt(int index)
        {
            if (index < 0 || index >= Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            _posts[index] = _posts[--Count];
            _posts[Count] = default;
        }

        /// <summary>Adds a wanted tower site; false when full.</summary>
        public bool AddTowerSite(CellCoord cell)
        {
            if (TowerSiteCount >= MaxTowerSites)
            {
                return false;
            }

            _towerSites[TowerSiteCount++] = cell;
            return true;
        }

        /// <summary>Forgets the wanted tower sites.</summary>
        public void ClearTowerSites() => TowerSiteCount = 0;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Signature);
            hasher.Add(Centre.RawX);
            hasher.Add(Centre.RawZ);
            hasher.Add(Count);
            hasher.Add(_lastId);
            for (int i = 0; i < Count; i++)
            {
                ref readonly DefencePost post = ref _posts[i];
                hasher.Add(post.Id);
                hasher.Add((int)post.Kind);
                hasher.Add(post.Cell.X);
                hasher.Add(post.Cell.Z);
                hasher.Add(post.To.X);
                hasher.Add(post.To.Z);
                hasher.Add(unchecked((long)post.Tower.Raw));
                hasher.Add(post.Wanted);
                hasher.Add(post.Fire);
                hasher.Add(post.Relevance);
                hasher.Add((int)post.Mode);
                hasher.Add((int)post.Origin);
                hasher.Add(IntBit(post.Locked));
                hasher.Add(post.Task.Value);
                hasher.Add(post.RemakeAt);
                hasher.Add(IntBit(post.Spent));
                hasher.Add(post.Held);
                hasher.Add(post.QuickIdles);
                hasher.Add(post.LastOrderTick);
            }

            hasher.Add(TowerSiteCount);
            for (int i = 0; i < TowerSiteCount; i++)
            {
                hasher.Add(_towerSites[i].X);
                hasher.Add(_towerSites[i].Z);
            }
        }

        private static int IntBit(bool value)
        {
            if (value)
            {
                return 1;
            }

            return 0;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_posts.Length);
            for (int i = 0; i < _posts.Length; i++)
            {
                _posts[i].WriteState(writer);
            }

            writer.AddArray(_towerSites);
            writer.Add(_lastId);
            writer.Add(Count);
            writer.Add(TowerSiteCount);
            writer.Add(Signature);
            writer.Add(Centre);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_posts.Length);
            for (int i = 0; i < _posts.Length; i++)
            {
                _posts[i].ReadState(reader);
            }

            reader.ReadArray(_towerSites.AsSpan());
            _lastId = reader.ReadInt();
            Count = reader.ReadInt();
            TowerSiteCount = reader.ReadInt();
            Signature = reader.ReadInt();
            Centre = reader.ReadWorldCoord();
        }
    }
}
