using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;

namespace Populous.AI.Roster
{
    /// <summary>One of the tribe's units as read at the start of an AI turn (<see cref="OwnUnits"/>).</summary>
    public readonly struct OwnUnit
    {
        /// <summary>Creates the record.</summary>
        public OwnUnit(EntityId id, int slot, DefinitionIndex definition, UnitRole role, WorldCoord position, OwnUnitPlace place,
            EntityId inside, bool hasOrders, int carriedWood, bool hutKeeper, bool panicking = false)
        {
            Id = id;
            Slot = slot;
            Definition = definition;
            Role = role;
            Position = position;
            Place = place;
            Inside = inside;
            HasOrders = hasOrders;
            CarriedWood = carriedWood;
            HutKeeper = hutKeeper;
            Panicking = panicking;
        }

        /// <summary>The unit.</summary>
        public EntityId Id { get; }

        /// <summary>Its pool slot (order queues are read by slot).</summary>
        public int Slot { get; }

        /// <summary>Its definition.</summary>
        public DefinitionIndex Definition { get; }

        /// <summary>Its role.</summary>
        public UnitRole Role { get; }

        /// <summary>Where it stands.</summary>
        public WorldCoord Position { get; }

        /// <summary>Outside, resting in a hut, in another building or aboard.</summary>
        public OwnUnitPlace Place { get; }

        /// <summary>The building it is in (None outside).</summary>
        public EntityId Inside { get; }

        /// <summary>True when it has an order queued.</summary>
        public bool HasOrders { get; }

        /// <summary>Wood it carries.</summary>
        public int CarriedWood { get; }

        /// <summary>
        /// True for the brave that keeps its hut growing: the first brave on the roster of an own hut. Builders, training,
        /// posts, wood, waves and worship leave it; defence in danger may take it.
        /// </summary>
        public bool HutKeeper { get; }

        /// <summary>True while it runs about in panic: no task takes it until it is over (<see cref="Operations.TaskUnits.IsPanicking(in UnitData)"/>).</summary>
        public bool Panicking { get; }

        /// <summary>True when an order would reach it: outside or resting in a hut.</summary>
        public bool IsOutOrResting => Place == OwnUnitPlace.Outside || Place == OwnUnitPlace.Resting;

        /// <summary>True when outside with no order, not panicking.</summary>
        public bool IsIdleOutside => Place == OwnUnitPlace.Outside && !HasOrders && !Panicking;
    }
}
