using UnityEngine;

namespace Populous.Presentation.Worlds
{
    /// <summary>
    /// The world catalog for scenes that hold no reference to it (the menus' map preview, plan F19.5.5): a Resources asset
    /// at <see cref="ResourcePath"/> pointing at the catalog. Loaded on first use only.
    /// </summary>
    [CreateAssetMenu(menuName = "Populous/World catalog link", fileName = "WorldCatalogLink")]
    public sealed class WorldCatalogLink : ScriptableObject
    {
        /// <summary>Resources path of the link.</summary>
        public const string ResourcePath = "Worlds/WorldCatalogLink";

        [SerializeField, Tooltip("The catalog of the shipped worlds.")]
        private WorldCatalog _catalog;

        /// <summary>The catalog (null when unset).</summary>
        public WorldCatalog Catalog
        {
            get => _catalog;
            set => _catalog = value;
        }

        /// <summary>The catalog through the Resources link, or null when there is none.</summary>
        public static WorldCatalog Load()
        {
            WorldCatalogLink link = Resources.Load<WorldCatalogLink>(ResourcePath);
            return link != null ? link.Catalog : null;
        }
    }
}
