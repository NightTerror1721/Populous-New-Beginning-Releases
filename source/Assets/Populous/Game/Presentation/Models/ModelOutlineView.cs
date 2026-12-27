using System;
using Populous.Core.Identity;
using Populous.Presentation.Selection;
using Populous.Simulation.Tribes;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The outline around the building, scenery or vehicle under the pointer: white for the player's own and neutral models,
    /// red for another tribe's, as in the 1.5; an ally's white too (the 1.5 does not tell allies apart here); a vehicle always
    /// white. The 1.5 tints the four pixels outside the silhouette at intensities p, p − 3, p − 6, p − 9, p pulsing like the
    /// brackets. Here the view's mesh is drawn where the view draws it with <c>Populous/ModelOutline</c>: once into the stencil
    /// (the mask), then for each ring, inner first, eight times moved its distance in the eight screen directions where the
    /// stencil is still clear, each ring one step dimmer. 1 + 8 × rings <c>Graphics.RenderMesh</c> calls a frame while
    /// something is outlined; no allocation after construction.
    /// </summary>
    public sealed class ModelOutlineView : IDisposable
    {
        private const int MaskQueue = (int)RenderQueue.Transparent + 10;
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ColourId = Shader.PropertyToID("_OutlineColour");
        private static readonly int OffsetId = Shader.PropertyToID("_OutlineOffset");
        private static readonly int PixelsId = Shader.PropertyToID("_OutlinePixels");
        private static readonly int ColourMaskId = Shader.PropertyToID("_ColourMask");
        private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
        private static readonly int StencilPassId = Shader.PropertyToID("_StencilPass");
        private static readonly int PreBentId = Shader.PropertyToID("_PreBent");

        private static readonly Vector2[] Directions =
        {
            new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
            new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(-1f, -1f),
        };

        private readonly Camera _camera;
        private readonly SelectionStyle _style;
        /// <summary>Most rings drawn.</summary>
        public const int MaxRings = 8;

        /// <summary>Intensity steps between a ring and the next one out (the 1.5: 3).</summary>
        public const int RingFade = 3;

        private readonly Material _mask;
        private readonly Material[] _rings = new Material[MaxRings];
        private readonly MaterialPropertyBlock _maskBlock = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock[] _blocks = new MaterialPropertyBlock[MaxRings * 8];
        private readonly Vector3[] _corners = new Vector3[4];
        private readonly Vector2[] _uvs = new Vector2[4];
        private readonly Color[] _colours = { Color.red, Color.red, Color.red, Color.red };
        private Mesh _spriteQuad;

        /// <summary>An outline for <paramref name="camera"/>, made with <paramref name="shader"/> (Populous/ModelOutline).</summary>
        public ModelOutlineView(Camera camera, Shader shader, SelectionStyle style)
        {
            _camera = camera;
            _style = style;
            if (shader == null)
            {
                throw new ArgumentNullException(nameof(shader));
            }

            _mask = new Material(shader) { name = "Model outline mask", hideFlags = HideFlags.DontSave, renderQueue = MaskQueue };
            _mask.SetFloat(ColourMaskId, 0f);
            _mask.SetFloat(StencilCompId, (float)CompareFunction.Always);
            _mask.SetFloat(StencilPassId, (float)StencilOp.Replace);

            // A ring writes the bit too, so each pixel is coloured once, by the innermost ring that reaches it. The rings
            // are drawn in order by their queues.
            for (int ring = 0; ring < MaxRings; ring++)
            {
                var material = new Material(shader) { name = "Model outline ring " + ring, hideFlags = HideFlags.DontSave, renderQueue = MaskQueue + 1 + ring };
                material.SetFloat(ColourMaskId, 15f);
                material.SetFloat(StencilCompId, (float)CompareFunction.NotEqual);
                material.SetFloat(StencilPassId, (float)StencilOp.Replace);
                _rings[ring] = material;
            }

            for (int i = 0; i < _blocks.Length; i++)
            {
                _blocks[i] = new MaterialPropertyBlock();
            }
        }

        /// <summary>
        /// The colour of <paramref name="owner"/>'s outline as seen by <paramref name="viewer"/>; with <paramref name="relations"/>
        /// (null: nobody is allied), an ally's is the player's own.
        /// </summary>
        public static Color ColourFor(SelectionStyle style, TribeId owner, TribeId viewer, ITribeRelationsView relations = null)
        {
            Color own = style != null ? style.OutlineOwnColour : Color.white;
            Color enemy = style != null ? style.OutlineEnemyColour : Color.red;
            return owner.IsNeutral || owner == viewer || (relations != null && relations.IsAllied(viewer, owner)) ? own : enemy;
        }

        /// <summary>The opacity of ring <paramref name="ring"/> (0 = innermost) at pulse intensity <paramref name="level"/>.</summary>
        public static float RingAlpha(int ring, int level) => SelectionPulse.Alpha(level - (ring * RingFade));

        /// <summary>
        /// Outlines <paramref name="view"/> this frame for <paramref name="viewer"/> at pulse intensity <paramref name="level"/>
        /// (<see cref="SelectionPulse.Level"/>); nothing when it is not a drawn mesh or the level is negative (a flash's off tick).
        /// </summary>
        public void Draw(ModelView view, TribeId viewer, ITribeRelationsView relations, int level = SelectionPulse.Full)
        {
            if (view == null || _camera == null || level < 0 || (_style != null && !_style.ShowOutline))
            {
                return;
            }

            Mesh mesh;
            Texture atlas;
            Matrix4x4 toWorld;
            float preBent = 0f;
            if (view.IsDrawnMesh)
            {
                mesh = view.DrawnMesh;
                atlas = view.DrawnTexture;
                toWorld = view.LocalToWorld;
            }
            else if (view.TryGetSpriteCorners(_corners))
            {
                // A sprite (the wood pile, plants): its quad as drawn, already bent, keyed by the sprite's alpha.
                mesh = SpriteQuad(view.SpriteUv);
                atlas = view.SpriteAtlas;
                toWorld = Matrix4x4.identity;
                preBent = 1f;
            }
            else
            {
                return;
            }

            // A boat or balloon is always outlined white (Krampus, 1.5, 2026-12-03); buildings and scenery by owner.
            Color colour = view.Kind == EntityKind.Vehicle ? (_style != null ? _style.OutlineOwnColour : Color.white) : ColourFor(_style, view.Owner, viewer, relations);
            DrawRings(mesh, atlas, toWorld, preBent, colour, level);
        }

        /// <summary>
        /// Outlines a mesh drawn outside the entity views (a guard post marker: the original internal 10/16, pickable, plan
        /// F9.14) at <paramref name="toWorld"/> with <paramref name="atlas"/>, in the player's own colour (the 1.5's neutral
        /// objects colour, white), at pulse intensity <paramref name="level"/>.
        /// </summary>
        public void DrawMesh(Mesh mesh, Texture atlas, Matrix4x4 toWorld, int level = SelectionPulse.Full)
        {
            if (mesh == null || _camera == null || level < 0 || (_style != null && !_style.ShowOutline))
            {
                return;
            }

            DrawRings(mesh, atlas, toWorld, 0f, _style != null ? _style.OutlineOwnColour : Color.white, level);
        }

        private void DrawRings(Mesh mesh, Texture atlas, Matrix4x4 toWorld, float preBent, Color colour, int level)
        {
            float ringPixels = Mathf.Max(_style != null ? _style.OutlineRingPixels : 1f, 0.5f);
            int rings = Mathf.Clamp(_style != null ? _style.OutlineRings : 4, 1, MaxRings);

            _maskBlock.Clear();
            _maskBlock.SetFloat(PreBentId, preBent);
            if (atlas != null)
            {
                _maskBlock.SetTexture(MainTexId, atlas);
            }

            Render(_mask, _maskBlock, mesh, toWorld);
            for (int ring = 0; ring < rings; ring++)
            {
                Color ringColour = colour;
                ringColour.a *= RingAlpha(ring, level);
                if (ringColour.a <= 0f)
                {
                    break;
                }

                for (int i = 0; i < Directions.Length; i++)
                {
                    MaterialPropertyBlock block = _blocks[(ring * 8) + i];
                    block.Clear();
                    block.SetFloat(PreBentId, preBent);
                    if (atlas != null)
                    {
                        block.SetTexture(MainTexId, atlas);
                    }

                    block.SetColor(ColourId, ringColour);
                    block.SetFloat(PixelsId, ringPixels * (ring + 1));
                    block.SetVector(OffsetId, Directions[i]);
                    Render(_rings[ring], block, mesh, toWorld);
                }
            }
        }

        /// <summary>Destroys the materials.</summary>
        public void Dispose()
        {
            DestroyObject(_spriteQuad);
            DestroyObject(_mask);
            for (int ring = 0; ring < _rings.Length; ring++)
            {
                DestroyObject(_rings[ring]);
            }
        }

        // The sprite's quad from _corners with the sprite's cell as its uvs; red marks every vertex as keyed (alpha-tested).
        private Mesh SpriteQuad(Vector4 uv)
        {
            if (_spriteQuad == null)
            {
                _spriteQuad = new Mesh { name = "Outline sprite quad", hideFlags = HideFlags.DontSave };
                _spriteQuad.MarkDynamic();
            }

            _uvs[0] = new Vector2(uv.x, uv.y);
            _uvs[1] = new Vector2(uv.x + uv.z, uv.y);
            _uvs[2] = new Vector2(uv.x + uv.z, uv.y + uv.w);
            _uvs[3] = new Vector2(uv.x, uv.y + uv.w);
            _spriteQuad.vertices = _corners;
            _spriteQuad.uv = _uvs;
            _spriteQuad.colors = _colours;
            if (_spriteQuad.GetIndexCount(0) != 6)
            {
                _spriteQuad.SetTriangles(QuadTriangles, 0);
            }

            _spriteQuad.RecalculateBounds();
            return _spriteQuad;
        }

        private static readonly int[] QuadTriangles = { 0, 1, 2, 0, 2, 3 };

        private void Render(Material material, MaterialPropertyBlock block, Mesh mesh, Matrix4x4 toWorld)
        {
            var parameters = new RenderParams(material)
            {
                camera = _camera,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                matProps = block,
                worldBounds = new Bounds(toWorld.GetColumn(3), new Vector3(1e4f, 1e4f, 1e4f)),
            };
            Graphics.RenderMesh(parameters, mesh, 0, toWorld);
        }

        private static void DestroyObject(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
