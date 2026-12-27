using Populous.Core.Identity;
using Populous.Spectator;
using Populous.UI.Slots.Views;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// The AI plan bubbles (plan F19.7 P10, Q9 b: key I, off by default): under each cell of the tribe strip, what that
    /// tribe's AI wants (goal and target, people marching) and the spell it charges. Read through
    /// <see cref="IAiIntentView"/> at most every <see cref="RefreshSeconds"/>; it never changes the match.
    /// </summary>
    public sealed class SpectatorPlanBubbles : IHudPresenter
    {
        /// <summary>Height of a bubble (two lines).</summary>
        public const int Height = 24;

        /// <summary>Pixels between the strip and the bubbles.</summary>
        public const int Gap = 2;

        /// <summary>Seconds between two readings of the plans.</summary>
        public const double RefreshSeconds = 0.5;

        private static readonly Color32 PlanInk = new Color32(255, 255, 255, 255);
        private static readonly Color32 SpellInk = new Color32(190, 210, 255, 255);

        private readonly RectTransform _rect;
        private readonly SlotPageGraphic _graphic;
        private readonly HudLabel[] _labels = new HudLabel[SpectatorBarLayout.MaxButtons * 2];
        private readonly string[] _plan = new string[SpectatorBarLayout.MaxButtons];
        private readonly string[] _spell = new string[SpectatorBarLayout.MaxButtons];
        private HudContext _context;
        private double _readAt = double.MinValue;
        private int _drawnCount = -1;
        private int _seenText = -1;

        /// <summary>Builds the bubbles under <paramref name="layer"/> (hidden).</summary>
        public SpectatorPlanBubbles(RectTransform layer)
        {
            var go = new GameObject("Spectator plans", typeof(RectTransform));
            go.transform.SetParent(layer, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0f, 1f);
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = false; // the 3D view under them stays clickable
            go.SetActive(false);
        }

        /// <summary>Key I (only while the match is watched and the strip shows).</summary>
        public bool Active { get; set; }

        /// <summary>The strip they hang under (cells, tribes, place).</summary>
        public SpectatorTribeBar Strip { get; set; }

        /// <summary>The AI's plans (null: hidden).</summary>
        public IAiIntentView Plans { get; set; }

        /// <summary>The texts.</summary>
        public SpectatorTexts Texts { get; set; }

        /// <summary>True when on screen.</summary>
        public bool Shown => _rect.gameObject.activeSelf;

        /// <summary>The plan line of cell <paramref name="index"/> (tests).</summary>
        public string PlanText(int index) => (uint)index < (uint)_plan.Length ? _plan[index] : null;

        /// <summary>The spell line of cell <paramref name="index"/> (tests).</summary>
        public string SpellText(int index) => (uint)index < (uint)_spell.Length ? _spell[index] : null;

        /// <summary>The bubbles' rectangle.</summary>
        public RectTransform Rect => _rect;

        /// <inheritdoc />
        public void Bind(HudContext context)
        {
            _context = context;
            _graphic.SetAtlas(context?.Atlas);
            _readAt = double.MinValue;
            _drawnCount = -1;
        }

        /// <inheritdoc />
        public void Tick(double realTime)
        {
            SpectatorTribeBar strip = Strip;
            bool show = Active && Plans != null && Texts != null && strip != null && strip.Shown && strip.Count > 0;
            if (_rect.gameObject.activeSelf != show)
            {
                _rect.gameObject.SetActive(show);
                _readAt = double.MinValue;
                _drawnCount = -1;
            }

            if (!show)
            {
                return;
            }

            Place(strip);
            if (realTime - _readAt < RefreshSeconds && Texts.Version == _seenText && strip.Count == _drawnCount)
            {
                return;
            }

            _readAt = realTime;
            _seenText = Texts.Version;
            Read(strip);
            Draw(strip.Count);
        }

        /// <inheritdoc />
        public void Unbind()
        {
            _context = null;
            _graphic.SetAtlas(null);
            _rect.gameObject.SetActive(false);
        }

        // Just under the strip, cell for cell.
        private void Place(SpectatorTribeBar strip)
        {
            RectTransform bar = strip.Rect;
            var size = new Vector2(bar.sizeDelta.x, Height + (SpectatorBarLayout.Padding * 2));
            var at = new Vector2(bar.anchoredPosition.x, bar.anchoredPosition.y - bar.sizeDelta.y - Gap);
            if (_rect.anchoredPosition != at || _rect.sizeDelta != size)
            {
                _rect.anchoredPosition = at;
                _rect.sizeDelta = size;
            }
        }

        private void Read(SpectatorTribeBar strip)
        {
            var world = _context?.World?.View;
            for (int i = 0; i < _plan.Length; i++)
            {
                _plan[i] = null;
                _spell[i] = null;
                if (i >= strip.Count)
                {
                    continue;
                }

                TribeId tribe = strip.TribeAt(i);
                if (Plans.TryGetPlan(tribe, out AiPlan plan))
                {
                    _plan[i] = Texts.Plan(in plan);
                    _spell[i] = Texts.Charging(in plan, world);
                }
                else
                {
                    _plan[i] = Texts.Get(SpectatorTexts.PlanOff);
                    _spell[i] = string.Empty;
                }
            }
        }

        private void Draw(int count)
        {
            if (count != _drawnCount)
            {
                _drawnCount = count;
                _graphic.Begin();
                _graphic.AddFrame(HudPieces.PanelBlock, new RectInt(0, 0, (int)_rect.sizeDelta.x, (int)_rect.sizeDelta.y), half: true);
                for (int i = 0; i < count; i++)
                {
                    _graphic.AddFrame(HudPieces.SmallFrame, Bubble(i));
                }

                _graphic.Commit(true);
            }

            TMP_FontAsset font = _context?.Theme != null ? _context.Theme.Font : null;
            for (int i = 0; i < SpectatorBarLayout.MaxButtons; i++)
            {
                bool on = i < count;
                Line(i * 2, font, on, _plan[i], PlanInk, 1);
                Line((i * 2) + 1, font, on, _spell[i], SpellInk, 12);
            }
        }

        private void Line(int slot, TMP_FontAsset font, bool on, string text, Color32 ink, int y)
        {
            ref HudLabel label = ref _labels[slot];
            if (label == null)
            {
                if (!on)
                {
                    return;
                }

                RectInt bubble = Bubble(slot / 2);
                label = new HudLabel(_rect, "Plan", 7f, ink, TextAlignmentOptions.TopLeft);
                label.Place(new RectInt(bubble.x + 3, bubble.y + y, bubble.width - 6, 11));
            }

            label.Font(font);
            label.Set(on ? text : string.Empty);
            label.Show(on && !string.IsNullOrEmpty(text));
        }

        // Bubble i: the strip cell's column, the bubbles' own row.
        private static RectInt Bubble(int index)
        {
            RectInt cell = SpectatorBarLayout.Button(index);
            return new RectInt(cell.x, SpectatorBarLayout.Padding, cell.width, Height);
        }
    }
}
