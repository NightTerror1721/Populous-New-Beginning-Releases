using System;
using System.Collections.Generic;
using Populous.UI.Theme;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>A shipped HUD theme with the sprites of a pack.</summary>
    internal sealed class PackTheme : IDisposable
    {
        private const string HudFolder = "Art/Interface/Hud/";

        private readonly HudSpriteSet _set;
        private readonly List<Sprite> _sprites = new List<Sprite>();

        /// <summary>The theme <paramref name="shipped"/> with the sprites of look <paramref name="look"/> in <paramref name="textures"/>.</summary>
        public PackTheme(HudTheme shipped, string look, PackTextures textures)
        {
            string folder = HudFolder + look + "/";
            int scale = 1;
            foreach (string key in textures.Family.Keys)
            {
                if (!key.StartsWith(folder, StringComparison.Ordinal))
                {
                    continue;
                }

                Texture2D texture = textures.Get(key, true, true); // the HUD composes its surfaces from the pixels
                scale = textures.Family.UseOf(key).PixelsPerUnit;
                var whole = new Rect(0f, 0f, texture.width, texture.height);
                Sprite sprite = Sprite.Create(texture, whole, new Vector2(0.5f, 0.5f), scale, 0, SpriteMeshType.FullRect);
                sprite.name = texture.name;
                sprite.hideFlags = HideFlags.DontSave;
                _sprites.Add(sprite);
            }

            _set = ScriptableObject.CreateInstance<HudSpriteSet>();
            _set.hideFlags = HideFlags.DontSave;
            _set.Set(_sprites.ToArray(), scale);
            Theme = UnityEngine.Object.Instantiate(shipped);
            Theme.name = shipped.name;
            Theme.hideFlags = HideFlags.DontSave;
            Theme.SetSprites(_set);
        }

        /// <summary>The theme.</summary>
        public HudTheme Theme { get; }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (Sprite sprite in _sprites)
            {
                UnityObjects.Destroy(sprite);
            }

            _sprites.Clear();
            UnityObjects.Destroy(_set);
            UnityObjects.Destroy(Theme);
        }
    }
}
