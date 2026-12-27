using System;
using System.Collections.Generic;

namespace Populous.Data.Generation
{
    /// <summary>
    /// The map types and world groups of <c>Content/Generation/map-types.json</c> (plan F19.6 §3.5, §3.8). Types keep
    /// their file order (the order of the menu); worlds of every group, without repeats, make up <see cref="AllWorlds"/>.
    /// </summary>
    public sealed class MapTypeCatalog
    {
        private readonly MapTypeDefinition[] _types;
        private readonly WorldGroup[] _groups;
        private readonly string[] _allWorlds;

        /// <summary>A catalog of <paramref name="types"/> and <paramref name="worldGroups"/>.</summary>
        /// <exception cref="ArgumentException">Duplicate ids, a type of an unknown group or algorithm, or no types.</exception>
        /// <param name="types">The map types.</param>
        /// <param name="worldGroups">The world groups.</param>
        /// <param name="headAuto">The Auto stone-head rules (null = <see cref="HeadAutoRules.Default"/>).</param>
        public MapTypeCatalog(IReadOnlyList<MapTypeDefinition> types, IReadOnlyList<WorldGroup> worldGroups, HeadAutoRules headAuto = null)
        {
            HeadAuto = headAuto ?? HeadAutoRules.Default;
            if (types == null || types.Count == 0)
            {
                throw new ArgumentException("a catalog needs map types", nameof(types));
            }

            if (worldGroups == null || worldGroups.Count == 0)
            {
                throw new ArgumentException("a catalog needs world groups", nameof(worldGroups));
            }

            _groups = new WorldGroup[worldGroups.Count];
            var all = new List<string>();
            var seenWorld = new HashSet<string>(StringComparer.Ordinal);
            var seenGroup = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < worldGroups.Count; i++)
            {
                WorldGroup group = worldGroups[i] ?? throw new ArgumentException("null world group", nameof(worldGroups));
                if (!seenGroup.Add(group.Id))
                {
                    throw new ArgumentException("duplicate world group \"" + group.Id + "\"", nameof(worldGroups));
                }

                _groups[i] = group;
                for (int w = 0; w < group.Worlds.Count; w++)
                {
                    if (seenWorld.Add(group.Worlds[w]))
                    {
                        all.Add(group.Worlds[w]);
                    }
                }
            }

            _allWorlds = all.ToArray();
            _types = new MapTypeDefinition[types.Count];
            var seenType = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < types.Count; i++)
            {
                MapTypeDefinition type = types[i] ?? throw new ArgumentException("null map type", nameof(types));
                if (!seenType.Add(type.Id))
                {
                    throw new ArgumentException("duplicate map type \"" + type.Id + "\"", nameof(types));
                }

                if (!seenGroup.Contains(type.WorldGroup))
                {
                    throw new ArgumentException("map type \"" + type.Id + "\": unknown world group \"" + type.WorldGroup + "\"", nameof(types));
                }

                if (!MapTypeAlgorithms.IsKnown(type.Algorithm))
                {
                    throw new ArgumentException("map type \"" + type.Id + "\": unknown algorithm \"" + type.Algorithm + "\"", nameof(types));
                }

                _types[i] = type;
            }
        }

        /// <summary>The map types in file order.</summary>
        public IReadOnlyList<MapTypeDefinition> Types => _types;

        /// <summary>The world groups in file order.</summary>
        public IReadOnlyList<WorldGroup> WorldGroups => _groups;

        /// <summary>Every world of every group, once, in file order.</summary>
        public IReadOnlyList<string> AllWorlds => _allWorlds;

        /// <summary>The Auto stone-head rules (plan F19.6 §9.2).</summary>
        public HeadAutoRules HeadAuto { get; }

        /// <summary>The type <paramref name="id"/>, or null.</summary>
        public MapTypeDefinition Find(string id)
        {
            for (int i = 0; i < _types.Length; i++)
            {
                if (string.Equals(_types[i].Id, id, StringComparison.Ordinal))
                {
                    return _types[i];
                }
            }

            return null;
        }

        /// <summary>The type <paramref name="id"/>.</summary>
        /// <exception cref="KeyNotFoundException">No such type.</exception>
        public MapTypeDefinition Get(string id) =>
            Find(id) ?? throw new KeyNotFoundException("no map type \"" + id + "\"");

        /// <summary>The world group <paramref name="id"/>, or null.</summary>
        public WorldGroup FindGroup(string id)
        {
            for (int i = 0; i < _groups.Length; i++)
            {
                if (string.Equals(_groups[i].Id, id, StringComparison.Ordinal))
                {
                    return _groups[i];
                }
            }

            return null;
        }
    }
}
