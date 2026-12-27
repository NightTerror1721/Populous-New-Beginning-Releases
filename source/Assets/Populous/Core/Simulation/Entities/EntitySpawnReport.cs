using System;
using System.Collections.Generic;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// What <see cref="LevelPopulator"/> created and skipped: per (kind, definition id) in first-seen order, and per skip
    /// reason. Built once at match creation (allocates).
    /// </summary>
    public sealed class EntitySpawnReport
    {
        private readonly List<Group> _groups = new List<Group>();
        private readonly int[] _skippedByReason = new int[MaxReason() + 1];

        /// <summary>Entities created.</summary>
        public int Created { get; private set; }

        /// <summary>Placements skipped, for any reason.</summary>
        public int Skipped { get; private set; }

        /// <summary>Entities of <paramref name="kind"/> created from the definition <paramref name="definitionId"/>.</summary>
        public int CountCreated(EntityKind kind, string definitionId)
        {
            int index = Find(kind, definitionId, SpawnSkipReason.None);
            return index < 0 ? 0 : _groups[index].Count;
        }

        /// <summary>Placements skipped for <paramref name="reason"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><see cref="SpawnSkipReason.None"/> or an unknown reason.</exception>
        public int CountSkipped(SpawnSkipReason reason)
        {
            if (reason == SpawnSkipReason.None || (int)reason >= _skippedByReason.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(reason), reason, "Not a skip reason.");
            }
            return _skippedByReason[(int)reason];
        }

        /// <summary>One Info line per group ("Unit brave: 8 created"), then the totals.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="log"/> is null.</exception>
        public void WriteTo(ILog log)
        {
            if (log == null)
            {
                throw new ArgumentNullException(nameof(log));
            }
            if (!log.IsEnabled(LogLevel.Info))
            {
                return;
            }

            for (int i = 0; i < _groups.Count; i++)
            {
                Group group = _groups[i];
                string what = group.Reason == SpawnSkipReason.None ? " created" : " skipped (" + group.Reason + ")";
                log.Info(LogCategories.Simulation, group.Kind + " " + group.DefinitionId + ": " + group.Count + what);
            }
            log.Info(LogCategories.Simulation, "Level entities: " + Created + " created, " + Skipped + " skipped.");
        }

        internal void AddCreated(EntityKind kind, string definitionId)
        {
            Add(kind, definitionId, SpawnSkipReason.None);
            Created++;
        }

        internal void AddSkipped(EntityKind kind, string definitionId, SpawnSkipReason reason)
        {
            Add(kind, definitionId, reason);
            _skippedByReason[(int)reason]++;
            Skipped++;
        }

        private static int MaxReason()
        {
            int max = 0;
            foreach (SpawnSkipReason reason in (SpawnSkipReason[])Enum.GetValues(typeof(SpawnSkipReason)))
            {
                max = Math.Max(max, (int)reason);
            }
            return max;
        }

        private void Add(EntityKind kind, string definitionId, SpawnSkipReason reason)
        {
            int index = Find(kind, definitionId, reason);
            if (index < 0)
            {
                _groups.Add(new Group(kind, definitionId, reason, 1));
                return;
            }
            Group group = _groups[index];
            _groups[index] = new Group(group.Kind, group.DefinitionId, group.Reason, group.Count + 1);
        }

        private int Find(EntityKind kind, string definitionId, SpawnSkipReason reason)
        {
            for (int i = 0; i < _groups.Count; i++)
            {
                Group group = _groups[i];
                if (group.Kind == kind && group.Reason == reason && string.Equals(group.DefinitionId, definitionId, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return -1;
        }

        private readonly struct Group
        {
            public Group(EntityKind kind, string definitionId, SpawnSkipReason reason, int count)
            {
                Kind = kind;
                DefinitionId = definitionId;
                Reason = reason;
                Count = count;
            }

            public EntityKind Kind { get; }

            public string DefinitionId { get; }

            public SpawnSkipReason Reason { get; }

            public int Count { get; }
        }
    }
}
