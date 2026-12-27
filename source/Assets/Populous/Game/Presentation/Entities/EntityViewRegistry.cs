using System;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.Presentation.Entities
{
    /// <summary>
    /// One view per live entity (plan F5.7). Per kind, presenters sit in arrays indexed by the entity's slot, with the id
    /// they show (so a stale id is recognised by its generation). <see cref="Bind"/> scans the world once; the frame's
    /// events keep it in step (created → take a view, destroyed → return it, pool grown → grow the arrays);
    /// <see cref="RefreshAll"/> places every view once per frame. Kinds with no pool are not shown. No allocation after
    /// <see cref="Bind"/> while the pools are big enough.
    /// </summary>
    public sealed class EntityViewRegistry : ISimEventListener
    {
        private const string Category = "views";

        private readonly KindViews[] _kinds = new KindViews[EntityId.MaxKind + 1];
        private readonly ILog _log;
        private IWorldView _world;

        public EntityViewRegistry(ILog log)
        {
            _log = log;
        }

        /// <summary>Views showing an entity, every kind.</summary>
        public int ActiveViews
        {
            get
            {
                int total = 0;
                foreach (KindViews kind in _kinds)
                {
                    total += kind?.ActiveCount ?? 0;
                }

                return total;
            }
        }

        /// <summary>Views made by the factories, every kind.</summary>
        public int CreatedViews
        {
            get
            {
                int total = 0;
                foreach (KindViews kind in _kinds)
                {
                    total += kind?.Pool.Created ?? 0;
                }

                return total;
            }
        }

        /// <summary>True while bound to a world.</summary>
        public bool IsBound => _world != null;

        /// <summary>The world the views show, or null while unbound.</summary>
        public IWorldView World => _world;

        /// <summary>Shows entities of <paramref name="kind"/> with views from <paramref name="pool"/> (before <see cref="Bind"/>).</summary>
        public void SetPool(EntityKind kind, IViewPool pool)
        {
            if (_world != null)
            {
                throw new InvalidOperationException("set the pools before binding");
            }

            if (kind != EntityKind.Unit && kind != EntityKind.Building && kind != EntityKind.Scenery && kind != EntityKind.Vehicle)
            {
                throw new ArgumentException("no entities of kind " + kind + " are shown yet", nameof(kind));
            }

            _kinds[(int)kind] = pool == null ? null : new KindViews(kind, pool);
        }

        /// <summary>Views showing entities of one kind.</summary>
        public int ActiveViewsOf(EntityKind kind) => _kinds[(int)kind]?.ActiveCount ?? 0;

        /// <summary>The slots of <paramref name="kind"/>'s active views (a job over them, plan F18.1 P6); valid until a view is added or removed.</summary>
        public ReadOnlySpan<int> ActiveSlots(EntityKind kind)
        {
            KindViews views = (int)kind < _kinds.Length ? _kinds[(int)kind] : null;
            return views != null ? new ReadOnlySpan<int>(views.Active, 0, views.ActiveCount) : ReadOnlySpan<int>.Empty;
        }

        /// <summary>The id shown in each slot of <paramref name="kind"/> (none for a slot without a view); valid until the table grows.</summary>
        public ReadOnlySpan<EntityId> IdsBySlot(EntityKind kind)
        {
            KindViews views = (int)kind < _kinds.Length ? _kinds[(int)kind] : null;
            return views != null ? views.IdBySlot : ReadOnlySpan<EntityId>.Empty;
        }

        /// <summary>
        /// The <paramref name="index"/>-th active view of <paramref name="kind"/>, 0 … <see cref="ActiveViewsOf"/> − 1 (in no
        /// particular order; the picker walks them, plan F6.3).
        /// </summary>
        public IEntityPresenter ActiveView(EntityKind kind, int index)
        {
            KindViews views = (int)kind < _kinds.Length ? _kinds[(int)kind] : null;
            if (views == null || (uint)index >= (uint)views.ActiveCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return views.BySlot[views.Active[index]];
        }

        /// <summary>The view of an entity, or null.</summary>
        public IEntityPresenter ViewOf(EntityId id)
        {
            KindViews kind = id.IsNone ? null : _kinds[(int)id.Kind];
            return kind != null && id.Index < kind.IdBySlot.Length && kind.IdBySlot[id.Index] == id ? kind.BySlot[id.Index] : null;
        }

        /// <summary>
        /// Binds to a world: prewarms each pool to its entity pool's capacity, then shows every live entity. Unbinds first.
        /// </summary>
        public void Bind(IWorldView world)
        {
            Unbind();
            _world = world ?? throw new ArgumentNullException(nameof(world));
            IEntityView entities = world.Entities;
            foreach (KindViews kind in _kinds)
            {
                if (kind == null)
                {
                    continue;
                }

                int capacity = CapacityOf(entities, kind.Kind);
                kind.Grow(capacity);
                kind.Pool.Prewarm(capacity);
                foreach (int slot in SlotsOf(entities, kind.Kind))
                {
                    kind.Show(IdAt(entities, kind.Kind, slot), slot);
                }
            }
        }

        /// <summary>Returns every view to its pool.</summary>
        public void Unbind()
        {
            foreach (KindViews kind in _kinds)
            {
                kind?.HideAll();
            }

            _world = null;
        }

        /// <inheritdoc />
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            if (_world == null)
            {
                return;
            }

            for (int i = 0; i < events.Length; i++)
            {
                SimEventKind type = events[i].Kind;
                if (type == SimEventKinds.EntityCreated)
                {
                    EntityId id = EntityCreatedEvent.ReadId(events[i]);
                    KindViews kind = KindOf(id);
                    if (kind != null)
                    {
                        kind.Grow(id.Index + 1);
                        kind.Show(id, id.Index);
                    }
                }
                else if (type == SimEventKinds.EntityDestroyed)
                {
                    EntityId id = EntityDestroyedEvent.ReadId(events[i]);
                    KindOf(id)?.Hide(id);
                }
                else if (type == SimEventKinds.EntityPoolGrown)
                {
                    EntityKind grown = EntityPoolGrownEvent.ReadKind(events[i]);
                    if ((uint)grown < (uint)_kinds.Length)
                    {
                        _kinds[(int)grown]?.Grow(EntityPoolGrownEvent.ReadCapacity(events[i]));
                    }
                }
            }
        }

        /// <summary>Places every view (once per frame, after the frame's ticks and the camera).</summary>
        public void RefreshAll(float alpha, in CameraFrame camera)
        {
            for (int k = 0; k < _kinds.Length; k++)
            {
                RefreshKind((EntityKind)k, alpha, camera);
            }
        }

        /// <summary>Refreshes the views of one kind only (each owner of a pool refreshes its own kinds).</summary>
        public void RefreshKind(EntityKind entityKind, float alpha, in CameraFrame camera)
        {
            if (_world == null || (int)entityKind >= _kinds.Length)
            {
                return;
            }

            KindViews kind = _kinds[(int)entityKind];
            if (kind == null)
            {
                return;
            }

            for (int i = 0; i < kind.ActiveCount; i++)
            {
                int slot = kind.Active[i];
                CheckAlive(kind.IdBySlot[slot]);
                kind.BySlot[slot].Refresh(_world, slot, alpha, camera);
            }
        }

        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD"), System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void CheckAlive(EntityId id)
        {
            if (!_world.Entities.IsAlive(id) && _log != null && _log.IsEnabled(LogLevel.Error))
            {
                _log.Write(LogLevel.Error, Category, "a view shows " + id + ", which is not alive (a missed event)");
            }
        }

        private KindViews KindOf(EntityId id) => id.IsNone || (int)id.Kind >= _kinds.Length ? null : _kinds[(int)id.Kind];

        private static int CapacityOf(IEntityView entities, EntityKind kind)
        {
            switch (kind)
            {
                case EntityKind.Unit: return entities.Units.Capacity;
                case EntityKind.Building: return entities.Buildings.Capacity;
                case EntityKind.Scenery: return entities.Scenery.Capacity;
                case EntityKind.Vehicle: return entities.Vehicles.Capacity;
                default: return 0;
            }
        }

        private static EntitySlots SlotsOf(IEntityView entities, EntityKind kind)
        {
            switch (kind)
            {
                case EntityKind.Unit: return entities.Units.Slots;
                case EntityKind.Building: return entities.Buildings.Slots;
                case EntityKind.Scenery: return entities.Scenery.Slots;
                case EntityKind.Vehicle: return entities.Vehicles.Slots;
                default: return default;
            }
        }

        private static EntityId IdAt(IEntityView entities, EntityKind kind, int slot)
        {
            switch (kind)
            {
                case EntityKind.Unit: return entities.Units.IdAt(slot);
                case EntityKind.Building: return entities.Buildings.IdAt(slot);
                case EntityKind.Scenery: return entities.Scenery.IdAt(slot);
                case EntityKind.Vehicle: return entities.Vehicles.IdAt(slot);
                default: return EntityId.None;
            }
        }

        // The views of one kind: slot → presenter and id, plus a dense list of the active slots for the refresh loop.
        private sealed class KindViews
        {
            public KindViews(EntityKind kind, IViewPool pool)
            {
                Kind = kind;
                Pool = pool;
            }

            public EntityKind Kind { get; }

            public IViewPool Pool { get; }

            public IEntityPresenter[] BySlot = Array.Empty<IEntityPresenter>();
            public EntityId[] IdBySlot = Array.Empty<EntityId>();
            public int[] Active = Array.Empty<int>();
            public int[] ActiveIndexOfSlot = Array.Empty<int>();
            public int ActiveCount;

            public void Grow(int capacity)
            {
                if (capacity <= BySlot.Length)
                {
                    return;
                }

                int size = Math.Max(capacity, BySlot.Length * 2);
                Array.Resize(ref BySlot, size);
                Array.Resize(ref IdBySlot, size);
                Array.Resize(ref Active, size);
                Array.Resize(ref ActiveIndexOfSlot, size);
            }

            public void Show(EntityId id, int slot)
            {
                if (BySlot[slot] != null)
                {
                    if (IdBySlot[slot] == id)
                    {
                        return;
                    }

                    Hide(IdBySlot[slot]);
                }

                IEntityPresenter presenter = Pool.Take();
                presenter.Show(id);
                BySlot[slot] = presenter;
                IdBySlot[slot] = id;
                ActiveIndexOfSlot[slot] = ActiveCount;
                Active[ActiveCount++] = slot;
            }

            public void Hide(EntityId id)
            {
                int slot = id.Index;
                if (slot >= BySlot.Length || BySlot[slot] == null || IdBySlot[slot] != id)
                {
                    return;
                }

                Pool.Return(BySlot[slot]);
                BySlot[slot] = null;
                IdBySlot[slot] = EntityId.None;
                int at = ActiveIndexOfSlot[slot];
                int last = Active[--ActiveCount];
                Active[at] = last;
                ActiveIndexOfSlot[last] = at;
            }

            public void HideAll()
            {
                for (int i = ActiveCount - 1; i >= 0; i--)
                {
                    int slot = Active[i];
                    Pool.Return(BySlot[slot]);
                    BySlot[slot] = null;
                    IdBySlot[slot] = EntityId.None;
                }

                ActiveCount = 0;
            }
        }
    }
}
