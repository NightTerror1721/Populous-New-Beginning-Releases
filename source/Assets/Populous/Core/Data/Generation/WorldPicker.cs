using System;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Stage 13 (plan F19.6 §3.8): the world (look only). Auto = seeded pick in the type's world group, Any = seeded pick
    /// among every world of the catalog, Fixed = the given id. Stream "world".
    /// </summary>
    public static class WorldPicker
    {
        /// <summary>The world id for <paramref name="choice"/>.</summary>
        public static string Resolve(WorldChoice choice, string worldGroup, MapTypeCatalog catalog, StageRandom random)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            switch (choice.Kind)
            {
                case WorldChoiceKind.Fixed:
                    return choice.WorldId;
                case WorldChoiceKind.Any:
                    return catalog.AllWorlds[random.NextInt(catalog.AllWorlds.Count)];
                default:
                {
                    WorldGroup group = catalog.FindGroup(worldGroup);
                    return group == null || group.Worlds.Count == 0
                        ? catalog.AllWorlds[random.NextInt(catalog.AllWorlds.Count)]
                        : group.Worlds[random.NextInt(group.Worlds.Count)];
                }
            }
        }
    }
}
