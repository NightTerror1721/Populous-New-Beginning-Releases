using System;
using System.Runtime.InteropServices;
using Populous.Core.Identity;
using Populous.Presentation.Entities;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace Populous.Presentation.People
{
    /// <summary>
    /// Draws every person of a frame with Burst jobs (plan F18.1 P6): pins the units pool's pages and the registry's slot lists,
    /// runs <see cref="PersonFrameJob"/> over the active people (in parallel) and <see cref="PersonGroupJob"/> into the batch's upload
    /// array, waits for both and draws. Same result as refreshing each <see cref="PersonView"/>, which stays the reference.
    /// </summary>
    public sealed unsafe class PersonJobs : IDisposable
    {
        // The grouping, upload and draw calls, as the view-by-view path's batch draw (the benchmark's people batch column).
        private static readonly Unity.Profiling.ProfilerMarker BatchMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.People.Batch");

        /// <summary>People per job batch of the parallel job.</summary>
        public const int InnerBatch = 64;

        private NativeArray<IntPtr> _pages;
        private ulong[] _pins = Array.Empty<ulong>(); // GC handles of the pinned pages
        private NativeArray<int> _groupCounts;
        private NativeArray<int> _groupStarts;
        private NativeArray<int> _drawn = new NativeArray<int>(1, Allocator.Persistent);

        /// <summary>People drawn by the last <see cref="Draw"/>.</summary>
        public int LastDrawn { get; private set; }

        /// <summary>
        /// Computes and draws the people of <paramref name="registry"/> (its active unit views) in <paramref name="world"/> for
        /// <paramref name="camera"/>; <paramref name="context"/>'s sets must be this frame's.
        /// </summary>
        public void Draw(IWorldView world, EntityViewRegistry registry, PersonViewContext context, float alpha, in CameraFrame camera)
        {
            LastDrawn = 0;
            context.Batch.Begin();
            ReadOnlySpan<int> slots = registry.ActiveSlots(EntityKind.Unit);
            ReadOnlySpan<EntityId> ids = registry.IdsBySlot(EntityKind.Unit);
            EntityPoolView<UnitData> units = world.Entities.Units;
            context.Output.Ensure(Math.Max(ids.Length, units.Capacity));
            context.Output.Camera = camera;
            if (slots.Length == 0 || !context.Tables.IsBuilt)
            {
                context.Batch.DrawUploaded(0, default); // nobody this frame: the counts say so
                return;
            }

            int pageCount = units.PageCount;
            PinPages(units, pageCount);
            try
            {
                int groups = Math.Max(1, context.Batch.GroupCount);
                EnsureGroups(groups);
                PersonTables.Data tables = context.Tables.Tables;
                fixed (int* slotPointer = slots)
                fixed (EntityId* idPointer = ids)
                {
                    var frameJob = new PersonFrameJob
                    {
                        Slots = slotPointer,
                        Ids = idPointer,
                        Pages = _pages,
                        PageShift = Log2(units.PageSize),
                        Frame = PersonFrameSettings.Of(world, in camera, alpha, context.Viewer, context.Scale.UnitsPerHeight),
                        Sets = context.Sets.Sets,
                        Tables = tables,
                        Cells = context.Output.Cells,
                        Instances = context.Output.Instances,
                    };
                    frameJob.Schedule(slots.Length, InnerBatch).Complete();
                    if (!PersonBatch.Supported)
                    {
                        context.Batch.DrawUploaded(0, default);
                        return;
                    }

                    BatchMarker.Begin();
                    var groupJob = new PersonGroupJob
                    {
                        Slots = slotPointer,
                        Count = slots.Length,
                        Cells = context.Output.Cells,
                        Instances = context.Output.Instances,
                        Tables = tables,
                        GroupCounts = _groupCounts.GetSubArray(0, groups),
                        GroupStarts = _groupStarts.GetSubArray(0, groups),
                        Upload = context.Batch.UploadFor(slots.Length),
                        Drawn = _drawn,
                    };
                    groupJob.Schedule().Complete();
                }

                LastDrawn = _drawn[0];
                context.Batch.DrawUploaded(LastDrawn, _groupCounts.GetSubArray(0, groups));
                BatchMarker.End();
            }
            finally
            {
                UnpinPages(pageCount);
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_pages.IsCreated)
            {
                _pages.Dispose();
            }

            if (_groupCounts.IsCreated)
            {
                _groupCounts.Dispose();
                _groupStarts.Dispose();
            }

            if (_drawn.IsCreated)
            {
                _drawn.Dispose();
            }
        }

        private void PinPages(EntityPoolView<UnitData> units, int pageCount)
        {
            if (!_pages.IsCreated || _pages.Length < pageCount)
            {
                if (_pages.IsCreated)
                {
                    _pages.Dispose();
                }

                _pages = new NativeArray<IntPtr>(Math.Max(pageCount, 8), Allocator.Persistent);
                Array.Resize(ref _pins, _pages.Length);
            }

            for (int page = 0; page < pageCount; page++)
            {
                if (!MemoryMarshal.TryGetArray(units.ReadPage(page), out ArraySegment<UnitData> segment) || segment.Offset != 0)
                {
                    throw new InvalidOperationException("a units page is not a whole array");
                }

                _pages[page] = (IntPtr)UnsafeUtility.PinGCArrayAndGetDataAddress(segment.Array, out _pins[page]);
            }
        }

        private void UnpinPages(int pageCount)
        {
            for (int page = 0; page < pageCount; page++)
            {
                if (_pins[page] != 0)
                {
                    UnsafeUtility.ReleaseGCObject(_pins[page]);
                }

                _pins[page] = 0;
            }
        }

        private void EnsureGroups(int groups)
        {
            if (_groupCounts.IsCreated && _groupCounts.Length >= groups)
            {
                return;
            }

            if (_groupCounts.IsCreated)
            {
                _groupCounts.Dispose();
                _groupStarts.Dispose();
            }

            _groupCounts = new NativeArray<int>(groups * 2, Allocator.Persistent);
            _groupStarts = new NativeArray<int>(groups * 2, Allocator.Persistent);
        }

        private static int Log2(int powerOfTwo)
        {
            int shift = 0;
            while ((1 << shift) < powerOfTwo)
            {
                shift++;
            }

            return shift;
        }
    }
}
