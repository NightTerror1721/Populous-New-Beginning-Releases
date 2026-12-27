using System;
using System.Collections.Generic;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Data.Appearance;
using Populous.Presentation.Appearance;
using UnityEngine;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The models manifest resolved through an asset source (plan F5.8): (model set, kind, definition, variant) → the
    /// shapes (meshes or atlas sprites) of its <see cref="ModelLook"/>, and world → atlas texture per art set. A definition
    /// with no binding or a mesh that is missing shows the placeholder (a magenta cube), logged once.
    /// </summary>
    public sealed class ModelAppearanceCatalog
    {
        private const string Category = "appearance";

        private readonly ModelsAppearance _manifest;
        private readonly IAppearanceAssetSource _assets;
        private readonly ILog _log;
        private readonly Dictionary<string, ModelShape> _shapeById = new Dictionary<string, ModelShape>(StringComparer.Ordinal);
        private readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);

        public ModelAppearanceCatalog(ModelsAppearance manifest, IAppearanceAssetSource assets, Mesh placeholderMesh, ILog log)
        {
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            PlaceholderMesh = placeholderMesh != null ? placeholderMesh : throw new ArgumentNullException(nameof(placeholderMesh));
            PlaceholderShape = ModelShape.OfMesh(placeholderMesh);
            Placeholder = new ModelLook(new[] { new[] { PlaceholderShape } }, true);
            _log = log;
        }

        /// <summary>The look of definitions with no model.</summary>
        public ModelLook Placeholder { get; }

        /// <summary>The placeholder's cube.</summary>
        public Mesh PlaceholderMesh { get; }

        /// <summary>The placeholder's shape (its cube).</summary>
        public ModelShape PlaceholderShape { get; }

        /// <summary>The manifest.</summary>
        public ModelsAppearance Manifest => _manifest;

        /// <summary>Things that were missing, in the order found (one entry each).</summary>
        public IReadOnlyCollection<string> Reported => _reported;

        /// <summary>The look of a definition in a set (null or empty = the default set); false and the placeholder when it has none.</summary>
        public bool TryGetLook(string setId, EntityKind kind, string definitionId, int variant, out ModelLook look)
        {
            ModelSetDefinition set = _manifest.FindSet(setId);
            if (set == null)
            {
                Report("model set \"" + setId + "\"", "model set \"" + setId + "\" is not in models.json; using the default set");
                set = _manifest.FindSet(null);
            }

            ModelBinding binding = set?.Find(kind, definitionId, variant);
            if (binding == null)
            {
                Report(kind + "/" + definitionId, kind + " \"" + definitionId + "\" has no model in set " + (set?.Id ?? "(none)") + "; showing the placeholder");
                look = Placeholder;
                return false;
            }

            var choices = new ModelShape[binding.ChoiceCount][];
            bool complete = true;
            for (int c = 0; c < choices.Length; c++)
            {
                IReadOnlyList<string> layers = binding.Choice(c);
                choices[c] = new ModelShape[layers.Count];
                for (int l = 0; l < layers.Count; l++)
                {
                    if (!TryGetShape(layers[l], out choices[c][l]))
                    {
                        choices[c][l] = PlaceholderShape;
                        complete = false;
                    }
                }
            }

            look = new ModelLook(choices, !complete, binding.Choose, binding.FlamePhase, binding.Site);
            return complete;
        }

        /// <summary>The atlas of a world for an art set (0 = BL320, 1 = BL321; falls back to 0).</summary>
        public bool TryGetAtlas(string worldId, int artSet, out Texture2D texture)
        {
            texture = null;
            WorldModelAtlas atlas = _manifest.FindAtlas(worldId);
            if (atlas == null)
            {
                Report("atlas " + worldId, "world \"" + worldId + "\" has no model atlas; models use a blank texture");
                return false;
            }

            string path = atlas.For(artSet);
            if (_assets.TryGetTexture(path, out texture) && texture != null)
            {
                return true;
            }

            Report(path, "missing model atlas \"" + path + "\"");
            return false;
        }

        /// <summary>The shade mask of a world's atlas (plan F19.4.3), or false when the manifest names none or it is missing.</summary>
        public bool TryGetAtlasMask(string worldId, out Texture2D texture)
        {
            texture = null;
            WorldModelAtlas atlas = _manifest.FindAtlas(worldId);
            if (atlas?.Mask == null)
            {
                return false;
            }

            if (_assets.TryGetTexture(atlas.Mask, out texture) && texture != null)
            {
                return true;
            }

            Report(atlas.Mask, "missing model atlas mask \"" + atlas.Mask + "\": tribe colours stay the art's own");
            return false;
        }

        private bool TryGetShape(string modelId, out ModelShape shape)
        {
            if (_shapeById.TryGetValue(modelId, out shape))
            {
                return shape != null;
            }

            ModelDefinition model = _manifest.FindModel(modelId);
            if (model != null && model.IsSprite)
            {
                shape = ModelShape.OfSprite(model.Sprite);
            }
            else if (model != null && _assets.TryGetMesh(model.Mesh, out Mesh mesh) && mesh != null)
            {
                shape = ModelShape.OfMesh(mesh, model.Placement, model.Frames, FrameMeshesOf(model));
            }
            else
            {
                Report(modelId, "missing mesh of model \"" + modelId + "\" (" + (model?.Mesh ?? "not listed") + "); showing the placeholder");
                shape = null;
            }

            _shapeById[modelId] = shape;
            return shape != null;
        }

        // The keyframe meshes of an animated model (null when it does not animate or one is missing: then drawn still).
        private Mesh[] FrameMeshesOf(ModelDefinition model)
        {
            if (model.Frames == null)
            {
                return null;
            }

            var meshes = new Mesh[model.Frames.Count];
            for (int f = 0; f < meshes.Length; f++)
            {
                if (!_assets.TryGetMesh(model.Frames.Mesh(f), out meshes[f]) || meshes[f] == null)
                {
                    Report(model.Frames.Mesh(f), "missing keyframe mesh \"" + model.Frames.Mesh(f) + "\" of model \"" + model.Id + "\"; drawn still");
                    return null;
                }
            }

            return meshes;
        }

        private void Report(string key, string message)
        {
            if (_reported.Add(key) && _log != null && _log.IsEnabled(LogLevel.Warning))
            {
                _log.Write(LogLevel.Warning, Category, message);
            }
        }
    }
}
