using System.Collections.Generic;
using Populous.UI.Hud.Rendering;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>Axis-aligned quads of one texture, laid out in virtual pixels from the screen's top-left (sparkles, dim).</summary>
    public sealed class AnnounceQuadsGraphic : QuadBatchGraphic
    {
        private readonly List<(Rect Layout, Vector4 Uv, Color32 Tint)> _quads = new List<(Rect, Vector4, Color32)>(256);

        /// <summary>Starts a frame's quads.</summary>
        public void Begin() => _quads.Clear();

        /// <summary>Adds a quad.</summary>
        public void Add(Rect layout, Vector4 uv, Color32 tint) => _quads.Add((layout, uv, tint));

        /// <summary>Ends a frame: redraws.</summary>
        public void Commit() => SetVerticesDirty();

        /// <summary>Quads of the frame.</summary>
        public int Count => _quads.Count;

        /// <inheritdoc/>
        protected override void Build(VertexHelper vh)
        {
            for (int i = 0; i < _quads.Count; i++)
            {
                AddQuad(vh, _quads[i].Layout, _quads[i].Uv, _quads[i].Tint);
            }
        }
    }
}
