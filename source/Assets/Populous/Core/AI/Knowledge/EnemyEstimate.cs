using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// What a tribe knows of one enemy tribe (plan F15.3, design module <c>perception</c>, part EnemyModel): sizes, base
    /// centre, shaman, and how fresh it is. Army clusters come with the influence maps (F15.4).
    /// </summary>
    public readonly struct EnemyEstimate
    {
        /// <summary>An estimate.</summary>
        public EnemyEstimate(TribeId tribe, int people, int military, int buildings, bool hasBase, WorldCoord baseCentre, EntityId shaman,
            WorldCoord shamanPosition, long shamanSeenTick, int confidence)
        {
            Tribe = tribe;
            People = people;
            Military = military;
            Buildings = buildings;
            HasBase = hasBase;
            BaseCentre = baseCentre;
            Shaman = shaman;
            ShamanPosition = shamanPosition;
            ShamanSeenTick = shamanSeenTick;
            Confidence = confidence;
        }

        /// <summary>The enemy.</summary>
        public TribeId Tribe { get; }

        /// <summary>Known people.</summary>
        public int People { get; }

        /// <summary>Known people whose <c>ai</c> roles include Military.</summary>
        public int Military { get; }

        /// <summary>Known buildings (finished or not).</summary>
        public int Buildings { get; }

        /// <summary>Whether a base centre is known.</summary>
        public bool HasBase { get; }

        /// <summary>Mean position of its known buildings.</summary>
        public WorldCoord BaseCentre { get; }

        /// <summary>Its shaman when known (none otherwise).</summary>
        public EntityId Shaman { get; }

        /// <summary>Where its shaman was.</summary>
        public WorldCoord ShamanPosition { get; }

        /// <summary>When its shaman was seen there.</summary>
        public long ShamanSeenTick { get; }

        /// <summary>0-100: 100 = seen now; drops with the age of what is known (the strategist discounts old information).</summary>
        public int Confidence { get; }
    }
}
