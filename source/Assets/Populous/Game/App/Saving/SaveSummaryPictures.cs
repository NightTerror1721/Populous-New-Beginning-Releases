using System;
using Populous.App.Original;
using Populous.Data.Saving;
using Populous.Presentation.Preview;
using Populous.Presentation.Terrain;
using Populous.Presentation.Worlds;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.App.Saving
{
    /// <summary>
    /// The pictures of a save's header (plan F17.3 L1, L2): the minimap of the land as it is now (<see cref="MapPreviewRenderer"/>,
    /// the world's own colours, PNG) with its screenshot size (the shot itself: <see cref="SaveScreenshot"/>). Taken on the main thread at save time.
    /// </summary>
    public static class SaveSummaryPictures
    {
        /// <summary>Side of the minimap.</summary>
        public const int MinimapSide = 128;

        /// <summary>Screenshot size (16:9).</summary>
        public const int ShotWidth = 480;

        /// <summary>Screenshot height.</summary>
        public const int ShotHeight = 270;

        /// <summary>The minimap of <paramref name="map"/> in the colours of world <paramref name="worldId"/> (PNG), or null.</summary>
        public static byte[] Minimap(MapGrid map, string worldId)
        {
            if (map == null)
            {
                return null;
            }

            WorldTables tables = null;
            Color32[] palette = null;
            WorldCatalog catalog = GameAssets.Current.Worlds(null);
            if (worldId != null && catalog != null && catalog.TryGet(worldId, out WorldAsset world) && world != null)
            {
                try
                {
                    tables = WorldTables.From(world);
                    palette = MapPreviewRenderer.ReadPalette(world.Palette);
                }
                catch (ArgumentException e)
                {
                    Debug.LogWarning("[Saves] world " + worldId + " has no tables (" + e.Message + "): plain minimap.");
                }
            }

            var renderer = new MapPreviewRenderer(MinimapSide);
            renderer.Render(map, tables, palette);
            var texture = new Texture2D(MinimapSide, MinimapSide, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.DontSave };
            try
            {
                texture.SetPixels32(renderer.Pixels);
                texture.Apply(false, false);
                return Fit(texture.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        // A picture the header would refuse is dropped, not the save.
        private static byte[] Fit(byte[] bytes) => bytes != null && bytes.Length <= SaveHeader.MaxImageBytes ? bytes : null;
    }
}
