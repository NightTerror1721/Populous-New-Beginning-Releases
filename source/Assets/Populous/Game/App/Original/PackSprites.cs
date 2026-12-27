using System;
using Populous.Assets;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>The interface's and the effects' pictures of a pack, by the paths they have in the project's Resources.</summary>
    internal sealed class PackSprites : IGameSprites
    {
        private const string Root = "Resources/";
        private const string EffectsFolder = "Fx/Effects/";
        private const string GlobeFolder = "Ui/WorldView/";
        private static readonly string[] TextExtensions = { ".json", ".txt" };

        private readonly PackTextures _interface;
        private readonly PackTextures _effects;

        public PackSprites(PackTextures ui, PackTextures effects)
        {
            _interface = ui;
            _effects = effects;
        }

        /// <inheritdoc/>
        public Texture2D Texture(string key)
        {
            // The tribes' tints and the globe's icon array are made from the pixels.
            bool effect = IsEffect(key);
            return Of(key).Get(Root + key + ".png", effect || key.StartsWith(GlobeFolder, StringComparison.Ordinal), !effect);
        }

        /// <inheritdoc/>
        public string Text(string key)
        {
            foreach (string extension in TextExtensions)
            {
                string text = Of(key).Text(Root + key + extension);
                if (text != null)
                {
                    return text;
                }
            }

            return null;
        }

        /// <inheritdoc/>
        public void Release(Texture2D texture)
        {
            if (!_interface.Release(texture))
            {
                _effects.Release(texture);
            }
        }

        private static bool IsEffect(string key) => key.StartsWith(EffectsFolder, StringComparison.Ordinal);

        private PackTextures Of(string key) => IsEffect(key) ? _effects : _interface;
    }
}
