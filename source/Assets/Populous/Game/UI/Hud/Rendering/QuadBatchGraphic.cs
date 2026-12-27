using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>
    /// A uGUI graphic that draws many small quads of one atlas as one mesh (plan F13 D20 (3)): no GameObject per pip, icon
    /// piece or bar. Subclasses write their quads in <see cref="Build"/>, in virtual pixels from the rect's top-left corner
    /// (y down, as the original lays out); call <see cref="SetVerticesDirty"/> only when something they draw changed.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public abstract class QuadBatchGraphic : MaskableGraphic
    {
        private Texture _texture;

        /// <summary>The atlas the quads sample (white when none).</summary>
        public Texture Atlas
        {
            get => _texture;
            set
            {
                if (_texture == value)
                {
                    return;
                }

                _texture = value;
                SetMaterialDirty();
            }
        }

        /// <inheritdoc/>
        public override Texture mainTexture => _texture != null ? _texture : s_WhiteTexture;

        /// <summary>Quads written by the last mesh build (tests, budget).</summary>
        public int QuadCount { get; private set; }

        /// <inheritdoc/>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            QuadCount = 0;
            Build(vh);
        }

        /// <summary>Builds the mesh into <paramref name="vh"/> (tests; uGUI calls <see cref="OnPopulateMesh"/>).</summary>
        internal void BuildMesh(VertexHelper vh) => OnPopulateMesh(vh);

        /// <summary>Writes the quads.</summary>
        protected abstract void Build(VertexHelper vh);

        /// <summary>Adds a quad at <paramref name="layout"/> with texture coordinates <paramref name="uv"/> (x0, y0, x1, y1).</summary>
        protected void AddQuad(VertexHelper vh, Rect layout, Vector4 uv, Color32 tint)
        {
            Rect r = rectTransform.rect;
            float x0 = r.xMin + layout.xMin, x1 = r.xMin + layout.xMax;
            float y1 = r.yMax - layout.yMin, y0 = r.yMax - layout.yMax;
            int start = vh.currentVertCount;
            vh.AddVert(new Vector3(x0, y0), tint, new Vector4(uv.x, uv.y));
            vh.AddVert(new Vector3(x0, y1), tint, new Vector4(uv.x, uv.w));
            vh.AddVert(new Vector3(x1, y1), tint, new Vector4(uv.z, uv.w));
            vh.AddVert(new Vector3(x1, y0), tint, new Vector4(uv.z, uv.y));
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start + 2, start + 3, start);
            QuadCount++;
        }

        /// <summary>
        /// As <see cref="AddQuad(VertexHelper, Rect, Vector4, Color32)"/>, with <paramref name="uv1"/> on every vertex (the
        /// canvas needs <see cref="AdditionalCanvasShaderChannels.TexCoord1"/>).
        /// </summary>
        protected void AddQuad(VertexHelper vh, Rect layout, Vector4 uv, Color32 tint, Vector4 uv1)
        {
            Rect r = rectTransform.rect;
            float x0 = r.xMin + layout.xMin, x1 = r.xMin + layout.xMax;
            float y1 = r.yMax - layout.yMin, y0 = r.yMax - layout.yMax;
            int start = vh.currentVertCount;
            Vector3 normal = Vector3.back;
            Vector4 tangent = new Vector4(1f, 0f, 0f, -1f);
            vh.AddVert(new Vector3(x0, y0), tint, new Vector4(uv.x, uv.y), uv1, normal, tangent);
            vh.AddVert(new Vector3(x0, y1), tint, new Vector4(uv.x, uv.w), uv1, normal, tangent);
            vh.AddVert(new Vector3(x1, y1), tint, new Vector4(uv.z, uv.w), uv1, normal, tangent);
            vh.AddVert(new Vector3(x1, y0), tint, new Vector4(uv.z, uv.y), uv1, normal, tangent);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start + 2, start + 3, start);
            QuadCount++;
        }
    }
}
