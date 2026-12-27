using System;
using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The game's pointer (plan F6.7, F8 review; research SelectionAndOrders §8.1, §10): the 1.5's cyan arrow (POINT0-0
    /// sprite 14, or 15-21 numbered 2 … 8 while orders are chained) in place of the system's, and while followers are
    /// selected their count in golden digits <see cref="SelectionStyle.CursorCountOffsetPixels"/> right of the hot spot,
    /// followed after <see cref="SelectionStyle.CursorIconGapPixels"/> by the animated icon of the order under the pointer
    /// (<see cref="SelectionStyle.CursorOrders"/>; 12 frames a second, ping-pong when the row says so) and, when its target
    /// is invalid, the icon frozen under the "no" sign. What to draw comes from <see cref="CursorChooser"/>. Sprites are
    /// drawn at their own pixels times <see cref="Scale"/>; one small mesh per texture. No allocation per frame.
    /// </summary>
    public sealed class GameCursorView : IDisposable
    {
        private const int DigitSpacing = 1;
        private const int IconKinds = (int)CursorOrderIcon.Guard + 1;
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly Rect FullUv = new Rect(0f, 0f, 1f, 1f);

        private readonly Camera _camera;
        private readonly SelectionStyle _style;
        private readonly Material _material;
        private readonly Texture2D[] _textures;
        private readonly ScreenMesh[] _meshes;
        // One block per mesh: a RenderMesh call keeps its block until the camera renders, so a shared block would give
        // every sprite the last texture set this frame.
        private readonly MaterialPropertyBlock[] _properties;
        private readonly int[] _digits = new int[10];
        private readonly int _queueBase;
        private readonly int _queueCount;
        private readonly int _digitBase;
        private readonly int _invalidIndex;
        private readonly int[] _iconBase = new int[IconKinds];
        private readonly int[] _iconFrames = new int[IconKinds];
        private readonly bool[] _iconPingPong = new bool[IconKinds];
        private readonly Vector2[] _iconInvalidOffset = new Vector2[IconKinds];

        /// <summary>A cursor over <paramref name="camera"/> drawn with <paramref name="material"/> (Populous/ScreenOverlay).</summary>
        public GameCursorView(Camera camera, SelectionStyle style, Material material)
        {
            _camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            _style = style != null ? style : throw new ArgumentNullException(nameof(style));
            _material = material != null ? material : throw new ArgumentNullException(nameof(material));
            var textures = new System.Collections.Generic.List<Texture2D> { style.CursorArrow };
            _queueBase = textures.Count;
            _queueCount = style.CursorQueueArrows?.Length ?? 0;
            for (int i = 0; i < _queueCount; i++)
            {
                textures.Add(style.CursorQueueArrows[i]);
            }

            _digitBase = textures.Count;
            int digits = style.CursorDigits?.Length ?? 0;
            for (int i = 0; i < digits; i++)
            {
                textures.Add(style.CursorDigits[i]);
            }

            for (int kind = 1; kind < IconKinds; kind++)
            {
                CursorOrderStyle row = FindRow(style, (CursorOrderIcon)kind);
                Texture2D[] frames = row != null && row.Frames != null && row.Frames.Length > 0 ? row.Frames
                    : kind == (int)CursorOrderIcon.Move ? style.CursorMoveIcon : null;
                _iconBase[kind] = textures.Count;
                _iconFrames[kind] = frames?.Length ?? 0;
                _iconPingPong[kind] = row != null && row.PingPong;
                _iconInvalidOffset[kind] = row != null ? row.InvalidOffset : Vector2.zero;
                for (int i = 0; i < _iconFrames[kind]; i++)
                {
                    textures.Add(frames[i]);
                }
            }

            _invalidIndex = textures.Count;
            textures.Add(style.CursorInvalid);
            _textures = textures.ToArray();
            _meshes = new ScreenMesh[_textures.Length];
            _properties = new MaterialPropertyBlock[_textures.Length];
            for (int i = 0; i < _meshes.Length; i++)
            {
                _meshes[i] = new ScreenMesh("Cursor sprite " + i, 64);
                _properties[i] = new MaterialPropertyBlock();
                if (_textures[i] != null)
                {
                    _properties[i].SetTexture(MainTexId, _textures[i]);
                }
            }
        }

        /// <summary>Screen pixels per sprite pixel (<see cref="CursorSize.ScaleOf"/>).</summary>
        public int Scale { get; set; } = 1;

        /// <summary>True when the style asks for the game cursor and has its arrow.</summary>
        public bool IsActive => _style.GameCursor && _style.CursorArrow != null;

        /// <summary>True when <paramref name="style"/>'s cursor draws the selected count (the overlay then does not).</summary>
        public static bool DrawsCount(SelectionStyle style) =>
            style != null && style.GameCursor && style.CursorArrow != null && style.CursorDigits != null && style.CursorDigits.Length >= 10;

        /// <summary>
        /// Draws the pointer with its hot spot at <paramref name="pointer"/> (pixels, origin bottom left): the arrow of
        /// <paramref name="state"/>'s queue slot, and with <paramref name="selected"/> followers their count and the order
        /// icon; <paramref name="seconds"/> is real time (the icon's frames).
        /// </summary>
        public void Draw(Vector2 pointer, int selected, in CursorState state, double seconds)
        {
            if (!IsActive)
            {
                return;
            }

            _guiCount = 0;
            float scale = Scale;
            float top = Mathf.Round(pointer.y);
            float x = Mathf.Round(pointer.x);
            int arrow = state.QueueSlot > 0 && state.QueueSlot <= _queueCount && _textures[_queueBase + state.QueueSlot - 1] != null
                ? _queueBase + state.QueueSlot - 1
                : 0;
            Add(arrow, x, top, scale);
            if (selected > 0 && _style.ShowSelectedCount && DrawsCount(_style))
            {
                float countScale = Mathf.Max(1f, Mathf.Round(scale * Mathf.Max(_style.CursorCountScale, 0.1f)));
                float right = AddCount(selected, x + Mathf.Round(_style.CursorCountOffsetPixels * scale), top, countScale);
                int kind = (int)state.Icon;
                if (kind > 0 && kind < IconKinds && _iconFrames[kind] > 0)
                {
                    // The original stops the animation while the target is invalid (in the original: no frame step).
                    long step = state.Invalid ? 0 : (long)(seconds * Mathf.Max(_style.CursorIconFps, 0.01f));
                    int frame = CursorChooser.Frame(step, _iconFrames[kind], _iconPingPong[kind]);
                    float left = right + Mathf.Round(_style.CursorIconGapPixels * scale);
                    float iconTop = top + (Mathf.Max(_style.CursorIconTopRows, 0f) * scale);
                    Add(_iconBase[kind] + frame, left, iconTop, scale);
                    if (state.Invalid)
                    {
                        Vector2 offset = _iconInvalidOffset[kind];
                        Add(_invalidIndex, left + (offset.x * scale), iconTop - (offset.y * scale), scale);
                    }
                }
            }

            for (int i = 0; i < _meshes.Length; i++)
            {
                if (_meshes[i].VertexCount > 0 && _textures[i] != null)
                {
                    _meshes[i].Draw(_camera, _material, _properties[i]);
                }

                _meshes[i].Begin();
            }
        }

        /// <summary>Destroys the meshes (the material and the textures belong to the caller).</summary>
        public void Dispose()
        {
            for (int i = 0; i < _meshes.Length; i++)
            {
                _meshes[i].Dispose();
            }
        }

        /// <summary>The digits of <paramref name="value"/>, most significant first, into <paramref name="into"/>; returns how many.</summary>
        public static int DigitsOf(int value, int[] into)
        {
            int count = 0;
            do
            {
                into[count++] = value % 10;
                value /= 10;
            }
            while (value > 0 && count < into.Length);

            Array.Reverse(into, 0, count);
            return count;
        }

        // The count's digits from left, their tops at top; returns the right edge.
        private float AddCount(int value, float left, float top, float scale)
        {
            int count = DigitsOf(value, _digits);
            float x = left;
            for (int i = 0; i < count; i++)
            {
                int index = _digitBase + _digits[i];
                Texture2D texture = _textures[index];
                if (texture == null)
                {
                    continue;
                }

                Add(index, x, top, scale);
                x += (texture.width + DigitSpacing) * scale;
            }

            return x - (DigitSpacing * scale);
        }

        private static CursorOrderStyle FindRow(SelectionStyle style, CursorOrderIcon icon)
        {
            if (style.CursorOrders == null)
            {
                return null;
            }

            foreach (CursorOrderStyle row in style.CursorOrders)
            {
                if (row != null && row.Icon == icon)
                {
                    return row;
                }
            }

            return null;
        }

        // A sprite with its top-left pixel at (left, top).
        private void Add(int index, float left, float top, float scale)
        {
            Texture2D texture = _textures[index];
            if (texture == null)
            {
                return;
            }

            if (OnGui)
            {
                if (_guiCount < _gui.Length)
                {
                    // GUI y goes down: the quad's top edge is at screen y = top.
                    _gui[_guiCount++] = new GuiQuad
                    {
                        Texture = texture,
                        Rect = new Rect(left, Screen.height - top, texture.width * scale, texture.height * scale),
                    };
                }

                return;
            }

            _meshes[index].AddQuad(left, top - (texture.height * scale), left + (texture.width * scale), top, FullUv, Color.white);
        }

        /// <summary>
        /// Draws the pointer laid out by the last <see cref="Draw"/> with IMGUI, over everything OnGUI drew before it (the
        /// info popups and tooltips, plan F9.16): call last in OnGUI. Only with <see cref="OnGui"/>.
        /// </summary>
        public void DrawGui()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            for (int i = 0; i < _guiCount; i++)
            {
                GUI.DrawTexture(_gui[i].Rect, _gui[i].Texture);
            }
        }

        /// <summary>Forgets the pointer laid out for <see cref="DrawGui"/> (the system pointer shows).</summary>
        public void Hide() => _guiCount = 0;

        /// <summary>Draw the pointer with IMGUI (<see cref="DrawGui"/>) instead of as screen meshes, so it covers OnGUI's popups.</summary>
        public bool OnGui { get; set; }

        private readonly GuiQuad[] _gui = new GuiQuad[16];
        private int _guiCount;

        private struct GuiQuad
        {
            public Texture2D Texture;
            public Rect Rect;
        }
    }
}
