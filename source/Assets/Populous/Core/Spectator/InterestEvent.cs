using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Spectator
{
    /// <summary>
    /// One thing worth watching (plan F19.7 §3.2): its kind (index into the catalog's kinds), where, who, the subject and
    /// its points (and a detail: the spell or building). A value (no references), made by <see cref="SpectatorFeed"/> and summed into hotspots.
    /// </summary>
    public readonly struct InterestEvent
    {
        /// <summary>An event of kind index <paramref name="kind"/> at <paramref name="at"/> worth <paramref name="points"/>.</summary>
        public InterestEvent(int kind, WorldCoord at, int points, TribeId tribe, TribeId other, EntityId subject, int detail = NoDetail)
        {
            Kind = kind;
            At = at;
            Points = points;
            Tribe = tribe;
            Other = other;
            Subject = subject;
            Detail = detail;
        }

        /// <summary><see cref="Detail"/> when the kind has none.</summary>
        public const int NoDetail = -1;

        /// <summary>Index into <c>SpectatorCatalog.Kinds</c>.</summary>
        public int Kind { get; }

        /// <summary>Where it happened.</summary>
        public WorldCoord At { get; }

        /// <summary>Its interest points (the kind's weight, scaled by spell or building).</summary>
        public int Points { get; }

        /// <summary>The tribe it is about (the attacker, the caster, the loser).</summary>
        public TribeId Tribe { get; }

        /// <summary>The other tribe involved, Neutral if none.</summary>
        public TribeId Other { get; }

        /// <summary>The entity to look at or follow, none if none.</summary>
        public EntityId Subject { get; }

        /// <summary>
        /// What it was, for the event feed's text: the spell's index (kind <c>spell</c>) or the building's definition index
        /// (the building kinds); <see cref="NoDetail"/> otherwise.
        /// </summary>
        public int Detail { get; }
    }
}
