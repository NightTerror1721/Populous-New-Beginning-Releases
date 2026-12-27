using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>Free triangles of one texture in virtual pixels from the screen's top-left, drawn in the order added (spell icon, building faces, rings).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AnnounceMeshGraphic : MaskableGraphic
    {
        private readonly List<UIVertex> _vertices = new List<UIVertex>(1024);
        private readonly List<int> _indices = new List<int>(1536);
        private Texture _texture;

        /// <summary>The texture (null = white).</summary>
        public Texture Texture
        {
            get => _texture;
            set
            {
                if (_texture != value)
                {
                    _texture = value;
                    SetMaterialDirty();
                }
            }
        }

        /// <inheritdoc/>
        public override Texture mainTexture => _texture != null ? _texture : s_WhiteTexture;

        /// <summary>Triangles of the frame.</summary>
        public int TriangleCount => _indices.Count / 3;

        /// <summary>Starts a frame.</summary>
        public void Begin()
        {
            _vertices.Clear();
            _indices.Clear();
        }

        /// <summary>Adds a triangle.</summary>
        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Vector2 ua, Vector2 ub, Vector2 uc, Color32 tint)
        {
            int start = _vertices.Count;
            _vertices.Add(Vertex(a, ua, tint));
            _vertices.Add(Vertex(b, ub, tint));
            _vertices.Add(Vertex(c, uc, tint));
            _indices.Add(start);
            _indices.Add(start + 1);
            _indices.Add(start + 2);
        }

        /// <summary>Adds a quad (a, b, c, d in turn).</summary>
        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color32 tint)
        {
            Triangle(a, b, c, ua, ub, uc, tint);
            Triangle(a, c, d, ua, uc, ud, tint);
        }

        /// <summary>Ends a frame: redraws.</summary>
        public void Commit() => SetVerticesDirty();

        /// <inheritdoc/>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            for (int i = 0; i < _vertices.Count; i++)
            {
                UIVertex v = _vertices[i];
                v.position = new Vector3(r.xMin + v.position.x, r.yMax - v.position.y);
                vh.AddVert(v);
            }

            for (int i = 0; i + 2 < _indices.Count; i += 3)
            {
                vh.AddTriangle(_indices[i], _indices[i + 1], _indices[i + 2]);
            }
        }

        private static UIVertex Vertex(Vector2 at, Vector2 uv, Color32 tint)
        {
            UIVertex v = UIVertex.simpleVert;
            v.position = new Vector3(at.x, at.y);
            v.uv0 = new Vector4(uv.x, uv.y);
            v.color = tint;
            return v;
        }
    }
}
