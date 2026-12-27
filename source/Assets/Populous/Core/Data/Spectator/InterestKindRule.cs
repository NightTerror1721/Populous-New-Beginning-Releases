using System;

namespace Populous.Data.Spectator
{
    /// <summary>
    /// How much one event of a kind is worth to the spectator director (<c>director.json</c> <c>kinds[]</c>): its group,
    /// its points and whether it cuts to itself at once.
    /// </summary>
    public sealed class InterestKindRule
    {
        /// <summary>Kind <paramref name="id"/> of group index <paramref name="group"/>, worth <paramref name="weight"/> points.</summary>
        public InterestKindRule(string id, int group, int weight, bool forced, InterestFeed feed = InterestFeed.New, int zoom = 0)
        {
            if (zoom < -100 || zoom > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(zoom), zoom, "expected -100 … 100");
            }

            Zoom = zoom;
            Id = id ?? throw new ArgumentNullException(nameof(id));
            if (group < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(group));
            }

            if (weight < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(weight));
            }

            Group = group;
            Weight = weight;
            Forced = forced;
            if ((uint)feed > (uint)InterestFeed.Never)
            {
                throw new ArgumentOutOfRangeException(nameof(feed));
            }

            Feed = feed;
        }

        /// <summary>Kind id (the code's names, <c>InterestKinds</c>; a mod can only retune known kinds).</summary>
        public string Id { get; }

        /// <summary>Index into the catalog's groups.</summary>
        public int Group { get; }

        /// <summary>Points of one event (0: ignored).</summary>
        public int Weight { get; }

        /// <summary>The camera goes there at once, whatever it shows (endings).</summary>
        public bool Forced { get; }

        /// <summary>When an event of this kind writes a line in the spectator's event feed.</summary>
        public InterestFeed Feed { get; }

        /// <summary>The camera's zoom on a shot of this kind, −100 (farthest) … 100 (nearest), 0 = neutral.</summary>
        public int Zoom { get; }
    }
}
