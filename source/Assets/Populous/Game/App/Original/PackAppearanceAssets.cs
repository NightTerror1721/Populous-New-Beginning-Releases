using System;
using System.Collections.Generic;
using Populous.Conversion.Pack;
using Populous.Presentation.Appearance;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>The people's sheets and the models' meshes and atlases of a pack, by the paths the appearance manifests use.</summary>
    internal sealed class PackAppearanceAssets : IAppearanceAssetSource, IDisposable
    {
        private const string ModelsFolder = "Art/Models/";

        private readonly PackTextures _people;
        private readonly PackTextures _models;
        private readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>(StringComparer.Ordinal);

        public PackAppearanceAssets(PackTextures people, PackTextures models)
        {
            _people = people;
            _models = models;
        }

        /// <inheritdoc/>
        public bool TryGetSheet(string path, int cellWidth, int cellHeight, int pivotX, int pivotY, out Sprite[] cells)
        {
            cells = null;
            return TryGetTexture(path, out Texture2D texture) && SpriteSheets.TryCut(texture, cellWidth, cellHeight, pivotX, pivotY, out cells);
        }

        /// <inheritdoc/>
        public bool TryGetMesh(string path, out Mesh mesh)
        {
            mesh = null;
            if (string.IsNullOrEmpty(path) || _meshes.TryGetValue(path, out mesh))
            {
                return mesh != null;
            }

            if (_models.Family.Contains(path, PackEntryKind.Mesh))
            {
                mesh = MeshBuilder.ToMesh(_models.Family.Mesh(path), path.Substring(path.IndexOf('#') + 1));
                mesh.hideFlags = HideFlags.DontSave;
                _meshes.Add(path, mesh);
            }

            return mesh != null;
        }

        /// <inheritdoc/>
        public bool TryGetTexture(string path, out Texture2D texture)
        {
            texture = null;
            if (!string.IsNullOrEmpty(path))
            {
                PackTextures family = path.StartsWith(ModelsFolder, StringComparison.Ordinal) ? _models : _people;
                texture = family.Get(path);
            }

            return texture != null;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (Mesh mesh in _meshes.Values)
            {
                UnityObjects.Destroy(mesh);
            }

            _meshes.Clear();
            _people.Dispose();
            _models.Dispose();
        }
    }
}
