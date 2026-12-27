using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace Populous.Presentation.People
{
    /// <summary>
    /// Gathers the people drawn by <see cref="PersonFrameJob"/> into the batch's upload array, grouped by texture (a counting sort in
    /// slot-list order, as <see cref="PersonBatch.Draw"/> does with what views add): <see cref="GroupCounts"/>[g] people of group g.
    /// </summary>
    [BurstCompile]
    public unsafe struct PersonGroupJob : IJob
    {
        /// <summary>Slots of the active views.</summary>
        [NativeDisableUnsafePtrRestriction] public int* Slots;

        /// <summary>Active views.</summary>
        public int Count;

        /// <summary>Cell per slot (−1: not drawn).</summary>
        [ReadOnly] public NativeArray<int> Cells;

        /// <summary>Instance per slot.</summary>
        [ReadOnly] public NativeArray<PersonBatch.Instance> Instances;

        /// <summary>The looks (the cells' groups).</summary>
        public PersonTables.Data Tables;

        /// <summary>People per group (cleared here), then where each group starts in <see cref="Upload"/> is their running sum.</summary>
        public NativeArray<int> GroupCounts;

        /// <summary>Running starts, one per group (scratch).</summary>
        public NativeArray<int> GroupStarts;

        /// <summary>The batch's upload array.</summary>
        [NativeDisableContainerSafetyRestriction] public NativeArray<PersonBatch.Instance> Upload;

        /// <summary>[0] = people drawn.</summary>
        public NativeArray<int> Drawn;

        /// <inheritdoc />
        public void Execute()
        {
            int groups = GroupCounts.Length;
            for (int g = 0; g < groups; g++)
            {
                GroupCounts[g] = 0;
            }

            int drawn = 0;
            for (int i = 0; i < Count; i++)
            {
                int cell = Cells[Slots[i]];
                if (cell >= 0)
                {
                    GroupCounts[Tables.Cells[cell].Group]++;
                    drawn++;
                }
            }

            int start = 0;
            for (int g = 0; g < groups; g++)
            {
                GroupStarts[g] = start;
                start += GroupCounts[g];
            }

            for (int i = 0; i < Count; i++)
            {
                int slot = Slots[i];
                int cell = Cells[slot];
                if (cell >= 0)
                {
                    int group = Tables.Cells[cell].Group;
                    Upload[GroupStarts[group]] = Instances[slot];
                    GroupStarts[group]++;
                }
            }

            Drawn[0] = drawn;
        }
    }
}
