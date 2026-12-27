using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Levels;

namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// What a benchmark match holds (plan F18.1 P0): map size, people, tribes, huts and the seed of its terrain and
    /// layout. The same spec always builds the same level (<see cref="StressScenario"/>).
    /// </summary>
    public sealed class StressSpec
    {
        /// <summary>Fewest tribes (one per side).</summary>
        public const int MinTribes = 2;

        /// <summary>Huts per tribe when the spec leaves it to the people: one per this many people.</summary>
        public const int PeoplePerHut = 25;

        /// <summary>Most huts per tribe when the spec leaves it to the people.</summary>
        public const int MaxAutoHuts = 60;

        /// <summary>
        /// A spec of <paramref name="units"/> people (shamans included) on a <paramref name="size"/> map, split between
        /// <paramref name="tribes"/> tribes; <paramref name="hutsPerTribe"/> −1 = one hut per <see cref="PeoplePerHut"/>
        /// people (1 … <see cref="MaxAutoHuts"/>).
        /// </summary>
        public StressSpec(MapSize size, int units, int tribes = TribeId.MaxTribes, int hutsPerTribe = -1, ulong seed = 1)
        {
            int side = (int)size;
            if (!MapMetrics.IsSupported(side))
            {
                throw new ArgumentOutOfRangeException(nameof(size), size, "a supported map size");
            }

            if (tribes < MinTribes || tribes > TribeId.MaxTribes)
            {
                throw new ArgumentOutOfRangeException(nameof(tribes), tribes, "2 … " + TribeId.MaxTribes + " tribes");
            }

            if (units < tribes)
            {
                throw new ArgumentOutOfRangeException(nameof(units), units, "at least one person per tribe");
            }

            if (hutsPerTribe < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(hutsPerTribe), hutsPerTribe, "−1 (automatic) or more");
            }

            Size = size;
            Units = units;
            Tribes = tribes;
            HutsPerTribe = hutsPerTribe >= 0 ? hutsPerTribe : Math.Max(1, Math.Min(MaxAutoHuts, units / tribes / PeoplePerHut));
            Seed = seed;
        }

        /// <summary>Map size.</summary>
        public MapSize Size { get; }

        /// <summary>People in all, shamans included.</summary>
        public int Units { get; }

        /// <summary>Tribes in play (tribe ids 1 … this, at least <see cref="MinTribes"/>), split into two allied sides.</summary>
        public int Tribes { get; }

        /// <summary>Huts each tribe starts with.</summary>
        public int HutsPerTribe { get; }

        /// <summary>Seed of the terrain and the layout.</summary>
        public ulong Seed { get; }

        /// <summary>The level's rules (none; the fog of war's to measure it, plan F13.12).</summary>
        public LevelRules Rules { get; set; }

        /// <summary>People of tribe number <paramref name="index"/> (0-based): an even share, the remainder to the first tribes.</summary>
        public int UnitsOf(int index) => (Units / Tribes) + (index < Units % Tribes ? 1 : 0);
    }
}
