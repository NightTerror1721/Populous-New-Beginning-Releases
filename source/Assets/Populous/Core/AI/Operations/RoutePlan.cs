using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>The way a wave reaches a target, from <see cref="RoutePlanner"/> (plan F15.9b).</summary>
    public readonly struct RoutePlan
    {
        /// <summary>A plan.</summary>
        public RoutePlan(AttackMode mode, long cost, long weighted, int link, int spell, int crosses = 0)
        {
            Crosses = crosses;
            Mode = mode;
            Cost = cost;
            Weighted = weighted;
            Link = link;
            Spell = spell;
            IsExtra = false;
            ByCoast = false;
            Quay = default;
            Landing = default;
        }

        /// <summary>A Boat plan along the coast of the target's own land: aboard at <paramref name="quay"/>, ashore at <paramref name="landing"/>.</summary>
        public RoutePlan(WorldCoord quay, WorldCoord landing, long cost, long weighted)
            : this(AttackMode.Boat, cost, weighted, -1, -1)
        {
            Quay = quay;
            Landing = landing;
            ByCoast = true;
        }

        private RoutePlan(in RoutePlan plan)
        {
            this = plan;
            IsExtra = true;
        }

        /// <summary>How.</summary>
        public AttackMode Mode { get; }

        /// <summary>Cost in ticks: travel, preparation and mana over income.</summary>
        public long Cost { get; }

        /// <summary><see cref="Cost"/> × 50 / the mode's weight (the lowest wins).</summary>
        public long Weighted { get; }

        /// <summary>The MapFacts link a Bridge route casts over, or the landing coast point of a Boat route (−1 otherwise).</summary>
        public int Link { get; }

        /// <summary>The spell a Bridge or Pass route casts (−1 otherwise).</summary>
        public int Spell { get; }

        /// <summary>
        /// The third tribes whose reach the route passes through (bit <c>TribeId.Index</c>), with <c>routePlanning</c> 3; their
        /// transit cost is in <see cref="Cost"/>.
        /// </summary>
        public int Crosses { get; }

        /// <summary>The wave goes on top of those that take the best way: the next of these does not wait for it (<see cref="AsExtra"/>).</summary>
        public bool IsExtra { get; }

        /// <summary>A Boat plan with its own <see cref="Quay"/> and <see cref="Landing"/> instead of coast points of the map facts.</summary>
        public bool ByCoast { get; }

        /// <summary>The shore the wave boards at (<see cref="ByCoast"/>).</summary>
        public WorldCoord Quay { get; }

        /// <summary>The shore it gets off at (<see cref="ByCoast"/>).</summary>
        public WorldCoord Landing { get; }

        /// <summary>The same way for a wave on top of the others.</summary>
        public RoutePlan AsExtra() => new RoutePlan(this);
    }
}
