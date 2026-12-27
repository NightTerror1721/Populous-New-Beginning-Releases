using System;
using Populous.Data.Appearance;
using UnityEngine;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// What one model is drawn with: a mesh (drawn by <c>Populous/EntityModel</c>, turned by the heading) or a sprite of
    /// the world atlas (an upright quad drawn by <c>Populous/EntitySprite</c>, standing on its pivot like a person).
    /// </summary>
    public sealed class ModelShape
    {
        private ModelShape(Mesh mesh, ModelSprite sprite, ModelPlacement placement)
        {
            Mesh = mesh;
            Sprite = sprite;
            Placement = placement;
        }

        /// <summary>Where the model stands relative to its building's anchor cell (null: on its centre).</summary>
        public ModelPlacement Placement { get; }

        /// <summary>The model's origin relative to its entity's position at heading quarter <paramref name="quarter"/>, cells.</summary>
        public Vector2 OffsetCells(int quarter) =>
            Placement == null ? Vector2.zero : new Vector2(Placement.X(quarter) / UnitsPerCell, Placement.Z(quarter) / UnitsPerCell);

        private const float UnitsPerCell = 512f;

        /// <summary>The mesh; null for a sprite.</summary>
        public Mesh Mesh { get; }

        /// <summary>The sprite's rectangle of the world atlas; null for a mesh.</summary>
        public ModelSprite Sprite { get; }

        /// <summary>True for a sprite.</summary>
        public bool IsSprite => Sprite != null;

        /// <summary>A mesh shape.</summary>
        public static ModelShape OfMesh(Mesh mesh, ModelPlacement placement = null) =>
            new ModelShape(mesh != null ? mesh : throw new ArgumentNullException(nameof(mesh)), null, placement);

        /// <summary>
        /// An animated mesh: <paramref name="frames"/> says how its keyframes span the cycle, <paramref name="frameMeshes"/> are their
        /// meshes (the mesh's faces at each keyframe's points, the same vertex order).
        /// </summary>
        public static ModelShape OfMesh(Mesh mesh, ModelPlacement placement, ModelFrames frames, Mesh[] frameMeshes)
        {
            ModelShape shape = OfMesh(mesh, placement);
            shape.Frames = frames;
            shape.FrameMeshes = frameMeshes;
            return shape;
        }

        /// <summary>Its keyframes (null: it does not animate).</summary>
        public ModelFrames Frames { get; private set; }

        /// <summary>The keyframe meshes, by keyframe (null with no <see cref="Frames"/>).</summary>
        public Mesh[] FrameMeshes { get; private set; }

        /// <summary>A sprite shape.</summary>
        public static ModelShape OfSprite(ModelSprite sprite) => new ModelShape(null, sprite ?? throw new ArgumentNullException(nameof(sprite)), null);
    }
}
