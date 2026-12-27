using System;
using Populous.Core.Identity;
using Populous.Presentation.Entities;
using Populous.Presentation.Fog;
using Populous.Simulation;
using Populous.Simulation.Visibility;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The buildings and scenery the viewer remembers that are gone since (plan F13.12 PR C): one <see cref="ModelView"/> per
    /// record whose entity no longer lives, drawn from the memory until its cell is seen again. A remembered thing that still
    /// lives is drawn by its own view, from the memory too. Not in the registry, so they are never picked.
    /// </summary>
    public sealed class RememberedModels
    {
        private readonly Kind _buildings;
        private readonly Kind _scenery;

        /// <summary>Views made by the pools given (their own, not the registry's).</summary>
        public RememberedModels(ViewPool<ModelView> buildings, ViewPool<ModelView> scenery)
        {
            _buildings = new Kind(buildings);
            _scenery = new Kind(scenery);
        }

        /// <summary>Things drawn from memory alone now.</summary>
        public int Count => _buildings.Count + _scenery.Count;

        /// <summary>Places them for this frame.</summary>
        public void Refresh(IWorldView world, ViewerSight sight, float alpha, in CameraFrame camera)
        {
            bool active = world != null && sight != null && sight.Active;
            _buildings.Refresh(world, active ? sight.Buildings : null, alpha, in camera);
            _scenery.Refresh(world, active ? sight.Scenery : null, alpha, in camera);
        }

        /// <summary>Hides every one (another match).</summary>
        public void Clear()
        {
            _buildings.Clear();
            _scenery.Clear();
        }

        private sealed class Kind
        {
            private readonly ViewPool<ModelView> _pool;
            private ModelView[] _views = Array.Empty<ModelView>(); // per record slot
            private int _used;

            public Kind(ViewPool<ModelView> pool)
            {
                _pool = pool ?? throw new ArgumentNullException(nameof(pool));
            }

            public int Count { get; private set; }

            public void Refresh<T>(IWorldView world, MemoryRecords<T> records, float alpha, in CameraFrame camera)
                where T : struct
            {
                if (records == null)
                {
                    Clear();
                    return;
                }

                if (records.HighWater > _views.Length)
                {
                    Array.Resize(ref _views, Mathf.Max(records.HighWater, Mathf.Max(64, _views.Length * 2)));
                }

                int end = Mathf.Max(records.HighWater, _used);
                _used = records.HighWater;
                for (int slot = 0; slot < end; slot++)
                {
                    EntityId id = slot < records.HighWater ? records.IdAt(slot) : EntityId.None;
                    bool ghost = !id.IsNone && !world.Entities.IsAlive(id);
                    ModelView view = _views[slot];
                    if (view != null && (!ghost || view.Id != id))
                    {
                        Drop(slot);
                        view = null;
                    }

                    if (!ghost)
                    {
                        continue;
                    }

                    if (view == null)
                    {
                        view = _pool.Take();
                        view.ShowRemembered(id);
                        _views[slot] = view;
                        Count++;
                    }

                    view.Refresh(world, slot, alpha, in camera);
                }
            }

            public void Clear()
            {
                for (int slot = 0; slot < _used; slot++)
                {
                    if (_views[slot] != null)
                    {
                        Drop(slot);
                    }
                }

                _used = 0;
            }

            private void Drop(int slot)
            {
                _pool.Return(_views[slot]);
                _views[slot] = null;
                Count--;
            }
        }
    }
}
