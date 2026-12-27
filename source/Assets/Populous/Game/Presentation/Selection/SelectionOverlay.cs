using System;
using Populous.Core.Identity;
using Populous.Presentation.Entities;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Selection;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// What the selection draws over the scene in screen space (plan F6.3, F6.7): the hover brackets, the marks of the selected
    /// own followers, the group numbers over the members, the destination sparkles and the selected count by the pointer. The
    /// brackets are the original's (answer 2): four corners of two arms each around the person's sprite, 6 pixels long and 2
    /// thick at 480 lines, in the person's tribe colour as the 1.5 draws them (or the style's colour). Each frame the scene
    /// adds the shapes it wants, then calls <see cref="Draw"/> once after the camera moved; the shapes are then forgotten. Flat
    /// shapes go in one mesh, sprite marks in one mesh per texture. No allocation per frame.
    /// </summary>
    public sealed class SelectionOverlay : IDisposable
    {
        private const int FlatCapacity = 32768;
        private const int SpriteCapacity = 4096;
        private const int StarPoints = 5;
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ZTestId = Shader.PropertyToID("_ZTest");
        private static readonly Rect FullUv = new Rect(0f, 0f, 1f, 1f);

        private readonly Camera _camera;
        private readonly SelectionStyle _style;
        private readonly Material _material;
        private readonly ScreenMesh _flat = new ScreenMesh("Selection overlay", FlatCapacity);
        private readonly ScreenMesh _stars = new ScreenMesh("Selection stars", SpriteCapacity);
        private readonly ScreenMesh _marks = new ScreenMesh("Selection marks", FlatCapacity);
        private readonly Material _markMaterial;
        private readonly MaterialPropertyBlock _starProperties = new MaterialPropertyBlock();
        private ScreenMesh[] _sparkleMeshes = Array.Empty<ScreenMesh>();
        private MaterialPropertyBlock[] _sparkleProperties = Array.Empty<MaterialPropertyBlock>();
        private bool _hasHover;
        private ScreenRect _hover;
        private Color32 _hoverColour;
        private int _pulseLevel = SelectionPulse.Full;
        private double _clock;
        private EntityId _hoverUnit;
        private readonly ClickFlash _flash = new ClickFlash();

        /// <summary>An overlay over <paramref name="camera"/>'s view, drawn with <paramref name="material"/> (Populous/ScreenOverlay).</summary>
        public SelectionOverlay(Camera camera, SelectionStyle style, Material material)
        {
            _camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            _style = style != null ? style : throw new ArgumentNullException(nameof(style));
            _material = material != null ? material : throw new ArgumentNullException(nameof(material));
            // The marks over people sit at their depth and are hidden by what is in front (a hill, the planet's curve).
            _markMaterial = new Material(material) { name = material.name + " (depth tested)", hideFlags = HideFlags.DontSave };
            _markMaterial.SetFloat(ZTestId, (float)UnityEngine.Rendering.CompareFunction.LessEqual);
        }

        /// <summary>How much nearer than the person his marks are placed (a fraction of his depth), so his own sprite and the ground under his feet do not hide them.</summary>
        public const float MarkDepthScale = 0.97f;

        /// <summary>True while the brackets are shown.</summary>
        public bool HasHover => _hasHover;

        /// <summary>The style the overlay draws with.</summary>
        public SelectionStyle Style => _style;

        /// <summary>Selected marks added since the last <see cref="Draw"/> (tests and the debug panel).</summary>
        public int MarkCount { get; private set; }

        /// <summary>Group numbers added since the last <see cref="Draw"/>.</summary>
        public int NumberCount { get; private set; }

        /// <summary>Flat vertices waiting for the next <see cref="Draw"/> (tests).</summary>
        public int FlatVertexCount => _flat.VertexCount;

        /// <summary>Vertices of the marks over people waiting for the next <see cref="Draw"/> (tests).</summary>
        public int MarkVertexCount => _marks.VertexCount;

        /// <summary>
        /// Shows the brackets around <paramref name="pick"/>'s rectangle; <paramref name="ownerColour"/> is used when the style
        /// asks for it. Nothing is shown for an empty pick.
        /// </summary>
        public void SetHover(in PickResult pick, Color ownerColour)
        {
            _hasHover = pick.HasUnit;
            _hover = pick.Rect;
            _hoverUnit = pick.Unit;
            _hoverColour = _style.HoverInOwnerColour ? ownerColour : _style.HoverColour;
        }

        /// <summary>Real time now, for the pulse of the brackets (<see cref="SelectionPulse"/>).</summary>
        public void SetClock(double seconds)
        {
            _clock = seconds;
            _pulseLevel = _style.Pulse ? SelectionPulse.Level(seconds) : SelectionPulse.Full;
        }

        /// <summary>
        /// The person just clicked: while hovered, his brackets are thicker and steady white for
        /// <see cref="SelectionStyle.ClickFlashTicks"/> ticks of the animation clock from the last <see cref="SetClock"/>.
        /// </summary>
        public void FlashClicked(EntityId unit) => _flash.Start(unit, _clock, _style.ClickFlashTicks);

        /// <summary>True while the hovered person's brackets flash.</summary>
        public bool IsFlashing => _hasHover && _flash.IsOn(_hoverUnit, _clock);

        /// <summary>The pulse's intensity this frame (0 … 15).</summary>
        public int PulseLevel => _pulseLevel;

        /// <summary>Hides the brackets.</summary>
        public void ClearHover() => _hasHover = false;

        /// <summary>
        /// The marks over <paramref name="tribe"/>'s followers drawn this frame (plan F6.7): the selected mark on each
        /// selected one and, for the groups in <paramref name="shownGroups"/>, the numbers of every group he belongs to, side
        /// by side above the head (above the mark when he is selected), in <paramref name="tribeColour"/> over the style's
        /// shadow. Walks the active views once.
        /// </summary>
        public void AddMarks(EntityViewRegistry views, in ScreenProjector projector, TribeId tribe, CommandGroupMask shownGroups,
            Color tribeColour)
        {
            IWorldView world = views?.World;
            if (world == null || tribe.IsNeutral)
            {
                return;
            }

            bool numbers = _style.ShowGroupNumbers && !shownGroups.IsEmpty;
            float lines = _camera.pixelHeight;
            float markSize = _style.SelectedTexture != null
                ? _style.SelectedTexture.height * SelectionStyle.Scaled(1f, lines)
                : SelectionStyle.Scaled(_style.SelectedMarkPixels, lines);
            float gap = SelectionStyle.Scaled(_style.MarkGapPixels, lines);
            float pixel = SelectionStyle.Scaled(_style.DigitPixel, lines);
            Color32 digitColour = tribeColour;
            Color32 shadow = _style.GroupNumberShadow;
            EntityPoolView<UnitData> units = world.Entities.Units;
            int count = views.ActiveViewsOf(EntityKind.Unit);
            for (int i = 0; i < count; i++)
            {
                IEntityPresenter view = views.ActiveView(EntityKind.Unit, i);
                if (!(view is IScreenPickable pickable) || !units.TryRead(view.Id, out int slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (unit.Owner != tribe || unit.InBuilding)
                {
                    continue; // no marks over people inside a building (shown or not); riders have them (F12)
                }

                // A member of a shown group shows every group he belongs to, not only the shown one.
                CommandGroupMask groups = (unit.Groups.Bits & shownGroups.Bits) != 0 ? unit.Groups : CommandGroupMask.None;
                bool marked = unit.Selected && _style.SelectedMark != SelectedMarkKind.None;
                if ((!marked && (!numbers || groups.IsEmpty)) || !pickable.TryGetScreenRect(projector, out ScreenRect rect))
                {
                    continue;
                }

                _marks.Depth = rect.Depth * MarkDepthScale;
                _stars.Depth = _marks.Depth;
                float above = rect.YMax + gap;
                if (marked)
                {
                    AddSelectedMark(rect, above, markSize);
                    above += _style.SelectedMark == SelectedMarkKind.Star ? markSize + gap : gap;
                    MarkCount++;
                }

                if (numbers && !groups.IsEmpty)
                {
                    AddGroupNumbers(groups, (rect.XMin + rect.XMax) * 0.5f, above, pixel, digitColour, shadow);
                }
            }
        }

        /// <summary>A square dot of <paramref name="pixels"/> at <paramref name="screen"/> (debug overlays).</summary>
        public void AddDot(Vector2 screen, float pixels, Color32 colour)
        {
            float half = pixels * 0.5f;
            _flat.AddRect(screen.x - half, screen.y - half, screen.x + half, screen.y + half, colour);
        }

        /// <summary>A line <paramref name="pixels"/> thick from <paramref name="a"/> to <paramref name="b"/> (debug overlays).</summary>
        public void AddLine(Vector2 a, Vector2 b, float pixels, Color32 colour)
        {
            Vector2 d = b - a;
            float length = d.magnitude;
            if (length < 0.01f)
            {
                return;
            }

            Vector2 n = new Vector2(-d.y, d.x) * (pixels * 0.5f / length);
            int i0 = _flat.AddVertex(a + n, Vector2.zero, colour);
            int i1 = _flat.AddVertex(a - n, Vector2.zero, colour);
            int i2 = _flat.AddVertex(b - n, Vector2.zero, colour);
            int i3 = _flat.AddVertex(b + n, Vector2.zero, colour);
            _flat.AddTriangle(i0, i1, i2);
            _flat.AddTriangle(i0, i2, i3);
        }

        /// <summary>
        /// A destination sparkle centred on <paramref name="screen"/>, <paramref name="age"/> of the way through its life (0 …
        /// 1): a frame of the style's sprites, or a drawn four-pointed twinkle that grows and fades.
        /// </summary>
        public void AddSparkle(Vector2 screen, float age)
        {
            age = Mathf.Clamp01(age);
            float lines = _camera.pixelHeight;
            float size = SelectionStyle.Scaled(_style.DestinationPixels, lines);
            Color colour = _style.DestinationColour;
            Texture2D[] frames = _style.DestinationFrames;
            if (frames != null && frames.Length > 0)
            {
                // One sprite a game turn from the start, as the effect's animation (it dies after DestinationSeconds).
                int frame = Mathf.Min((int)(age * _style.DestinationSeconds * Mathf.Max(_style.DestinationFps, 0.01f)), frames.Length - 1);
                if (frames[frame] != null)
                {
                    // The frame fills a square of DestinationPixels (the original draws the effect in the world, scaled
                    // with the distance, so its own pixel size is no guide on screen).
                    float half = size * 0.5f;
                    SparkleMesh(frame).AddQuad(screen.x - half, screen.y - half, screen.x + half, screen.y + half, FullUv, colour);
                    return;
                }
            }

            // The drawn twinkle: grows to full size in the first third, then fades.
            float grow = Mathf.Clamp01(age * 3f);
            colour.a *= 1f - (age * age);
            float arm = size * 0.5f * (0.4f + (0.6f * grow));
            float waist = Mathf.Max(1f, arm * 0.22f);
            AddTwinkle(_flat, screen, arm, waist, colour);
        }

        /// <summary>
        /// The selected count <paramref name="count"/> next to the pointer at <paramref name="pointer"/> in the drawn digits
        /// (nothing for 0, nor when the game cursor draws it with its own sprites).
        /// </summary>
        public void AddSelectedCount(Vector2 pointer, int count)
        {
            if (!_style.ShowSelectedCount || count <= 0 || GameCursorView.DrawsCount(_style))
            {
                return;
            }

            float lines = _camera.pixelHeight;
            float pixel = SelectionStyle.Scaled(_style.DigitPixel, lines) * 2f;
            DigitFont.AddNumber(_flat, count, pointer.x + (pixel * 6f), pointer.y - (pixel * 9f), pixel, _style.CountColour,
                _style.GroupNumberShadow);
        }

        /// <summary>
        /// The number of orders waiting in the selection's queues, <paramref name="queued"/>, centred above
        /// <paramref name="screen"/> in the group-number digits (plan F8.3; nothing for 0).
        /// </summary>
        public void AddQueueNumber(Vector2 screen, int queued)
        {
            if (queued <= 0)
            {
                return;
            }

            float lines = _camera.pixelHeight;
            float pixel = SelectionStyle.Scaled(_style.DigitPixel, lines) * 2f;
            float digits = queued >= 10 ? 2f : 1f;
            DigitFont.AddNumber(_flat, queued, screen.x - (DigitFont.Advance(pixel) * digits * 0.5f), screen.y + (pixel * 12f), pixel,
                _style.CountColour, _style.GroupNumberShadow);
            NumberCount++;
        }

        /// <summary>Draws this frame's overlay, then forgets its shapes.</summary>
        public void Draw()
        {
            if (_hasHover)
            {
                float lines = _camera.pixelHeight;
                // The clicked person: the hover colour at full strength, thick on even ticks of the animation clock and normal
                // on odd ones, so it flickers.
                bool flash = IsFlashing;
                Color32 colour = _hoverColour;
                if (!flash)
                {
                    colour.a = (byte)Mathf.RoundToInt(colour.a * SelectionPulse.Alpha(_pulseLevel));
                }

                bool thick = flash && ClickFlash.EvenTick(_clock);
                float thickness = thick ? _style.ClickFlashThicknessPixels : _style.HoverThicknessPixels;
                AddBrackets(_flat, _hover, SelectionStyle.Scaled(_style.HoverArmPixels, lines), SelectionStyle.Scaled(thickness, lines), colour);
            }

            _marks.Draw(_camera, _markMaterial);
            if (_style.SelectedTexture != null && _stars.VertexCount > 0)
            {
                _starProperties.SetTexture(MainTexId, _style.SelectedTexture);
                _stars.Draw(_camera, _markMaterial, _starProperties);
            }

            _flat.Draw(_camera, _material);

            Texture2D[] frames = _style.DestinationFrames;
            for (int i = 0; i < _sparkleMeshes.Length; i++)
            {
                if (_sparkleMeshes[i].VertexCount > 0 && frames != null && i < frames.Length && frames[i] != null)
                {
                    _sparkleProperties[i].SetTexture(MainTexId, frames[i]);
                    _sparkleMeshes[i].Draw(_camera, _material, _sparkleProperties[i]);
                }

                _sparkleMeshes[i].Begin();
            }

            _flat.Begin();
            _stars.Begin();
            _marks.Begin();
            MarkCount = 0;
            NumberCount = 0;
        }

        /// <summary>
        /// The four corner brackets around <paramref name="rect"/>, drawn just outside it: each corner is a horizontal and a
        /// vertical arm of <paramref name="arm"/> pixels, <paramref name="thickness"/> thick (8 rectangles).
        /// </summary>
        public static void AddBrackets(ScreenMesh mesh, in ScreenRect rect, float arm, float thickness, Color32 colour)
        {
            float left = rect.XMin - thickness;
            float right = rect.XMax + thickness;
            float bottom = rect.YMin - thickness;
            float top = rect.YMax + thickness;
            // Arms never longer than half a side, so small people keep four distinct corners.
            float armX = Mathf.Min(arm, (right - left) * 0.5f);
            float armY = Mathf.Min(arm, (top - bottom) * 0.5f);

            mesh.AddRect(left, bottom, left + armX, bottom + thickness, colour);
            mesh.AddRect(left, bottom, left + thickness, bottom + armY, colour);
            mesh.AddRect(right - armX, bottom, right, bottom + thickness, colour);
            mesh.AddRect(right - thickness, bottom, right, bottom + armY, colour);
            mesh.AddRect(left, top - thickness, left + armX, top, colour);
            mesh.AddRect(left, top - armY, left + thickness, top, colour);
            mesh.AddRect(right - armX, top - thickness, right, top, colour);
            mesh.AddRect(right - thickness, top - armY, right, top, colour);
        }

        /// <summary>A filled five-pointed star of outer radius <paramref name="radius"/> (10 triangles), point up.</summary>
        public static void AddStar(ScreenMesh mesh, Vector2 centre, float radius, Color32 colour)
        {
            int middle = mesh.AddVertex(centre, new Vector2(0.5f, 0.5f), colour);
            int first = -1;
            int previous = -1;
            for (int i = 0; i < StarPoints * 2; i++)
            {
                float r = (i & 1) == 0 ? radius : radius * 0.45f;
                float angle = (Mathf.PI * 0.5f) + (i * Mathf.PI / StarPoints);
                int vertex = mesh.AddVertex(centre + new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r), new Vector2(0.5f, 0.5f),
                    colour);
                if (previous >= 0)
                {
                    mesh.AddTriangle(middle, previous, vertex);
                }
                else
                {
                    first = vertex;
                }

                previous = vertex;
            }

            mesh.AddTriangle(middle, previous, first);
        }

        /// <summary>Destroys the meshes (the material belongs to the caller).</summary>
        public void Dispose()
        {
            _flat.Dispose();
            _stars.Dispose();
            _marks.Dispose();
            if (_markMaterial != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_markMaterial);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_markMaterial);
                }
            }
            for (int i = 0; i < _sparkleMeshes.Length; i++)
            {
                _sparkleMeshes[i].Dispose();
            }
        }

        private void AddSelectedMark(in ScreenRect rect, float bottom, float size)
        {
            if (_style.SelectedMark == SelectedMarkKind.Brackets)
            {
                float lines = _camera.pixelHeight;
                AddBrackets(_marks, rect, SelectionStyle.Scaled(_style.HoverArmPixels, lines), SelectionStyle.Scaled(_style.HoverThicknessPixels, lines),
                    _style.SelectedColour);
                return;
            }

            float centreX = (rect.XMin + rect.XMax) * 0.5f;
            Texture2D texture = _style.SelectedTexture;
            if (texture != null)
            {
                // The sprite at its own proportions (its height is the mark's size: the sprite's pixels, scaled).
                float width = size * texture.width / Mathf.Max(texture.height, 1);
                _stars.AddQuad(centreX - (width * 0.5f), bottom, centreX + (width * 0.5f), bottom + size, FullUv, Color.white);
                return;
            }

            AddStar(_marks, new Vector2(centreX, bottom + (size * 0.5f)), size * 0.5f, _style.SelectedColour);
        }

        private void AddGroupNumbers(CommandGroupMask groups, float centreX, float bottom, float pixel, Color32 colour, Color32 shadow)
        {
            int digits = 0;
            for (int group = 1; group <= CommandGroupMask.MaxGroups; group++)
            {
                digits += groups.Contains(group) ? 1 : 0;
            }

            float advance = DigitFont.Advance(pixel);
            float x = centreX - (((digits * advance) - pixel) * 0.5f);
            for (int group = 1; group <= CommandGroupMask.MaxGroups; group++)
            {
                if (!groups.Contains(group))
                {
                    continue;
                }

                // The key's digit: groups 1 … 9 on keys 1 … 9, group 10 on key 0.
                DigitFont.AddShadowedDigit(_marks, group % 10, x, bottom + pixel, pixel, colour, shadow);
                x += advance;
                NumberCount++;
            }
        }

        private static void AddTwinkle(ScreenMesh mesh, Vector2 centre, float arm, float waist, Color32 colour)
        {
            int middle = mesh.AddVertex(centre, new Vector2(0.5f, 0.5f), colour);
            Color32 tip = colour;
            tip.a = 0;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * 0.5f;
                var along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var across = new Vector2(-along.y, along.x);
                int point = mesh.AddVertex(centre + (along * arm), new Vector2(0.5f, 0.5f), tip);
                int left = mesh.AddVertex(centre + (across * waist), new Vector2(0.5f, 0.5f), colour);
                int right = mesh.AddVertex(centre - (across * waist), new Vector2(0.5f, 0.5f), colour);
                mesh.AddTriangle(middle, left, point);
                mesh.AddTriangle(middle, point, right);
            }
        }

        private ScreenMesh SparkleMesh(int frame)
        {
            if (frame >= _sparkleMeshes.Length)
            {
                int old = _sparkleMeshes.Length;
                Array.Resize(ref _sparkleMeshes, frame + 1);
                Array.Resize(ref _sparkleProperties, frame + 1);
                for (int i = old; i <= frame; i++)
                {
                    _sparkleMeshes[i] = new ScreenMesh("Destination sparkle " + i, 64);
                    _sparkleProperties[i] = new MaterialPropertyBlock();
                }
            }

            return _sparkleMeshes[frame];
        }
    }
}
