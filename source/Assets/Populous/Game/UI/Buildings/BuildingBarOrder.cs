using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.UI.Buildings
{
    /// <summary>
    /// The buildings of the panel's buttons and each button's state for a tribe. The default order is the original's (4 drum
    /// tower, 7 warrior, 5 temple, 6 spy, 8 firewarrior, 13 boathouse, 15 balloon hut, 17 guard post); since 2026-12-14
    /// (Krampus) every other placeable building (a mod's) follows, in definition order. A level-only building and a building
    /// another one upgrades to (hut-2, hut-3: they go with the hut) never get a button.
    /// </summary>
    public static class BuildingBarOrder
    {
        /// <summary>Id of the guard post's button (an order, not a building definition).</summary>
        public const string GuardPost = "guard-post";

        /// <summary>The item a guard post press carries (buildings carry their definition index).</summary>
        public const int GuardPostItem = -2;

        /// <summary>The original's nine buttons, in its order.</summary>
        public static readonly string[] Ids =
        {
            "hut", "tower", "warrior-training", "temple", "spy-training", "firewarrior-training", "boathouse", "balloon-hut", GuardPost,
        };

        /// <summary>The ids of every button for <paramref name="buildings"/>: <see cref="Ids"/> (those defined, and the guard post), then the rest.</summary>
        public static List<string> Candidates(IReadOnlyList<BuildingDefinition> buildings)
        {
            var result = new List<string>();
            var upgrades = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; buildings != null && i < buildings.Count; i++)
            {
                if (buildings[i].UpgradeTo != null)
                {
                    upgrades.Add(buildings[i].UpgradeTo);
                }
            }

            foreach (string id in Ids)
            {
                if (id == GuardPost || IndexOf(buildings, id) >= 0)
                {
                    result.Add(id);
                }
            }

            for (int i = 0; buildings != null && i < buildings.Count; i++)
            {
                BuildingDefinition b = buildings[i];
                if (!b.Has(BuildingRoles.LevelOnly) && !upgrades.Contains(b.Id) && !result.Contains(b.Id))
                {
                    result.Add(b.Id);
                }
            }

            return result;
        }

        /// <summary>
        /// The state of the button for <paramref name="id"/> for <paramref name="tribe"/>: the guard post is always available (an
        /// order to the selection); a building the tribe may place is available, one a trigger can give is "?", else none.
        /// </summary>
        public static BuildingButtonState StateOf(IWorldView world, TribeId tribe, string id)
        {
            if (world == null || id == null)
            {
                return BuildingButtonState.None;
            }

            if (string.Equals(id, GuardPost, StringComparison.Ordinal))
            {
                return BuildingButtonState.Available;
            }

            if (!world.Definitions.TryFindBuilding(id, out DefinitionIndex building))
            {
                return BuildingButtonState.None;
            }

            if (!tribe.IsNeutral && !world.Definitions.Building(building).Has(BuildingRoles.LevelOnly)
                && world.Tribes.IsAvailable(tribe, building))
            {
                return BuildingButtonState.Available;
            }

            return world.Tribes.IsDiscoverable(building) ? BuildingButtonState.Discoverable : BuildingButtonState.None;
        }

        /// <summary>The press item of <paramref name="id"/>: its definition index, <see cref="GuardPostItem"/>, or −1.</summary>
        public static int ItemOf(IWorldView world, string id)
        {
            if (string.Equals(id, GuardPost, StringComparison.Ordinal))
            {
                return GuardPostItem;
            }

            return world != null && world.Definitions.TryFindBuilding(id, out DefinitionIndex building) ? building.Value : -1;
        }

        private static int IndexOf(IReadOnlyList<BuildingDefinition> buildings, string id)
        {
            for (int i = 0; buildings != null && i < buildings.Count; i++)
            {
                if (string.Equals(buildings[i].Id, id, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
