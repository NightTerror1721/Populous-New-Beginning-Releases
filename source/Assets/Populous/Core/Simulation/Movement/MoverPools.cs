using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Movement
{
    /// <summary>Every pool of movers, units first then vehicles (plan F7.7): the movement systems visit them in this order.</summary>
    public sealed class MoverPools : IMoverPoolsView
    {
        private readonly IMoverPool[] _pools;

        /// <summary>The movers of <paramref name="entities"/>; <paramref name="stops"/> says who keeps walking at the end of a walk.</summary>
        public MoverPools(EntityRegistry entities, IStopPolicy stops)
        {
            if (entities == null)
            {
                throw new ArgumentNullException(nameof(entities));
            }

            if (stops == null)
            {
                throw new ArgumentNullException(nameof(stops));
            }

            _pools = new IMoverPool[] { new UnitMovers(entities, stops), new VehicleMovers(entities) };
            Entities = entities;
        }

        /// <summary>The registry the pools belong to.</summary>
        public EntityRegistry Entities { get; }

        /// <summary>Number of pools.</summary>
        public int Count => _pools.Length;

        /// <summary>Pool by order (0 units, 1 vehicles).</summary>
        public IMoverPool this[int index] => _pools[index];

        /// <summary>The pool and slot of a live mover (a unit inside a building is none).</summary>
        public bool TryGet(EntityId id, out IMoverPool pool, out int slot)
        {
            slot = id.Index;
            switch (id.Kind)
            {
                case EntityKind.Unit:
                    pool = _pools[0];
                    return Entities.Units.IsAlive(id) && Entities.Units.Get(id).Inside.IsNone; // occupants do not move (F9.9, D13)
                case EntityKind.Vehicle:
                    pool = _pools[1];
                    return Entities.Vehicles.IsAlive(id);
                default:
                    pool = null;
                    return false;
            }
        }

        /// <inheritdoc />
        IMoverPoolView IMoverPoolsView.this[int index] => _pools[index];

        /// <inheritdoc />
        bool IMoverPoolsView.TryGet(EntityId id, out IMoverPoolView pool, out int slot)
        {
            bool found = TryGet(id, out IMoverPool mover, out slot);
            pool = mover;
            return found;
        }
    }
}
