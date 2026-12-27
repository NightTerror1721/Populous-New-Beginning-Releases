using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// Draws the announcements over the 3D view in the HUD's live layer: the dim, the rings, the twinkle, the sparkle trails
    /// and sparkles, the building's faces and the spell icon, each between the director's last two steps
    /// (<see cref="AnnouncementDirector.Alpha"/>), so they move smoothly at any frame rate while keeping the original's 20
    /// steps a second. Advances the director with real time.
    /// </summary>
    public sealed class AnnouncementView : IHudPresenter, IDisposable
    {
        /// <summary>The dim: black at the 1.5's translucent alpha (0x55).</summary>
        public static readonly Color32 DimColour = new Color32(0, 0, 0, 0x55);

        public static readonly Color32 RingColour = new Color32(170, 200, 255, 255);

        private const float SparkleLift = 0.6875f; // top = y − h · 0xb0 / 256
        private const string AdditiveShader = "Populous/UI/Additive";
        private const int TintColours = 9;
        private const string DiscoverySuffix = "-discovery";

        // Both sparkle strips ("announce-sparkle-N", "announce-spark-N").
        private const string SparklePrefix = "announce-spark";

        private readonly AnnouncementDirector _director;
        private readonly IAnnounceArt _art;
        private readonly RectTransform _root;
        private readonly AnnounceQuadsGraphic _dim;
        private readonly AnnounceMeshGraphic _rings;
        private readonly AnnounceQuadsGraphic _twinkle;
        private readonly AnnounceQuadsGraphic _trails;
        private readonly AnnounceQuadsGraphic[] _sparkles = new AnnounceQuadsGraphic[2 * TintColours];
        private readonly AnnounceMeshGraphic _faces;
        private readonly AnnounceMeshGraphic _icon;
        private readonly Dictionary<string, StripSheet> _sheets = new Dictionary<string, StripSheet>();
        private readonly List<string> _dropped = new List<string>();
        private readonly List<(float Depth, int Face, float Light)> _order = new List<(float, int, float)>(256);
        private readonly Vector2[] _points = new Vector2[4];
        private readonly Vector3[] _scratch = new Vector3[4];
        private Material _additive;
        private HudContext _context;
        private double _lastTime = -1;
        private bool _drawn;

        /// <summary>A view of <paramref name="director"/> under <paramref name="live"/> (the HUD's live layer).</summary>
        public AnnouncementView(RectTransform live, AnnouncementDirector director, IAnnounceArt art)
        {
            _director = director ?? throw new ArgumentNullException(nameof(director));
            _art = art;
            var go = new GameObject("Announcements", typeof(RectTransform));
            go.transform.SetParent(live, false);
            _root = (RectTransform)go.transform;
            Stretch(_root);
            _dim = Create<AnnounceQuadsGraphic>("Dim");
            _rings = Create<AnnounceMeshGraphic>("Rings");
            _twinkle = Create<AnnounceQuadsGraphic>("Twinkle");
            _trails = Create<AnnounceQuadsGraphic>("Trails");
            for (int i = 0; i < _sparkles.Length; i++)
            {
                _sparkles[i] = Create<AnnounceQuadsGraphic>("Sparkles " + i);
            }

            _faces = Create<AnnounceMeshGraphic>("Building");
            _icon = Create<AnnounceMeshGraphic>("Spell icon");
        }

        /// <summary>The match is paused: nothing moves (still drawn).</summary>
        public Func<bool> Paused { get; set; }

        /// <summary>The HUD atlas name of a spell's panel icon (definition index), or null.</summary>
        public Func<int, string> SpellIcon { get; set; }

        /// <summary>The director.</summary>
        public AnnouncementDirector Director => _director;

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            _lastTime = -1;
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            double dt = _lastTime < 0 ? 0 : realTime - _lastTime;
            _lastTime = realTime;
            _director.Advance(dt, Paused != null && Paused());
            if (!_director.Visible)
            {
                if (_drawn)
                {
                    ClearAll();
                }

                return;
            }

            Draw(_director.Alpha);
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _director.Clear();
            ClearAll();
            DropSparkleSheets();
            _context = null;
        }

        // The sparkles' strips follow the match's tribe colours (plan F19.4.5): read again for the next match.
        private void DropSparkleSheets()
        {
            _dropped.Clear();
            foreach (KeyValuePair<string, StripSheet> entry in _sheets)
            {
                if (entry.Key.StartsWith(SparklePrefix, StringComparison.Ordinal))
                {
                    entry.Value?.Dispose();
                    _dropped.Add(entry.Key);
                }
            }

            foreach (string id in _dropped)
            {
                _sheets.Remove(id);
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (StripSheet sheet in _sheets.Values)
            {
                sheet?.Dispose();
            }

            _sheets.Clear();
            if (_additive != null)
            {
                UnityEngine.Object.Destroy(_additive);
            }
        }

        private T Create<T>(string name) where T : UnityEngine.UI.Graphic
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root, false);
            Stretch((RectTransform)go.transform);
            T graphic = go.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void ClearAll()
        {
            _dim.Begin();
            _dim.Commit();
            _rings.Begin();
            _rings.Commit();
            _twinkle.Begin();
            _twinkle.Commit();
            _trails.Begin();
            _trails.Commit();
            foreach (AnnounceQuadsGraphic g in _sparkles)
            {
                g.Begin();
                g.Commit();
            }

            _faces.Begin();
            _faces.Commit();
            _icon.Begin();
            _icon.Commit();
            _drawn = false;
        }

        private void Draw(float alpha)
        {
            _drawn = true;
            DrawDim();
            DrawRings(alpha);
            DrawTwinkle();
            DrawSparkles(alpha);
            DrawBuilding(alpha);
            DrawIcon(alpha);
        }

        private void DrawDim()
        {
            _dim.Begin();
            if (_director.Dim)
            {
                RectInt view = _director.Sparkles.View;
                _dim.Add(new Rect(view.x, view.y, view.width, view.height), new Vector4(0f, 0f, 1f, 1f), DimColour);
            }

            _dim.Commit();
        }

        private void DrawRings(float alpha)
        {
            _rings.Begin();
            ButtonRings rings = _director.ButtonRings;
            if (rings.Active)
            {
                if (_additive == null)
                {
                    Shader shader = Shader.Find(AdditiveShader);
                    _additive = shader != null ? new Material(shader) : null;
                    _rings.material = _additive;
                }

                Vector2 centre = rings.Centre;
                float phase = rings.Phase + (ButtonRings.WaveStep * alpha);
                ReadOnlySpan<int> radius = rings.Radius;
                ReadOnlySpan<int> intensity = rings.Intensity;
                for (int i = 0; i < radius.Length; i++)
                {
                    if (radius[i] == 0)
                    {
                        continue;
                    }

                    float r = radius[i] + (ButtonRings.PerStep * alpha);
                    if (r - ButtonRings.StartRadius >= ButtonRings.Reach)
                    {
                        continue;
                    }

                    Circle(centre, r, ButtonRings.Level(r, intensity[i], phase) / ButtonRings.Levels);
                }

                if (rings.CentreLevel > 0)
                {
                    Circle(centre, ButtonRings.StartRadius, rings.CentreLevel / (float)ButtonRings.Levels);
                }
            }

            _rings.Commit();
        }

        // A one-pixel circle of brightness b (0 … 1), as segments.
        private void Circle(Vector2 centre, float radius, float brightness)
        {
            if (brightness <= 0.01f)
            {
                return;
            }

            var tint = new Color32((byte)(RingColour.r * brightness), (byte)(RingColour.g * brightness), (byte)(RingColour.b * brightness), 255);
            int segments = Mathf.Clamp((int)radius, 12, 48);
            float inner = Mathf.Max(0f, radius - 0.5f), outer = radius + 0.5f;
            Vector2 uv = new Vector2(0.5f, 0.5f);
            for (int s = 0; s < segments; s++)
            {
                float a0 = s * Mathf.PI * 2f / segments, a1 = (s + 1) * Mathf.PI * 2f / segments;
                var d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                _rings.Quad(centre + (d0 * inner), centre + (d0 * outer), centre + (d1 * outer), centre + (d1 * inner), uv, uv, uv, uv, tint);
            }
        }

        private void DrawTwinkle()
        {
            _twinkle.Begin();
            AnnounceTwinkle twinkle = _director.Twinkle;
            StripSheet sheet = Sheet(AnnounceStrips.Sparkle(0), AnnounceStrips.OldSparkle);
            if (twinkle.Active && sheet != null)
            {
                _twinkle.Atlas = sheet.Texture;
                Vector2 at = twinkle.Position;
                _twinkle.Add(SparkleRect(at, sheet.FrameSize), sheet.Uv(twinkle.Frame), Color.white);
            }

            _twinkle.Commit();
        }

        private void DrawSparkles(float alpha)
        {
            _trails.Begin();
            foreach (AnnounceQuadsGraphic g in _sparkles)
            {
                g.Begin();
            }

            SparkleSequence a = _director.Sparkles;
            if (a.Active)
            {
                StripSheet trail = Sheet(AnnounceStrips.Trail, AnnounceStrips.OldTrail);
                if (trail != null)
                {
                    _trails.Atlas = trail.Texture;
                    IReadOnlyList<SparkleTrail> trails = a.Trails;
                    for (int k = 0; k < trails.Count; k++)
                    {
                        SparkleTrail t = trails[k];
                        Vector4 uv = trail.Uv(t.Age);
                        for (int i = 0; i < t.Count; i++)
                        {
                            Vector2 at = Vector2.Lerp(t.Previous[i], t.Position[i], alpha);
                            Vector2Int size = trail.FrameSize;
                            _trails.Add(new Rect(at.x - (size.x / 2), at.y - (size.y / 2), size.x, size.y), uv, Color.white);
                        }
                    }
                }

                ReadOnlySpan<Sparkle> sparkles = a.Sparkles;
                for (int i = 0; i < sparkles.Length; i++)
                {
                    Sparkle s = sparkles[i];
                    if (!s.Alive)
                    {
                        continue;
                    }

                    int colour = Mathf.Clamp(s.Colour, 0, TintColours - 1);
                    int slot = (s.Sprite == SparkleSprite.Big ? TintColours : 0) + colour;
                    StripSheet sheet = SparkleSheet(s.Sprite, colour);
                    if (sheet == null)
                    {
                        continue;
                    }

                    AnnounceQuadsGraphic g = _sparkles[slot];
                    g.Atlas = sheet.Texture;
                    g.Add(SparkleRect(Vector2.Lerp(s.Previous, s.Position, alpha), sheet.FrameSize), sheet.Uv(s.Frame), Color.white);
                }
            }

            _trails.Commit();
            foreach (AnnounceQuadsGraphic g in _sparkles)
            {
                g.Commit();
            }
        }

        private StripSheet SparkleSheet(SparkleSprite sprite, int colour)
        {
            bool big = sprite == SparkleSprite.Big;
            string id = big ? AnnounceStrips.Sparkle(colour) : AnnounceStrips.SmallSparkle(colour);
            return Sheet(id, null) ?? Sheet(big ? AnnounceStrips.Sparkle(0) : AnnounceStrips.SmallSparkle(0),
                big ? AnnounceStrips.OldSparkle : AnnounceStrips.OldSmallSparkle);
        }

        private static Rect SparkleRect(Vector2 at, Vector2Int size) =>
            new Rect(at.x - (size.x / 2), at.y - (size.y * SparkleLift), size.x, size.y);

        private StripSheet Sheet(string id, string fallback)
        {
            if (_sheets.TryGetValue(id, out StripSheet sheet))
            {
                return sheet ?? (fallback != null ? Sheet(fallback, null) : null);
            }

            sheet = _art != null && _art.TryStrip(id, out IReadOnlyList<Texture2D> frames) ? StripSheet.Build(frames) : null;
            _sheets[id] = sheet;
            return sheet ?? (fallback != null ? Sheet(fallback, null) : null);
        }

        private void DrawBuilding(float alpha)
        {
            _faces.Begin();
            BuildingSequence b = _director.Building;
            AnnounceModel model = b.Model;
            if (b.Active && model.FaceCount > 0)
            {
                _faces.Texture = model.Texture;
                BuildingPose from = b.PreviousPose, to = b.Pose;
                var pose = new BuildingPose
                {
                    Distance = Mathf.Lerp(from.Distance, to.Distance, alpha),
                    Spin = LerpAngle(from.Spin, to.Spin, alpha),
                    Pitch = Mathf.Lerp(from.Pitch, to.Pitch, alpha),
                    Position = Vector2.Lerp(from.Position, to.Position, alpha),
                    Whole = to.Whole,
                };
                ReadOnlySpan<BuildingFace> faces = b.Faces;
                ReadOnlySpan<BuildingFace> previous = b.PreviousFaces;
                Vector2 button = b.Button;
                _order.Clear();
                for (int i = 0; i < faces.Length; i++)
                {
                    BuildingFace f = Lerp(previous[i], faces[i], alpha);
                    if (BuildingProjection.Project(model, i, in f, in pose, button, _points, _scratch, out float depth, out float light))
                    {
                        _order.Add((depth, i, light));
                    }
                }

                _order.Sort((x, y) => y.Depth.CompareTo(x.Depth)); // far first, as the painter's buckets
                foreach (var (_, face, light) in _order)
                {
                    BuildingFace f = Lerp(previous[face], faces[face], alpha);
                    BuildingProjection.Project(model, face, in f, in pose, button, _points, _scratch, out _, out _);
                    byte level = (byte)(255 * light);
                    var tint = new Color32(level, level, level, 255);
                    int first = model.FaceStarts[face];
                    if (model.CornerCount(face) >= 4)
                    {
                        _faces.Quad(_points[0], _points[1], _points[2], _points[3], model.Uvs[first], model.Uvs[first + 1], model.Uvs[first + 2],
                            model.Uvs[first + 3], tint);
                    }
                    else
                    {
                        _faces.Triangle(_points[0], _points[1], _points[2], model.Uvs[first], model.Uvs[first + 1], model.Uvs[first + 2], tint);
                    }
                }
            }

            _faces.Commit();
        }

        private static BuildingFace Lerp(in BuildingFace a, in BuildingFace b, float t)
        {
            if (a.Flags != b.Flags || t >= 1f)
            {
                return b; // a face that just left jumps to its flight
            }

            BuildingFace f = b;
            f.Offset = (int)Mathf.Lerp(a.Offset, b.Offset, t);
            f.A1 = (int)LerpAngle(a.A1, b.A1, t);
            f.A2 = (int)LerpAngle(a.A2, b.A2, t);
            f.A3 = (int)LerpAngle(a.A3, b.A3, t);
            f.Spin = (int)LerpAngle(a.Spin, b.Spin, t);
            return f;
        }

        private static float LerpAngle(float a, float b, float t)
        {
            float d = Mathf.Repeat(b - a + 1024f, 2048f) - 1024f;
            return a + (d * t);
        }

        private void DrawIcon(float alpha)
        {
            _icon.Begin();
            SpellIconSequence s = _director.SpellIcon;
            HudAtlasLookup(s, out string name);
            if (name != null && _context?.Atlas != null && !_context.Atlas.Has(name) && name.EndsWith(DiscoverySuffix, StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - DiscoverySuffix.Length) + "-available"; // until the HUD sprites are imported again
            }

            if (s.Active && s.Visible && name != null && _context?.Atlas != null && _context.Atlas.Has(name))
            {
                Rendering.HudAtlas atlas = _context.Atlas;
                _icon.Texture = atlas.Texture;
                Vector2 size = atlas.SizeOf(name) * (SpellIconSequence.PixelBlock * Mathf.Lerp(s.PreviousScale, s.Scale, alpha) / 256f);
                Vector2 centre = Vector2.Lerp(s.Previous, s.Position, alpha);
                float angle = LerpAngle(s.PreviousAngle, s.Angle, alpha) * BuildingProjection.StepToRadians;
                float c = Mathf.Cos(angle), sn = Mathf.Sin(angle);
                Vector2 Corner(float x, float y) => centre + new Vector2((c * x) - (sn * y), (c * y) + (sn * x));
                float hx = size.x / 2f, hy = size.y / 2f;
                Vector4 uv = atlas.Uv(name);
                _icon.Quad(Corner(-hx, -hy), Corner(hx, -hy), Corner(hx, hy), Corner(-hx, hy), new Vector2(uv.x, uv.w), new Vector2(uv.z, uv.w),
                    new Vector2(uv.z, uv.y), new Vector2(uv.x, uv.y), Color.white);
            }

            _icon.Commit();
        }

        private void HudAtlasLookup(SpellIconSequence s, out string name) => name = s.Active && SpellIcon != null ? SpellIcon(s.Spell) : null;
    }
}
