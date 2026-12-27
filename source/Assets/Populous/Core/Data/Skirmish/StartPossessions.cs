using System;
using System.Collections.Generic;
using System.Text;

namespace Populous.Data.Skirmish
{
    /// <summary>
    /// What a tribe starts with in a skirmish (plan F19.6 §9.3, replaces StartTroops): the map's own people and buildings, or a
    /// count of each unit kind and each building kind. The shaman is always placed and never counted. <see cref="Preset"/> only
    /// names where the counts came from (a preset id or <see cref="CustomId"/>).
    /// </summary>
    public sealed class StartPossessions : IEquatable<StartPossessions>
    {
        /// <summary>Most of one unit kind.</summary>
        public const int MaxUnits = 100;

        /// <summary>Most of one building kind.</summary>
        public const int MaxBuildings = 10;

        /// <summary>The preset id of the map's own possessions.</summary>
        public const string MapId = "map";

        /// <summary>The preset id of edited counts.</summary>
        public const string CustomId = "custom";

        /// <summary>The unit kinds, in placement order (StartFormation's kind order).</summary>
        public static readonly IReadOnlyList<string> UnitKinds = new[] { "brave", "warrior", "firewarrior", "preacher", "spy" };

        /// <summary>The building kinds, in this order on the screen.</summary>
        public static readonly IReadOnlyList<string> BuildingKinds =
            new[] { "hut", "tower", "warrior-training", "firewarrior-training", "temple", "spy-training", "boathouse", "balloon-hut" };

        private readonly int[] _units;
        private readonly int[] _buildings;

        private StartPossessions(string preset, bool mapDefault, int[] units, int[] buildings)
        {
            Preset = preset;
            MapDefault = mapDefault;
            _units = units;
            _buildings = buildings;
        }

        /// <summary>The map's own people and buildings.</summary>
        public static StartPossessions Map { get; } = new StartPossessions(MapId, true, new int[5], new int[8]);

        /// <summary>
        /// Counts by kind (<see cref="UnitKinds"/>, <see cref="BuildingKinds"/>); missing kinds are 0.
        /// </summary>
        /// <exception cref="ArgumentException">An unknown kind, or a count out of range.</exception>
        public static StartPossessions Of(string preset, IReadOnlyList<(string Kind, int Count)> units,
            IReadOnlyList<(string Kind, int Count)> buildings)
        {
            if (string.IsNullOrEmpty(preset))
            {
                throw new ArgumentException("possessions need a preset id", nameof(preset));
            }

            if (preset == MapId)
            {
                return Map;
            }

            return new StartPossessions(preset, false, Counts(units, UnitKinds, MaxUnits, nameof(units)),
                Counts(buildings, BuildingKinds, MaxBuildings, nameof(buildings)));
        }

        /// <summary>The preset id, or <see cref="CustomId"/>.</summary>
        public string Preset { get; }

        /// <summary>True for the map's own people and buildings (no counts).</summary>
        public bool MapDefault { get; }

        /// <summary>The count of unit kind <paramref name="kind"/> (0 for an unknown kind).</summary>
        public int Units(string kind) => Count(_units, UnitKinds, kind);

        /// <summary>The count of building kind <paramref name="kind"/> (0 for an unknown kind).</summary>
        public int Buildings(string kind) => Count(_buildings, BuildingKinds, kind);

        /// <summary>The count of unit kind index <paramref name="i"/>.</summary>
        public int UnitAt(int i) => _units[i];

        /// <summary>The count of building kind index <paramref name="i"/>.</summary>
        public int BuildingAt(int i) => _buildings[i];

        /// <summary>Units placed besides the shaman.</summary>
        public int UnitTotal
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _units.Length; i++)
                {
                    n += _units[i];
                }

                return n;
            }
        }

        /// <summary>Buildings placed.</summary>
        public int BuildingTotal
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _buildings.Length; i++)
                {
                    n += _buildings[i];
                }

                return n;
            }
        }

        /// <summary>A copy with unit kind <paramref name="kind"/> at <paramref name="count"/>, named <see cref="CustomId"/>.</summary>
        public StartPossessions WithUnits(string kind, int count) => With(kind, count, true);

        /// <summary>A copy with building kind <paramref name="kind"/> at <paramref name="count"/>, named <see cref="CustomId"/>.</summary>
        public StartPossessions WithBuildings(string kind, int count) => With(kind, count, false);

        /// <inheritdoc/>
        public bool Equals(StartPossessions other)
        {
            if (other == null || MapDefault != other.MapDefault || !string.Equals(Preset, other.Preset, StringComparison.Ordinal))
            {
                return false;
            }

            for (int i = 0; i < _units.Length; i++)
            {
                if (_units[i] != other._units[i])
                {
                    return false;
                }
            }

            for (int i = 0; i < _buildings.Length; i++)
            {
                if (_buildings[i] != other._buildings[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj) => Equals(obj as StartPossessions);

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(Preset);
                for (int i = 0; i < _units.Length; i++)
                {
                    hash = (hash * 31) + _units[i];
                }

                for (int i = 0; i < _buildings.Length; i++)
                {
                    hash = (hash * 31) + _buildings[i];
                }

                return hash;
            }
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            if (MapDefault)
            {
                return MapId;
            }

            var text = new StringBuilder(Preset).Append(':');
            for (int i = 0; i < _units.Length; i++)
            {
                text.Append(' ').Append(UnitKinds[i]).Append('=').Append(_units[i]);
            }

            for (int i = 0; i < _buildings.Length; i++)
            {
                text.Append(' ').Append(BuildingKinds[i]).Append('=').Append(_buildings[i]);
            }

            return text.ToString();
        }

        private StartPossessions With(string kind, int count, bool unit)
        {
            IReadOnlyList<string> kinds = unit ? UnitKinds : BuildingKinds;
            int k = IndexOf(kinds, kind);
            if (k < 0)
            {
                throw new ArgumentException("unknown " + (unit ? "unit" : "building") + " kind \"" + kind + "\"", nameof(kind));
            }

            int max = unit ? MaxUnits : MaxBuildings;
            if (count < 0 || count > max)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, "expected 0-" + max);
            }

            var units = (int[])_units.Clone();
            var buildings = (int[])_buildings.Clone();
            (unit ? units : buildings)[k] = count;
            return new StartPossessions(CustomId, false, units, buildings);
        }

        private static int[] Counts(IReadOnlyList<(string Kind, int Count)> list, IReadOnlyList<string> kinds, int max, string name)
        {
            var counts = new int[kinds.Count];
            for (int i = 0; list != null && i < list.Count; i++)
            {
                int k = IndexOf(kinds, list[i].Kind);
                if (k < 0)
                {
                    throw new ArgumentException("unknown kind \"" + list[i].Kind + "\"", name);
                }

                if (list[i].Count < 0 || list[i].Count > max)
                {
                    throw new ArgumentException(list[i].Kind + ": count " + list[i].Count + " out of 0-" + max, name);
                }

                counts[k] = list[i].Count;
            }

            return counts;
        }

        private static int Count(int[] counts, IReadOnlyList<string> kinds, string kind)
        {
            int k = IndexOf(kinds, kind);
            return k < 0 ? 0 : counts[k];
        }

        private static int IndexOf(IReadOnlyList<string> kinds, string kind)
        {
            for (int i = 0; i < kinds.Count; i++)
            {
                if (string.Equals(kinds[i], kind, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
