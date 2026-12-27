using System;
using Populous.Assets;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Presentation.Entities;
using Populous.Presentation.Selection;
using Populous.Presentation.Terrain;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Spells
{
    /// <summary>
    /// Draws the range ring of <see cref="SpellRangeRing"/> over the scene: each dot's sprite (hfx0-0 1466–1477, 32 × 32,
    /// <c>Resources/Ui/Spells/ring-dot-00 … 11</c>) bottom-centred on its ground point at its native pixel size (never scaled),
    /// alpha-blended in white (the 1.5 draws them tinted at variant 0 with an opaque vertex colour; the sprites carry the
    /// colour and the alpha), no tribe tint; under each, the black shadow dash (hfx0-0 70, 9 × 2, translucent; command 0x19 at
    /// (x − w/2, y − h + 2)). Like any thing of the 1.5, each dot goes into the depth buckets at its ground point, pulled 300
    /// render units nearer than a thing's (bucket (z + 0x82d4) &gt;&gt; 4 against 0x8400): the dots are drawn depth tested at
    /// that depth (<see cref="DepthPullCells"/>), so nearer hills, trees and buildings hide them. The start angle turns 500
    /// steps a second of real time round the shaman's interpolated position, stepped with the frames on the 30 Hz animation
    /// clock (<see cref="SpellRangeRing.SyncedStartAngleAt"/>). Screen meshes, one per frame; no allocation per frame.
    /// </summary>
    public sealed class SpellRangeRingView : IDisposable
    {
        /// <summary>Resources folder of the sprites.</summary>
        public const string SpritesResource = "Ui/Spells";

        /// <summary>Original pixels the shadow dash starts left of the dot's ground point (the 1.5 at x − ⌊9 / 2⌋).</summary>
        public const int ShadowOffsetX = 4;

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly Rect FullUv = new Rect(0f, 0f, 1f, 1f);
        private static readonly Color32 ShadowColour = new Color32(0, 0, 0, 128);
        private static readonly int ZTestId = Shader.PropertyToID("_ZTest");

        /// <summary>
        /// How much nearer the eye than its ground point a dot is drawn, cells: the 1.5 buckets it at (z + 0x82d4) &gt;&gt; 4
        /// where a thing takes (z + 0x8400) &gt;&gt; 4, 0x12c = 300 render units of 256 a cell nearer.
        /// </summary>
        public const float DepthPullCells = 300f / 256f;

        private readonly Camera _camera;
        private readonly Material _overlay;
        private readonly Texture2D[] _dots = new Texture2D[SpellRangeRing.Frames];
        private readonly Texture2D _shadow;
        private readonly ScreenMesh[] _dotMeshes = new ScreenMesh[SpellRangeRing.Frames];
        private readonly MaterialPropertyBlock[] _dotProperties = new MaterialPropertyBlock[SpellRangeRing.Frames];
        private readonly ScreenMesh _shadowMesh;
        private readonly MaterialPropertyBlock _shadowProperties = new MaterialPropertyBlock();
        private readonly RingDot[] _ring = new RingDot[SpellRangeRing.Dots];

        /// <summary>
        /// A ring over <paramref name="camera"/>: dots and shadows through a depth-tested copy of <paramref name="overlay"/>
        /// (Populous/ScreenOverlay, alpha blend). The material belongs to the caller; the copy to the view.
        /// The dots and their shadow come from <paramref name="sprites"/>.
        /// </summary>
        public SpellRangeRingView(Camera camera, Material overlay, IGameSprites sprites)
        {
            _camera = camera;
            // Its own depth-tested copy: what is nearer than a dot hides it, as the 1.5's painter draws it in the depth buckets.
            _overlay = new Material(overlay) { name = overlay.name + " (range ring, depth tested)", hideFlags = HideFlags.DontSave };
            _overlay.SetFloat(ZTestId, (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            for (int f = 0; f < _dots.Length; f++)
            {
                _dots[f] = sprites.Texture(SpritesResource + "/ring-dot-" + f.ToString("00", System.Globalization.CultureInfo.InvariantCulture));
                _dotMeshes[f] = new ScreenMesh("Range ring " + f, SpellRangeRing.Dots * 4);
                _dotProperties[f] = new MaterialPropertyBlock();
                if (_dots[f] != null)
                {
                    _dotProperties[f].SetTexture(MainTexId, _dots[f]);
                }
            }

            _shadow = sprites.Texture(SpritesResource + "/ring-shadow");
            _shadowMesh = new ScreenMesh("Range ring shadows", SpellRangeRing.Dots * 4);
            if (_shadow != null)
            {
                _shadowProperties.SetTexture(MainTexId, _shadow);
            }
        }

        /// <summary>The depth-tested material the dots and shadows are drawn with (the view's own).</summary>
        public Material Material => _overlay;

        /// <summary>True when the dot sprites were found (Populous &gt; Import &gt; Spell UI sprites).</summary>
        public bool HasSprites => _dots[0] != null;

        /// <summary>Dots laid out by the last <see cref="Show"/> (0 when no ring shows).</summary>
        public int DotCount { get; private set; }

        /// <summary>Dots of the last <see cref="Show"/> projected on screen and added to the meshes.</summary>
        public int DrawnDots { get; private set; }

        /// <summary>The dots of the last <see cref="Show"/>.</summary>
        public ReadOnlySpan<RingDot> Ring => new ReadOnlySpan<RingDot>(_ring, 0, DotCount);

        /// <summary>
        /// Lays out and draws <paramref name="tribe"/>'s ring of <paramref name="spell"/> (−1: none) for this frame's camera;
        /// <paramref name="seconds"/> is real time (the spin's and the frames' clock), <paramref name="alpha"/> the runner's
        /// blend between ticks (the shaman's position), <paramref name="pixelScale"/> the sprites' screen scale (1: native
        /// pixels, as the 1.5).
        /// </summary>
        public void Show(IWorldView world, TribeId tribe, int spell, double seconds, float alpha, in ScreenProjector projector,
            in CameraFrame frame, TerrainScale scale, float pixelScale = 1f)
        {
            Begin();
            DotCount = 0;
            DrawnDots = 0;
            if (world == null || spell < 0 || !SpellRangeRing.TryRing(world, tribe, spell, out int slot, out int range))
            {
                return;
            }

            // The shaman where her sprite is drawn this frame, so the ring moves with her instead of jumping a tick at a time.
            ref readonly Populous.Simulation.Entities.UnitData unit = ref world.Entities.Units.Read(slot);
            ref readonly EntityTransform shaman = ref unit.Transform;
            float blend = alpha;
            bool moving = Populous.Presentation.People.PersonView.IsDrawnMoving(world, world.Entities.Units.IdAt(slot), in unit, ref blend);
            Vector2 now = frame.NearestCopy(Populous.Presentation.People.PersonViewContext.CellsOf(shaman.Position.RawX, shaman.Position.RawZ));
            Vector2 before = frame.NearestCopy(Populous.Presentation.People.PersonViewContext.CellsOf(shaman.PreviousPosition.RawX,
                shaman.PreviousPosition.RawZ));
            Vector2 centre = EntityInterpolation.Cells(before, now, moving, blend);

            MapMetrics metrics = world.Map.Metrics;
            var ground = new TerrainSampler(world.Map);
            double start = SpellRangeRing.SyncedStartAngleAt(seconds);
            long animClock = SpellRangeRing.AnimClockAt(seconds);
            for (int i = 0; i < SpellRangeRing.Dots; i++)
            {
                Vector2 cells = centre + SpellRangeRing.OffsetCells(range, start + (SpellRangeRing.AngleStep * i));
                WorldCoord point = metrics.Wrap(WorldCoord.FromUnits(Mathf.RoundToInt(cells.x * MapMetrics.UnitsPerCell),
                    Mathf.RoundToInt(cells.y * MapMetrics.UnitsPerCell)));
                _ring[i] = new RingDot { Point = point, Height = ground.HeightAt(point), Frame = SpellRangeRing.FrameOf(animClock, i), Cells = cells };
            }

            DotCount = SpellRangeRing.Dots;
            for (int i = 0; i < DotCount; i++)
            {
                ref RingDot dot = ref _ring[i];
                var drawn = new Vector3(dot.Cells.x, scale.HeightToUnits(dot.Height), dot.Cells.y);
                if (!projector.TryProject(frame.Bend(drawn), out Vector2 screen, out float depth))
                {
                    continue;
                }

                float x = Mathf.Round(screen.x);
                float y = Mathf.Round(screen.y);
                float pulled = Mathf.Max(depth - DepthPullCells, 0f);
                DrawnDots++;
                if (_shadow != null)
                {
                    _shadowMesh.Depth = pulled;
                    _shadowMesh.AddQuad(x - (ShadowOffsetX * pixelScale), y - (_shadow.height * pixelScale), x + ((_shadow.width - ShadowOffsetX) * pixelScale), y, FullUv, ShadowColour);
                }

                Texture2D sprite = _dots[dot.Frame];
                if (sprite != null)
                {
                    float half = sprite.width / 2 * pixelScale;
                    _dotMeshes[dot.Frame].Depth = pulled;
                    _dotMeshes[dot.Frame].AddQuad(x - half, y, x + (sprite.width * pixelScale) - half, y + (sprite.height * pixelScale), FullUv, Color.white);
                }
            }

            _shadowMesh.Draw(_camera, _overlay, _shadowProperties);
            for (int f = 0; f < _dotMeshes.Length; f++)
            {
                _dotMeshes[f].Draw(_camera, _overlay, _dotProperties[f]);
            }
        }

        /// <summary>Shows no ring this frame.</summary>
        public void Hide()
        {
            Begin();
            DotCount = 0;
            DrawnDots = 0;
        }

        /// <summary>Destroys the meshes and the depth-tested material (the textures belong to others).</summary>
        public void Dispose()
        {
            if (_overlay != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_overlay);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_overlay);
                }
            }

            _shadowMesh.Dispose();
            for (int f = 0; f < _dotMeshes.Length; f++)
            {
                _dotMeshes[f].Dispose();
            }
        }

        private void Begin()
        {
            _shadowMesh.Begin();
            for (int f = 0; f < _dotMeshes.Length; f++)
            {
                _dotMeshes[f].Begin();
            }
        }
    }
}
