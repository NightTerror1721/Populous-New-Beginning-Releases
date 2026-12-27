using System;
using System.Collections.Generic;
using Populous.Data.Worlds;
using UnityEngine;

namespace Populous.Presentation.Worlds
{
    /// <summary>
    /// Every world the game knows (plan F3.4). A level's world id is resolved here; adding a world is creating its
    /// <see cref="WorldAsset"/> and listing it, with no code change. The id → asset map is built on first lookup.
    /// </summary>
    [CreateAssetMenu(menuName = "Populous/World catalog", fileName = "WorldCatalog")]
    public sealed class WorldCatalog : ScriptableObject
    {
        [SerializeField]
        private WorldAsset[] _worlds = Array.Empty<WorldAsset>();

        [NonSerialized]
        private Dictionary<string, WorldAsset> _byId;

        /// <summary>The listed worlds, in order (entries may be null in a broken catalog; see <see cref="Validate"/>).</summary>
        public IReadOnlyList<WorldAsset> Worlds => _worlds ?? Array.Empty<WorldAsset>();

        /// <summary>The world with id <paramref name="id"/>. With repeated ids, the first listed wins.</summary>
        public bool TryGet(string id, out WorldAsset world)
        {
            if (id == null)
            {
                world = null;
                return false;
            }

            if (_byId == null)
            {
                _byId = BuildMap();
            }

            return _byId.TryGetValue(id, out world);
        }

        /// <summary>Adds problems to <paramref name="problems"/>: missing entries, invalid ids, repeated ids, missing graphics.</summary>
        public void Validate(List<string> problems)
        {
            if (problems == null)
            {
                throw new ArgumentNullException(nameof(problems));
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            IReadOnlyList<WorldAsset> worlds = Worlds;
            for (int i = 0; i < worlds.Count; i++)
            {
                WorldAsset world = worlds[i];
                if (world == null)
                {
                    problems.Add("entry " + i + " is empty");
                    continue;
                }

                if (!WorldIds.IsValid(world.Id))
                {
                    problems.Add("entry " + i + " (" + world.name + ") has the invalid id \"" + world.Id + "\"");
                }
                else if (!seen.Add(world.Id))
                {
                    problems.Add("entry " + i + " repeats the id \"" + world.Id + "\"");
                }

                if (world.Palette == null || world.Sky == null || world.HeightColours == null || world.SlopeColours == null
                    || world.Noise == null || world.WaterNoise == null)
                {
                    problems.Add("world \"" + world.Id + "\" is missing graphics");
                }
            }
        }

        /// <summary>Replaces the list (importer and tests); forgets the lookup map.</summary>
        internal void SetWorlds(WorldAsset[] worlds)
        {
            _worlds = worlds ?? Array.Empty<WorldAsset>();
            _byId = null;
        }

        private void OnValidate() => _byId = null;

        private Dictionary<string, WorldAsset> BuildMap()
        {
            var map = new Dictionary<string, WorldAsset>(StringComparer.Ordinal);
            IReadOnlyList<WorldAsset> worlds = Worlds;
            for (int i = 0; i < worlds.Count; i++)
            {
                WorldAsset world = worlds[i];
                if (world != null && !string.IsNullOrEmpty(world.Id) && !map.ContainsKey(world.Id))
                {
                    map.Add(world.Id, world);
                }
            }

            return map;
        }
    }
}
