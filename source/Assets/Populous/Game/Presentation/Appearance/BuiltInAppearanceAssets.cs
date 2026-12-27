using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.Presentation.Appearance
{
    /// <summary>
    /// The only appearance ScriptableObject: manifest path → imported asset, for the art shipped with the game. It is a
    /// cache the editor regenerates (<c>Populous &gt; Import &gt; People</c>, and before a build), never edited by hand.
    /// </summary>
    [CreateAssetMenu(menuName = "Populous/Appearance/Built-in assets", fileName = "BuiltInAppearanceAssets")]
    public sealed class BuiltInAppearanceAssets : ScriptableObject, IAppearanceAssetSource
    {
        [Serializable]
        public struct TextureEntry
        {
            public string Path;
            public Texture2D Texture;
        }

        [Serializable]
        public struct MeshEntry
        {
            public string Path;
            public Mesh Mesh;
        }

        [SerializeField] private List<TextureEntry> _textures = new List<TextureEntry>();
        [SerializeField] private List<MeshEntry> _meshes = new List<MeshEntry>();

        private Dictionary<string, Texture2D> _textureByPath;
        private Dictionary<string, Mesh> _meshByPath;

        /// <summary>Textures in the table.</summary>
        public int TextureCount => _textures.Count;

        /// <summary>Meshes in the table.</summary>
        public int MeshCount => _meshes.Count;

        /// <summary>Replaces the table (editor builder only).</summary>
        public void SetEntries(IEnumerable<TextureEntry> textures, IEnumerable<MeshEntry> meshes)
        {
            _textures = new List<TextureEntry>(textures ?? Array.Empty<TextureEntry>());
            _meshes = new List<MeshEntry>(meshes ?? Array.Empty<MeshEntry>());
            _textures.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            _meshes.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            _textureByPath = null;
            _meshByPath = null;
        }

        /// <inheritdoc />
        public bool TryGetSheet(string path, int cellWidth, int cellHeight, int pivotX, int pivotY, out Sprite[] cells)
        {
            cells = null;
            return TryGetTexture(path, out Texture2D texture) && SpriteSheets.TryCut(texture, cellWidth, cellHeight, pivotX, pivotY, out cells);
        }

        /// <inheritdoc />
        public bool TryGetMesh(string path, out Mesh mesh)
        {
            if (_meshByPath == null)
            {
                _meshByPath = new Dictionary<string, Mesh>(StringComparer.Ordinal);
                foreach (MeshEntry entry in _meshes)
                {
                    if (!string.IsNullOrEmpty(entry.Path) && entry.Mesh != null)
                    {
                        _meshByPath[entry.Path] = entry.Mesh;
                    }
                }
            }

            return _meshByPath.TryGetValue(path ?? string.Empty, out mesh);
        }

        /// <inheritdoc />
        public bool TryGetTexture(string path, out Texture2D texture)
        {
            if (_textureByPath == null)
            {
                _textureByPath = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
                foreach (TextureEntry entry in _textures)
                {
                    if (!string.IsNullOrEmpty(entry.Path) && entry.Texture != null)
                    {
                        _textureByPath[entry.Path] = entry.Texture;
                    }
                }
            }

            return _textureByPath.TryGetValue(path ?? string.Empty, out texture);
        }
    }
}
