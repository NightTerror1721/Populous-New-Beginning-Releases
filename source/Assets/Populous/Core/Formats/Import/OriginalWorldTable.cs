using System;
using System.Collections.Generic;
using Populous.Data.Worlds;
using Populous.Formats.Levels;

namespace Populous.Formats.Import
{
    /// <summary>
    /// The original's 36 landscapes (0-9, A-Z) → our descriptive world ids, e.g. 12 ('C') → "original/&lt;name&gt;" (plan F3,
    /// Q16). The only place that knows the letters: the level importer and the world importer both ask it, so a level and its
    /// world always agree. The names were chosen from the world preview sheet and approved by Krampus; renaming one is editing
    /// <see cref="DefaultNames"/> and re-importing.
    /// </summary>
    public sealed class OriginalWorldTable
    {
        /// <summary>Namespace of the original game's worlds.</summary>
        public const string Namespace = "original";

        // Index = landscape number (0-9, then A-Z).
        private static readonly string[] DefaultNames =
        {
            "prototype",           // 0
            "misty-shores",        // 1
            "lavender-dunes",      // 2
            "amber-haze",          // 3
            "ochre-isles",         // 4
            "sunlit-reefs",        // 5
            "storm-coast",         // 6
            "dusk-meadows",        // 7
            "green-highlands",     // 8
            "grey-archipelago",    // 9
            "granite-sea",         // A
            "autumn-fields",       // B
            "golden-plains",       // C
            "cloudy-isles",        // D
            "savanna",             // E
            "deep-woods",          // F
            "rose-quartz",         // G
            "snow-peaks",          // H
            "violet-void",         // I
            "chalk-hills",         // J
            "alpine-valleys",      // K
            "desert-sands",        // L
            "starry-night",        // M
            "ember-wastes",        // N
            "pale-stone",          // O
            "swirling-skies",      // P
            "thunder-plains",      // Q
            "emerald-gloom",       // R
            "twilight-rock",       // S
            "lava-sea",            // T
            "inferno",             // U
            "classic-day",         // V
            "classic-day-2",       // W
            "classic-dusk",        // X
            "classic-storm",       // Y
            "classic-day-3",       // Z
        };

        private readonly string[] _ids;
        private readonly Dictionary<string, byte> _landscapes;

        /// <summary>A table from one name per landscape (index = landscape number).</summary>
        /// <exception cref="ArgumentException">Not 36 names, or a name makes an invalid or repeated id.</exception>
        public OriginalWorldTable(IReadOnlyList<string> names)
        {
            if (names == null || names.Count != LandscapeCode.Count)
            {
                throw new ArgumentException("one name per landscape (" + LandscapeCode.Count + ")", nameof(names));
            }

            _ids = new string[LandscapeCode.Count];
            _landscapes = new Dictionary<string, byte>(LandscapeCode.Count, StringComparer.Ordinal);
            for (int i = 0; i < _ids.Length; i++)
            {
                string id = WorldIds.Make(Namespace, names[i]);
                if (_landscapes.ContainsKey(id))
                {
                    throw new ArgumentException("world id \"" + id + "\" is used by two landscapes", nameof(names));
                }

                _ids[i] = id;
                _landscapes.Add(id, (byte)i);
            }
        }

        /// <summary>The table of the shipped game.</summary>
        public static OriginalWorldTable CreateDefault() => new OriginalWorldTable(DefaultNames);

        /// <summary>Our world id of landscape <paramref name="landscape"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">36 or more.</exception>
        public string WorldIdOf(byte landscape)
        {
            if (landscape >= LandscapeCode.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(landscape), landscape, "landscapes are 0 … 35");
            }

            return _ids[landscape];
        }

        /// <summary>The landscape whose id is <paramref name="worldId"/>; false for any other id.</summary>
        public bool TryLandscapeOf(string worldId, out byte landscape)
        {
            if (worldId != null && _landscapes.TryGetValue(worldId, out landscape))
            {
                return true;
            }

            landscape = 0;
            return false;
        }
    }
}
