using System;
using System.Collections.Generic;

namespace Populous.Data.Spectator
{
    /// <summary>
    /// The spectator director's data (<c>Content/Spectator/director.json</c>, plan F19.7): tuning, groups, the worth of each
    /// interest kind, of each spell cast and the factor of each building. Data, so watching can be retuned (or modded)
    /// without code.
    /// </summary>
    public sealed class SpectatorCatalog
    {
        private readonly Dictionary<string, int> _kindIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _spells = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _buildings = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>A catalog of its parts (kind groups index <paramref name="groups"/>).</summary>
        /// <exception cref="ArgumentException">A kind names a group that does not exist, or an id appears twice.</exception>
        public SpectatorCatalog(DirectorTuning tuning, IReadOnlyList<InterestGroup> groups, IReadOnlyList<InterestKindRule> kinds,
            IReadOnlyList<InterestWeight> spells, IReadOnlyList<InterestWeight> buildings, SpectatorCameraStyle camera = null)
        {
            Camera = camera ?? SpectatorCameraStyle.Default;
            Tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            Groups = groups ?? throw new ArgumentNullException(nameof(groups));
            Kinds = kinds ?? throw new ArgumentNullException(nameof(kinds));
            Spells = spells ?? throw new ArgumentNullException(nameof(spells));
            Buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
            for (int i = 0; i < kinds.Count; i++)
            {
                if (kinds[i].Group >= groups.Count)
                {
                    throw new ArgumentException("kind \"" + kinds[i].Id + "\" names group " + kinds[i].Group + " of " + groups.Count, nameof(kinds));
                }

                if (!_kindIndex.TryAdd(kinds[i].Id, i))
                {
                    throw new ArgumentException("duplicate kind \"" + kinds[i].Id + "\"", nameof(kinds));
                }
            }

            Fill(_spells, spells, nameof(spells));
            Fill(_buildings, buildings, nameof(buildings));
        }

        /// <summary>An empty catalog with default tuning (nothing is interesting: the director only tours).</summary>
        public static SpectatorCatalog Empty { get; } = new SpectatorCatalog(DirectorTuning.Default, Array.Empty<InterestGroup>(),
            Array.Empty<InterestKindRule>(), Array.Empty<InterestWeight>(), Array.Empty<InterestWeight>());

        /// <summary>The director's numbers.</summary>
        public DirectorTuning Tuning { get; }

        /// <summary>How the camera moves (turn, near glides, tour zoom and village passes).</summary>
        public SpectatorCameraStyle Camera { get; }

        /// <summary>Groups.</summary>
        public IReadOnlyList<InterestGroup> Groups { get; }

        /// <summary>Kinds.</summary>
        public IReadOnlyList<InterestKindRule> Kinds { get; }

        /// <summary>Points of a cast per spell id (spells not listed use the <c>spell</c> kind's weight).</summary>
        public IReadOnlyList<InterestWeight> Spells { get; }

        /// <summary>Factor (‰) per building id on building events (buildings not listed: 1000).</summary>
        public IReadOnlyList<InterestWeight> Buildings { get; }

        /// <summary>The index of kind <paramref name="id"/>, −1 if absent.</summary>
        public int IndexOf(string id) => id != null && _kindIndex.TryGetValue(id, out int index) ? index : -1;

        /// <summary>The points of casting spell <paramref name="id"/>, or <paramref name="fallback"/> when not listed.</summary>
        public int SpellWeight(string id, int fallback) => id != null && _spells.TryGetValue(id, out int value) ? value : fallback;

        /// <summary>The factor (‰) of building <paramref name="id"/>, 1000 when not listed.</summary>
        public int BuildingFactor(string id) => id != null && _buildings.TryGetValue(id, out int value) ? value : 1000;

        private static void Fill(Dictionary<string, int> map, IReadOnlyList<InterestWeight> list, string name)
        {
            foreach (InterestWeight entry in list)
            {
                if (!map.TryAdd(entry.Id, entry.Value))
                {
                    throw new ArgumentException("duplicate id \"" + entry.Id + "\"", name);
                }
            }
        }
    }
}
