using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Ui;
using Populous.Simulation.Messages;
using Populous.UI.Hud;
using Populous.UI.Hud.Rendering;
using Populous.UI.Text;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Messages
{
    /// <summary>
    /// The message icons' stack: right of the panel, 32 px wide, bottom-up, the oldest at the bottom; each icon the small frame
    /// with its tribe's colour bar along the bottom (none without a tribe), its sprite (the spell's icon or a letter for some
    /// kinds) centred and the place marker (177) at the top right when it has a place. One mesh on the messages canvas, rebuilt
    /// only while icons fall or the hover changes (D20).
    /// </summary>
    public sealed class MessagePresenter : IHudPresenter
    {
        /// <summary>Tribe fills when none are given (5–8 the 1.5's extra tribes).</summary>
        public static readonly Color32[] DefaultTribeColours = (Color32[])Populous.UI.Theme.HudTribeColours.Classic.Clone();

        private readonly RectTransform _layer;
        private readonly MessageStack _stack = new MessageStack();
        private readonly List<TextMeshProUGUI> _letters = new List<TextMeshProUGUI>();
        private HudContext _context;
        private RectTransform _root;
        private MessageStackGraphic _graphic;
        private double _lastTime = -1;
        private int _hovered;
        private int _shownHovered = -1;
        private int _open;
        private int _shownOpen = -1;
        private float _shownLeft = -1f;
        private bool _dirty = true;
        private TribeColourSource _barColour;
        private int _heardCreated;
        private int _heardBounced;

        /// <summary>A stack on <paramref name="layer"/> (HudRoot.Layer(HudLayer.Messages)).</summary>
        public MessagePresenter(RectTransform layer)
        {
            _layer = layer;
        }

        /// <summary>The queue shown (null: nothing).</summary>
        public MessageQueue Queue { get; set; }

        /// <summary>Tribe colours by index 0 … 7 when <see cref="BarColour"/> gives none.</summary>
        public Color32[] TribeColours { get; set; } = DefaultTribeColours;

        /// <summary>
        /// The bar's colour of a tribe index (the scanner circle's: App binds the scanner's); null or false:
        /// <see cref="TribeColours"/>.
        /// </summary>
        public TribeColourSource BarColour
        {
            get => _barColour;
            set
            {
                _barColour = value;
                _dirty = true; // icons already shown take the new colours
            }
        }

        /// <summary>The falling icons.</summary>
        public MessageStack Stack => _stack;

        /// <summary>The message whose box is open (its icon is highlighted), 0 none.</summary>
        public int Open
        {
            get => _open;
            set => _open = value;
        }

        /// <summary>The graphic (tests).</summary>
        public MessageStackGraphic Graphic => _graphic;

        /// <summary>The stack's left edge, virtual px (the panel's right edge).</summary>
        public float Left => _context != null && _context.Scale != null ? _context.Gate.PanelRight / Mathf.Max(0.01f, _context.Scale.Scale) : 0f;

        /// <summary>The HUD's scale (virtual px to screen px), 1 when unbound.</summary>
        public float ScaleOrOne => _context != null && _context.Scale != null ? _context.Scale.Scale : 1f;

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            if (_root == null)
            {
                var go = new GameObject("Messages", typeof(RectTransform));
                go.transform.SetParent(_layer, false);
                _root = (RectTransform)go.transform;
                _root.anchorMin = Vector2.zero;
                _root.anchorMax = Vector2.zero;
                _root.pivot = Vector2.zero;
                _graphic = go.AddComponent<MessageStackGraphic>();
                _graphic.raycastTarget = false;
            }

            _graphic.Use(context.Atlas);
            _graphic.Presenter = this;
            _dirty = true;
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            if (_root == null)
            {
                return;
            }

            float dt = _lastTime < 0 ? 0f : (float)Math.Max(0.0, realTime - _lastTime);
            _lastTime = realTime;
            bool changed = _stack.Update(Queue, dt);
            Sound(_stack.Created, ref _heardCreated, Populous.Data.Audio.UiSound.MessageCreate);
            Sound(_stack.Bounced, ref _heardBounced, Populous.Data.Audio.UiSound.MessageBounce);
            float left = Left;
            if (left != _shownLeft)
            {
                _shownLeft = left;
                changed = true;
            }

            if (_hovered != _shownHovered || _open != _shownOpen)
            {
                _shownHovered = _hovered;
                _shownOpen = _open;
                changed = true;
            }

            if (!changed && !_dirty)
            {
                return;
            }

            _dirty = false;
            float top = MessageStack.Top;
            for (int i = 0; i < _stack.Count; i++)
            {
                top = Math.Max(top, _stack[i].Bottom + _stack[i].Height);
            }

            _root.anchoredPosition = new Vector2(left, 0f);
            _root.sizeDelta = new Vector2(MessageStack.Width, top);
            _graphic.SetVerticesDirty();
            PlaceLetters(top);
        }

        /// <summary>Shows <see cref="Queue"/> as just loaded: every icon at rest, no drop or bounce sound (E5).</summary>
        public void Settle()
        {
            _stack.Settle(Queue);
            _heardCreated = _stack.Created;
            _heardBounced = _stack.Bounced;
            _dirty = true;
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            _graphic?.Use(null);
        }

        // One sound per new count (the director's de-dupe keeps a burst to one).
        private void Sound(int count, ref int heard, Populous.Data.Audio.UiSound sound)
        {
            if (count != heard)
            {
                heard = count;
                _context?.Sounds.Play(sound);
            }
        }

        /// <summary>The message under <paramref name="screen"/> (pixels, y up), or 0.</summary>
        public int HitTest(Vector2 screen)
        {
            if (_context == null || Queue == null)
            {
                return 0;
            }

            float scale = Mathf.Max(0.01f, _context.Scale.Scale);
            int i = _stack.HitTest((screen.x / scale) - Left, screen.y / scale);
            return i < 0 ? 0 : _stack[i].Serial;
        }

        /// <summary>Sets the hovered message (its icon is highlighted), 0 none.</summary>
        public void Hover(int serial) => _hovered = serial;

        /// <summary>The tooltip of message <paramref name="serial"/> (texts 954–960), false when none.</summary>
        public bool TryTooltip(int serial, out TextKey key)
        {
            key = default;
            int i = Queue != null ? Queue.IndexOf(serial) : -1;
            if (i < 0)
            {
                return false;
            }

            int text = Queue.Kinds[Queue[i].Kind].Tooltip;
            if (text <= 0)
            {
                return false;
            }

            key = OriginalText.Id(text);
            return true;
        }

        /// <summary>The atlas sprite of message <paramref name="index"/>, or null (a letter).</summary>
        internal string SpriteOf(in Message m, MessageKindDef def)
        {
            if (def.IconMode == MessageIconMode.SpellIcon)
            {
                IReadOnlyList<SpellDefinition> spells = _context?.World?.View?.Definitions?.Source?.Spells;
                if (spells != null && m.Spell >= 0 && m.Spell < spells.Count)
                {
                    SpellDefinition spell = spells[m.Spell];
                    return "icon-" + (string.IsNullOrEmpty(spell.Icon) ? spell.Id : spell.Icon) + "-available";
                }

                return null;
            }

            return def.IconMode == MessageIconMode.Sprite ? def.Sprite : null;
        }

        internal bool IsHighlighted(int serial) => serial != 0 && (serial == _hovered || serial == _open);

        /// <summary>
        /// The colour of <paramref name="m"/>'s tribe bar; false for a message of no tribe or of the neutral one, which has
        /// none.
        /// </summary>
        internal bool TryBarColour(in Message m, out Color32 colour)
        {
            int t = m.Tribe.IsNeutral ? -1 : m.Tribe.Raw - 1;
            if (t >= 0 && BarColour != null && BarColour(t, out colour))
            {
                return true;
            }

            Color32[] colours = TribeColours ?? DefaultTribeColours;
            bool has = t >= 0 && t < colours.Length;
            colour = has ? colours[t] : default;
            return has;
        }

        public static Rect TribeBar(Rect icon)
        {
            int w = (int)icon.width, h = (int)icon.height;
            int inset = Math.Max(3, w / 16);
            int height = Math.Max(5, h / 8);
            return new Rect(icon.x + inset, icon.y + h - inset - height, w - (2 * inset), height);
        }

        private void PlaceLetters(float height)
        {
            int used = 0;
            for (int i = 0; Queue != null && i < _stack.Count; i++)
            {
                int q = Queue.IndexOf(_stack[i].Serial);
                if (q < 0)
                {
                    continue;
                }

                Message m = Queue[q];
                MessageKindDef def = Queue.Kinds[m.Kind];
                string sprite = SpriteOf(m, def);
                if (sprite != null && _graphic.HasSprite(sprite))
                {
                    continue;
                }

                if (def.Letter == '\0')
                {
                    continue;
                }

                TextMeshProUGUI label = Letter(used++);
                label.text = def.Letter.ToString();
                var rt = label.rectTransform;
                rt.anchoredPosition = new Vector2(0f, _stack[i].Bottom);
                rt.sizeDelta = new Vector2(MessageStack.Width, _stack[i].Height);
                label.color = IsHighlighted(m.Serial) ? new Color32(255, 255, 160, 255) : new Color32(240, 220, 160, 255);
            }

            for (int i = used; i < _letters.Count; i++)
            {
                if (_letters[i].gameObject.activeSelf)
                {
                    _letters[i].gameObject.SetActive(false);
                }
            }
        }

        private TextMeshProUGUI Letter(int index)
        {
            while (_letters.Count <= index)
            {
                var go = new GameObject("Letter", typeof(RectTransform));
                go.transform.SetParent(_root, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.zero;
                rt.pivot = Vector2.zero;
                TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
                label.raycastTarget = false;
                label.alignment = TextAlignmentOptions.Center;
                label.fontSize = 16f;
                label.fontStyle = FontStyles.Bold;
                if (_context?.Theme != null && _context.Theme.Font != null)
                {
                    label.font = _context.Theme.Font;
                }

                _letters.Add(label);
            }

            TextMeshProUGUI l = _letters[index];
            if (!l.gameObject.activeSelf)
            {
                l.gameObject.SetActive(true);
            }

            return l;
        }
    }
}
