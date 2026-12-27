using System.Collections.Generic;
using UnityEngine;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>
    /// How to compose a surface out of many small pieces once (plan F13 D20 (1)): an id, a size in virtual pixels and the
    /// steps in drawing order. <see cref="SurfaceBaker"/> turns it into one texture drawn as one quad, instead of drawing the
    /// pieces every frame as the original does. Reusable: <see cref="Reset"/> keeps the step list's room.
    /// </summary>
    public sealed class SurfaceRecipe
    {
        private readonly List<SurfaceOp> _ops = new List<SurfaceOp>(16);

        /// <summary>A recipe named <paramref name="id"/> (part of the cache key, with the size).</summary>
        public SurfaceRecipe(string id)
        {
            Id = id ?? throw new System.ArgumentNullException(nameof(id));
        }

        /// <summary>Its name.</summary>
        public string Id { get; }

        /// <summary>Width in virtual pixels.</summary>
        public int Width { get; private set; }

        /// <summary>Height in virtual pixels.</summary>
        public int Height { get; private set; }

        /// <summary>The steps, in drawing order.</summary>
        public IReadOnlyList<SurfaceOp> Ops => _ops;

        /// <summary>Starts again at <paramref name="width"/> × <paramref name="height"/> virtual pixels, with no step.</summary>
        public SurfaceRecipe Reset(int width, int height)
        {
            Width = Mathf.Max(1, width);
            Height = Mathf.Max(1, height);
            _ops.Clear();
            return this;
        }

        /// <summary>Adds a fill.</summary>
        public SurfaceRecipe Fill(Color32 colour, int x, int y, int width, int height) =>
            Add(new SurfaceOp(SurfaceOpKind.Fill, null, new RectInt(x, y, width, height), colour));

        /// <summary>Adds a repeated piece.</summary>
        public SurfaceRecipe Tile(string piece, int x, int y, int width, int height) =>
            Add(new SurfaceOp(SurfaceOpKind.Tile, piece, new RectInt(x, y, width, height), default));

        /// <summary>Adds a 9-slice.</summary>
        public SurfaceRecipe Nine(string prefix, int x, int y, int width, int height) =>
            Add(new SurfaceOp(SurfaceOpKind.Nine, prefix, new RectInt(x, y, width, height), default));

        /// <summary>Adds one piece at (<paramref name="x"/>, <paramref name="y"/>), clipped to the given size.</summary>
        public SurfaceRecipe Piece(string piece, int x, int y, int width, int height) =>
            Add(new SurfaceOp(SurfaceOpKind.Piece, piece, new RectInt(x, y, width, height), default));

        private SurfaceRecipe Add(SurfaceOp op)
        {
            _ops.Add(op);
            return this;
        }
    }
}
