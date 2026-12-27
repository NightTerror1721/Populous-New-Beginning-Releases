using UnityEngine;

namespace Populous.UI.Tooltips
{
    /// <summary>
    /// When and where a tooltip shows: the pointer rests on a widget for <see cref="PanelDelaySeconds"/> (a thing in the world:
    /// <see cref="WorldDelaySeconds"/>), a new widget or text restarts the wait and fixes the panel box's place where the
    /// pointer is. Plain C#, no allocation per frame.
    /// </summary>
    public sealed class TooltipService
    {
        /// <summary>The original's wait on a panel widget, seconds.</summary>
        public const float DefaultPanelDelay = 1f;

        /// <summary>The panel box's offset from where the pointer entered, virtual pixels.</summary>
        public static readonly Vector2Int PanelOffset = new Vector2Int(8, 20);

        /// <summary>The panel box grows this much before (left, top) and after (right, bottom) the text, virtual pixels.</summary>
        public const int PanelGrowBefore = 4;

        /// <summary>See <see cref="PanelGrowBefore"/>.</summary>
        public const int PanelGrowAfter = 3;

        private string _text;
        private int _widget = int.MinValue;
        private float _resting;

        /// <summary>A service with the given waits.</summary>
        public TooltipService(float panelDelaySeconds = DefaultPanelDelay, float worldDelaySeconds = 0.4f)
        {
            PanelDelaySeconds = panelDelaySeconds;
            WorldDelaySeconds = worldDelaySeconds;
        }

        /// <summary>The wait on a panel widget.</summary>
        public float PanelDelaySeconds { get; set; }

        /// <summary>The wait on a thing in the world.</summary>
        public float WorldDelaySeconds { get; set; }

        /// <summary>True while the box shows.</summary>
        public bool Showing { get; private set; }

        /// <summary>The text shown or waited for (null none).</summary>
        public string Text => _text;

        /// <summary>Where the box goes.</summary>
        public TooltipPlacement Placement { get; private set; }

        /// <summary>Screen point (y up) the box is placed from: where the pointer entered a panel widget, or the pointer.</summary>
        public Vector2 Anchor { get; private set; }

        /// <summary>Bumped when what shows changes (text, placement or shown state).</summary>
        public int Version { get; private set; }

        /// <summary>
        /// One frame: the pointer at <paramref name="pointer"/> (screen, y up) is on <paramref name="widget"/> whose tooltip is
        /// <paramref name="text"/> (null: none, the box goes).
        /// </summary>
        public void Follow(string text, int widget, TooltipPlacement placement, Vector2 pointer, float deltaSeconds)
        {
            if (text == null)
            {
                if (_text != null || Showing)
                {
                    Version++;
                }

                _text = null;
                _widget = int.MinValue;
                _resting = 0f;
                Showing = false;
                return;
            }

            if (widget != _widget || placement != Placement || !string.Equals(text, _text, System.StringComparison.Ordinal))
            {
                bool sameWidget = widget == _widget && placement == Placement;
                _text = text;
                _widget = widget;
                Placement = placement;
                if (!sameWidget)
                {
                    _resting = 0f;
                    Showing = false;
                    Anchor = pointer; // The original fixes the place when the widget changes
                }

                Version++;
            }

            if (placement == TooltipPlacement.World)
            {
                Anchor = pointer;
            }

            _resting += deltaSeconds;
            if (!Showing && _resting >= (placement == TooltipPlacement.Panel ? PanelDelaySeconds : WorldDelaySeconds))
            {
                Showing = true;
                Version++;
            }
        }

        /// <summary>
        /// The box of a text <paramref name="text"/> pixels big for <paramref name="placement"/> from <paramref name="anchor"/>
        /// (screen, y up), on a <paramref name="screen"/>-sized screen with the HUD at <paramref name="scale"/>: top-left (y down)
        /// and size, screen pixels. <paramref name="pad"/> and <paramref name="below"/> are the world box's padding and drop.
        /// </summary>
        public static Rect Place(TooltipPlacement placement, Vector2 anchor, Vector2 text, float scale, Vector2 screen, Vector2 pad, float below)
        {
            if (placement == TooltipPlacement.Panel)
            {
                float grow = PanelGrowBefore * scale;
                float w = text.x + ((PanelGrowBefore + PanelGrowAfter) * scale);
                float h = text.y + ((PanelGrowBefore + PanelGrowAfter) * scale);
                float left = Mathf.Round(anchor.x - (text.x / 2f) + (PanelOffset.x * scale)) - grow;
                float top = Mathf.Round(screen.y - anchor.y + (PanelOffset.y * scale)) - grow;
                left = Mathf.Clamp(left, 0f, Mathf.Max(0f, screen.x - w));
                top = Mathf.Clamp(top, 0f, Mathf.Max(0f, screen.y - h));
                return new Rect(left, top, w, h);
            }

            float bw = text.x + (2f * pad.x);
            float bh = text.y + (2f * pad.y);
            return new Rect(Mathf.Round(anchor.x - (bw / 2f)), Mathf.Round(screen.y - anchor.y + below), bw, bh);
        }
    }
}
