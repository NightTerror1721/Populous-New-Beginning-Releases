using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Resources
{
    /// <summary>One consumer that needs wood (plan F8, D16): a plan or building in F9.4, a debug sink in F8.</summary>
    public readonly struct WoodConsumerInfo
    {
        /// <summary>A consumer.</summary>
        public WoodConsumerInfo(EntityId id, int need, int priority, WorldCoord entrance, WorldCoord dropPoint, bool pilesAtDoor = false,
            WorldCoord? handOver = null, bool handOverInside = false)
        {
            PilesAtDoor = pilesAtDoor;
            HandOver = handOver ?? entrance;
            HandOverInside = handOverInside;
            Id = id;
            Need = need;
            Priority = priority;
            Entrance = entrance;
            DropPoint = dropPoint;
        }

        /// <summary>The consumer.</summary>
        public EntityId Id { get; }

        /// <summary>Units it still needs from gatherers (<see cref="IWoodConsumers.NeedOf"/>).</summary>
        public int Need { get; }

        /// <summary>Distance multiplier when a distributor sorts consumers (plans 1, some buildings 3).</summary>
        public int Priority { get; }

        /// <summary>Where carriers walk to.</summary>
        public WorldCoord Entrance { get; }

        /// <summary>Where they hand the wood over (in front of the door).</summary>
        public WorldCoord DropPoint { get; }

        /// <summary>
        /// True when gatherers drop their loads as piles at <see cref="Entrance"/> instead of handing them over: a building
        /// site, whose own fetchers carry the piles in.
        /// </summary>
        public bool PilesAtDoor { get; }

        /// <summary>
        /// Where its own fetchers put the wood in, after the entrance: a plan's centre, inside a building under construction
        /// (its spawn point); the entrance for other consumers.
        /// </summary>
        public WorldCoord HandOver { get; }

        /// <summary>True when <see cref="HandOver"/> is inside the building: the walk there goes straight through its wall.</summary>
        public bool HandOverInside { get; }
    }
}
