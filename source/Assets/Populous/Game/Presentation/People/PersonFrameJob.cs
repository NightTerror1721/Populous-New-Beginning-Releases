using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace Populous.Presentation.People
{
    /// <summary>
    /// <see cref="PersonFrame.Compute"/> for every active person (plan F18.1 P6), in parallel with Burst: reads each unit where the
    /// simulation keeps it (its pool's pages, pinned for the frame) and writes the cell and instance at the unit's slot.
    /// </summary>
    [BurstCompile]
    public unsafe struct PersonFrameJob : IJobParallelFor
    {
        /// <summary>Slots of the active views, one per index.</summary>
        [NativeDisableUnsafePtrRestriction] public int* Slots;

        /// <summary>The id shown in each slot.</summary>
        [NativeDisableUnsafePtrRestriction] public EntityId* Ids;

        /// <summary>The units pool's pages (each a pinned <c>UnitData[]</c>).</summary>
        [ReadOnly] public NativeArray<IntPtr> Pages;

        /// <summary>Log2 of the page size.</summary>
        public int PageShift;

        /// <summary>The frame's shared settings.</summary>
        public PersonFrameSettings Frame;

        /// <summary>The frame's sets.</summary>
        public PersonFrameSets.Data Sets;

        /// <summary>The looks.</summary>
        public PersonTables.Data Tables;

        /// <summary>Cell per slot (−1: not drawn).</summary>
        [NativeDisableParallelForRestriction] public NativeArray<int> Cells;

        /// <summary>Instance per slot.</summary>
        [NativeDisableParallelForRestriction] public NativeArray<PersonBatch.Instance> Instances;

        /// <inheritdoc />
        public void Execute(int index)
        {
            int slot = Slots[index];
            int mask = (1 << PageShift) - 1;
            ref UnitData unit = ref UnsafeUtility.ArrayElementAsRef<UnitData>((void*)Pages[slot >> PageShift], slot & mask);
            if (PersonFrame.Compute(in unit, Ids[slot].Raw, in Frame, in Sets, in Tables, out PersonBatch.Instance instance, out int cell))
            {
                Cells[slot] = cell;
                Instances[slot] = instance;
            }
            else
            {
                Cells[slot] = -1;
            }
        }
    }
}
