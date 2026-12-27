using UnityEngine;

namespace Populous.Assets
{
    /// <summary>The pictures imported into the project (<c>Resources</c>).</summary>
    public sealed class BuiltInSprites : IGameSprites
    {
        /// <inheritdoc/>
        public Texture2D Texture(string key) => Resources.Load<Texture2D>(key);

        /// <inheritdoc/>
        public string Text(string key)
        {
            TextAsset asset = Resources.Load<TextAsset>(key);
            return asset != null ? asset.text : null;
        }

        /// <inheritdoc/>
        public void Release(Texture2D texture)
        {
            if (texture != null)
            {
                Resources.UnloadAsset(texture);
            }
        }
    }
}
