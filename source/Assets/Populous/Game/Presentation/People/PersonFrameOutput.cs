using System;
using Populous.Presentation.Entities;
using Unity.Collections;

namespace Populous.Presentation.People
{
    /// <summary>
    /// This frame's result for every person, by unit slot (plan F18.1 P6): the cell drawn (−1: not drawn) and its batch instance
    /// (foot, quad, uv, sea). Written by <see cref="PersonView.Refresh"/> or by the people job; read by the views for picking.
    /// </summary>
    public sealed class PersonFrameOutput : IDisposable
    {
        private NativeArray<int> _cells;
        private NativeArray<PersonBatch.Instance> _instances;
        private bool _closed; // disposed for good: late hides (the scene closing) write nothing

        /// <summary>The camera of the frame the results belong to.</summary>
        public CameraFrame Camera { get; set; }

        /// <summary>Cell per slot (−1: not drawn).</summary>
        public NativeArray<int> Cells => _cells;

        /// <summary>Instance per slot (valid where the cell is drawn).</summary>
        public NativeArray<PersonBatch.Instance> Instances => _instances;

        /// <summary>Slots held.</summary>
        public int Capacity => _cells.IsCreated ? _cells.Length : 0;

        /// <summary>Room for slots 0 … <paramref name="slots"/> − 1 (grown by doubling; new slots are not drawn).</summary>
        public void Ensure(int slots)
        {
            if (slots <= Capacity)
            {
                return;
            }

            int capacity = Math.Max(slots, Math.Max(256, Capacity * 2));
            var cells = new NativeArray<int>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            var instances = new NativeArray<PersonBatch.Instance>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            int kept = Capacity;
            if (kept > 0)
            {
                NativeArray<int>.Copy(_cells, cells, kept);
                NativeArray<PersonBatch.Instance>.Copy(_instances, instances, kept);
            }

            for (int i = kept; i < capacity; i++)
            {
                cells[i] = -1;
            }

            Release();
            _cells = cells;
            _instances = instances;
        }

        /// <summary>The cell drawn in <paramref name="slot"/> this frame, −1 when none.</summary>
        public int CellAt(int slot) => (uint)slot < (uint)Capacity ? _cells[slot] : -1;

        /// <summary>The instance drawn in <paramref name="slot"/> (valid when <see cref="CellAt"/> is not −1).</summary>
        public PersonBatch.Instance InstanceAt(int slot) => _instances[slot];

        /// <summary>Records <paramref name="slot"/>'s result.</summary>
        public void Set(int slot, int cell, in PersonBatch.Instance instance)
        {
            if (_closed || slot < 0)
            {
                return;
            }

            Ensure(slot + 1);
            _cells[slot] = cell;
            if (cell >= 0)
            {
                _instances[slot] = instance;
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _closed = true;
            Release();
        }

        private void Release()
        {
            if (_cells.IsCreated)
            {
                _cells.Dispose();
            }

            if (_instances.IsCreated)
            {
                _instances.Dispose();
            }
        }
    }
}
