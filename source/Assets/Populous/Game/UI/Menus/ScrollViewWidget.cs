using System;
using System.Collections.Generic;
using System.Text;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A scrolling column of child widgets (D21): a masked viewport with its own frame mesh, a vertical bar when the children
    /// overflow, a horizontal one when <c>min</c> (the content width) is wider than the view; the wheel scrolls it (Shift:
    /// across). Up / down move the focus among its children and scroll the focused one into view. As a <c>pane</c> (plan
    /// F19.5.6) it is also a framed, titled panel whose children follow their <c>visibleIf</c> while it is open.
    /// </summary>
    public sealed class ScrollViewWidget : WidgetView
    {
        private readonly List<WidgetView> _children = new List<WidgetView>();
        private readonly List<float> _tops = new List<float>();
        private readonly List<float> _heights = new List<float>();
        private readonly List<bool> _shown = new List<bool>();
        private TextMeshProUGUI _title;
        private RectTransform _viewport;
        private RectTransform _content;
        private MenuGraphic _graphic;
        private int _focus = -1;
        private WidgetView _held;
        private int _dragBar;
        private float _grab;

        /// <inheritdoc/>
        public override WidgetKind Kind => IsPane ? WidgetKind.Pane : WidgetKind.ScrollView;

        /// <summary>Panel padding of a pane, px of its frame.</summary>
        public const float PanePadding = 10f;

        /// <summary>Title row of a titled pane, px.</summary>
        public const float PaneTitle = 30f;

        /// <summary>A pane's panel colour.</summary>
        public static readonly Color32 PaneFill = new Color32(20, 13, 6, 190);

        /// <summary>A pane's outline colour.</summary>
        public static readonly Color32 PaneLine = new Color32(0x7a, 0x5a, 0x2a, 255);

        /// <summary>Room the screen keeps at a pane's top under its title (tabs), px.</summary>
        public float HeaderHeight { get; set; }

        /// <summary>The scrolling area: the rect, or a pane's inside.</summary>
        public Rect Area => IsPane
            ? new Rect(Rect.x + PanePadding, Rect.y + PanePadding + TitleHeight + HeaderHeight, Rect.width - (2f * PanePadding),
                Mathf.Max(0f, Rect.height - (2f * PanePadding) - TitleHeight - HeaderHeight))
            : Rect;

        /// <summary>The header band under a pane's title (where the screen puts its tabs).</summary>
        public Rect Header => new Rect(Rect.x + PanePadding, Rect.y + PanePadding + TitleHeight, Rect.width - (2f * PanePadding), HeaderHeight);

        private bool IsPane => Def != null && Def.Kind == WidgetKind.Pane;

        private float TitleHeight => IsPane && !string.IsNullOrEmpty(Def.Label) ? PaneTitle : 0f;

        /// <inheritdoc/>
        public override bool Focusable => Enabled && (Vertical.Overflows || FirstFocusable() >= 0);

        /// <summary>The vertical scroll state.</summary>
        public ScrollBar Vertical { get; } = new ScrollBar { Line = 16f };

        /// <summary>The horizontal scroll state.</summary>
        public ScrollBar Horizontal { get; } = new ScrollBar { Line = 16f };

        /// <summary>The children.</summary>
        public IReadOnlyList<WidgetView> Children => _children;

        /// <summary>The focused child, −1 none.</summary>
        public int FocusChild => _focus;

        /// <summary>Set by the screen: the children use these defs instead of the widget's own (tab pages).</summary>
        internal IReadOnlyList<WidgetDef> ChildDefs { get; set; }

        private float ContentWidth => Mathf.Max(Def.Min, ViewWidth);

        private float ViewWidth => Area.width - (Vertical.Shown ? ScrollBarLook.Thickness + 2f : 0f);

        private float ViewHeight => Area.height - (Horizontal.Shown ? ScrollBarLook.Thickness + 2f : 0f);

        /// <inheritdoc/>
        public override float Measure(float width) => Def.Rows > 0 ? Def.Rows * WidgetView.RowHeight : 200f;

        /// <inheritdoc/>
        public override void Detach()
        {
            foreach (WidgetView child in _children)
            {
                Env.Factory.Release(child);
            }

            _children.Clear();
            _tops.Clear();
            _heights.Clear();
            _shown.Clear();
            Free(ref _title);
            HeaderHeight = 0f;
            if (_viewport != null)
            {
                ScreenView.Drop(_viewport.gameObject);
                _viewport = null;
            }

            _graphic = null;
            _content = null;
            _focus = -1;
            _held = null;
            _dragBar = 0;
            ChildDefs = null;
            Vertical.ScrollTo(0f);
            Horizontal.ScrollTo(0f);
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            Vertical.Mode = Horizontal.Mode = Def.ScrollBar;
            bool v = (Def.Scroll & ScrollAxis.Vertical) != 0, h = (Def.Scroll & ScrollAxis.Horizontal) != 0;
            if (!v)
            {
                Vertical.Mode = ScrollBarMode.Never;
            }

            if (!h)
            {
                Horizontal.Mode = ScrollBarMode.Never;
            }

            // Two passes: the bars' room depends on the content, the content on the bars' room.
            for (int pass = 0; pass < 2; pass++)
            {
                float width = ContentWidth;
                _heights.Clear();
                float total = 0f;
                foreach (WidgetView child in _children)
                {
                    float measured = child.Measure(width);
                    _heights.Add(measured);
                    total += measured + 2f;
                }

                // A list that scrolls itself gives up rows rather than the column scrolling it too: one bar, the list's.
                float over = total - ViewHeight;
                for (int i = 0; i < _children.Count && over > 0f; i++)
                {
                    float least = _children[i].MinHeight;
                    if (least >= 0f)
                    {
                        float give = Mathf.Min(over, _heights[i] - least);
                        if (give > 0f)
                        {
                            _heights[i] -= give;
                            total -= give;
                            over -= give;
                        }
                    }
                }

                float y = 0f;
                _tops.Clear();
                for (int i = 0; i < _children.Count; i++)
                {
                    _tops.Add(y);
                    y += _heights[i] + 2f;
                }

                Vertical.SetContent(y, ViewHeight);
                Horizontal.SetContent(ContentWidth, ViewWidth);
            }

            Rect area = Area;
            _viewport.anchoredPosition = new Vector2(area.x, -area.y);
            if (_title != null)
            {
                TextPool.Place(_title, new Rect(rect.x + PanePadding, rect.y + PanePadding - 2f, rect.width - (2f * PanePadding), PaneTitle - 4f));
            }

            _viewport.sizeDelta = new Vector2(ViewWidth, ViewHeight);
            PlaceChildren();
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            if (IsPane)
            {
                g.Fill(Rect, PaneFill);

                Outline(g, Rect, PaneLine, 2f);
            }

            _graphic.Clear();
            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].Draw(_graphic, focused && i == _focus);
            }

            if (Vertical.Shown)
            {
                ScrollBarLook.Draw(g, VBar, Vertical, true, focused, !Env.FrontEnd);
            }

            if (Horizontal.Shown)
            {
                ScrollBarLook.Draw(g, HBar, Horizontal, false, focused, !Env.FrontEnd);
            }
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            if (IsPane)
            {
                RefreshPane();
            }

            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].Enabled = Env.Actions.Holds(_children[i].Def.EnabledIf);
                _children[i].Refresh(focused && i == _focus);
            }
        }

        /// <inheritdoc/>
        public override string HintAt(Vector2 at)
        {
            if (!Area.Contains(at))
            {
                return null;
            }

            Vector2 local = ToContent(at);
            foreach (WidgetView child in _children)
            {
                if (child.Rect.Contains(local))
                {
                    return child.HintAt(local);
                }
            }

            return null;
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            if (Vertical.Shown && VBar.Contains(at))
            {
                _dragBar = ScrollBarLook.Press(Vertical, at.y - VBar.y, VBar.height, out _grab) ? 1 : 0;
                PlaceChildren();
                return true;
            }

            if (Horizontal.Shown && HBar.Contains(at))
            {
                _dragBar = ScrollBarLook.Press(Horizontal, at.x - HBar.x, HBar.width, out _grab) ? 2 : 0;
                PlaceChildren();
                return true;
            }

            Vector2 local = ToContent(at);
            for (int i = 0; i < _children.Count; i++)
            {
                if (_children[i].Rect.Contains(local) && _children[i].Press(local))
                {
                    _held = _children[i];
                    if (_children[i].Focusable)
                    {
                        _focus = i;
                    }

                    return true;
                }
            }

            return true;
        }

        /// <inheritdoc/>
        public override void Drag(Vector2 at)
        {
            if (_dragBar == 1 && Vertical.DragThumb(at.y - VBar.y - _grab, VBar.height))
            {
                PlaceChildren();
            }
            else if (_dragBar == 2 && Horizontal.DragThumb(at.x - HBar.x - _grab, HBar.width))
            {
                PlaceChildren();
            }

            _held?.Drag(ToContent(at));
        }

        /// <inheritdoc/>
        public override void Release()
        {
            _dragBar = 0;
            _held?.Release();
            _held = null;
        }

        /// <inheritdoc/>
        public override bool Wheel(float notches, bool shift)
        {
            // A child that scrolls itself (a long text, a list) takes the wheel first.
            ScrollBar bar = shift ? Horizontal : Vertical;
            if (!bar.Wheel(notches))
            {
                return false;
            }

            PlaceChildren();
            return true;
        }

        /// <inheritdoc/>
        public override bool Tick(float seconds)
        {
            bool changed = false;
            foreach (WidgetView child in _children)
            {
                changed |= child.Tick(seconds); // a map preview made late, after the edits settle
            }

            return changed;
        }

        /// <summary>A wheel over <paramref name="at"/>: the child under it first, then the view.</summary>
        public bool WheelAt(Vector2 at, float notches, bool shift)
        {
            Vector2 local = ToContent(at);
            foreach (WidgetView child in _children)
            {
                if (child.Rect.Contains(local) && child.Wheel(notches, shift))
                {
                    return true;
                }
            }

            return Wheel(notches, shift);
        }

        /// <summary>The focusable child under <paramref name="at"/> (hover), −1 none.</summary>
        public int ChildAt(Vector2 at)
        {
            if (!Area.Contains(at))
            {
                return -1; // a child scrolled out of the view is not under the pointer
            }

            Vector2 local = ToContent(at);
            for (int i = 0; i < _children.Count; i++)
            {
                if (_children[i].Focusable && _children[i].Rect.Contains(local))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Hover: focuses child <paramref name="i"/>.</summary>
        public void Hover(int i)
        {
            if (i >= 0)
            {
                _focus = i;
            }
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (_focus >= 0 && _focus < _children.Count && _children[_focus].Key(key))
            {
                return true;
            }

            if (key != MenuKey.Up && key != MenuKey.Down)
            {
                return false;
            }

            int step = key == MenuKey.Up ? -1 : 1;
            for (int i = _focus + step; i >= 0 && i < _children.Count; i += step)
            {
                if (_children[i].Focusable)
                {
                    FocusOn(i);
                    return true;
                }
            }

            // No child further that way: scroll the rest of the content, else let the screen move on.
            if (Vertical.ScrollBy(step * Vertical.Line))
            {
                PlaceChildren();
                return true;
            }

            return false;
        }

        /// <summary>Focuses child <paramref name="i"/> and scrolls it into view.</summary>
        public void FocusOn(int i)
        {
            _focus = i;
            if (i >= 0 && i < _children.Count && Vertical.Reveal(_tops[i], _tops[i] + _children[i].Rect.height))
            {
                PlaceChildren();
            }
        }

        /// <summary>Focus leaves it (the keyboard went to another pane or the footer).</summary>
        public void Leave() => _focus = -1;

        /// <summary>Focus enters from above (<paramref name="fromTop"/>) or below.</summary>
        public void Enter(bool fromTop)
        {
            int i = fromTop ? FirstFocusable() : LastFocusable();
            if (i >= 0)
            {
                FocusOn(i);
            }
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            var go = new GameObject("Scroll viewport", typeof(RectTransform), typeof(RectMask2D));
            go.transform.SetParent(parent, false);
            _viewport = (RectTransform)go.transform;
            _viewport.anchorMin = _viewport.anchorMax = _viewport.pivot = new Vector2(0f, 1f);
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(_viewport, false);
            _content = (RectTransform)content.transform;
            _content.anchorMin = _content.anchorMax = _content.pivot = new Vector2(0f, 1f);
            _graphic = content.AddComponent<MenuGraphic>();
            _graphic.raycastTarget = false;
            _graphic.Use(Env.Look.Atlas);
            if (IsPane && !string.IsNullOrEmpty(Def.Label))
            {
                _title = Label(parent, MenuTextRole.Title, MenuLook.ItemSize);
                _title.alignment = TextAlignmentOptions.MidlineLeft;
            }

            MakeChildren();
        }

        private Rect VBar => new Rect(Area.xMax - ScrollBarLook.Thickness, Area.y, ScrollBarLook.Thickness, ViewHeight);

        private Rect HBar => new Rect(Area.x, Area.yMax - ScrollBarLook.Thickness, ViewWidth, ScrollBarLook.Thickness);

        /// <summary>A child's rect in the screen box's frame (scrolled).</summary>
        public Rect ToBox(Rect r) => new Rect(r.x + Area.x - Horizontal.Offset, r.y + Area.y - Vertical.Offset, r.width, r.height);

        /// <inheritdoc/>
        public override bool Holds(WidgetView view)
        {
            if (view == this)
            {
                return true;
            }

            foreach (WidgetView child in _children)
            {
                if (!(child is ScrollViewWidget) && child.Holds(view))
                {
                    return true; // a nested scroll view has a frame of its own
                }
            }

            return false;
        }

        /// <summary>Draws a <paramref name="width"/>-px outline of <paramref name="r"/>.</summary>
        internal static void Outline(MenuGraphic g, Rect r, Color32 colour, float width)
        {
            g.Fill(new Rect(r.x, r.y, r.width, width), colour);
            g.Fill(new Rect(r.x, r.yMax - width, r.width, width), colour);
            g.Fill(new Rect(r.x, r.y + width, width, r.height - (2f * width)), colour);
            g.Fill(new Rect(r.xMax - width, r.y + width, width, r.height - (2f * width)), colour);
        }

        // A pane: its title, and its children follow their visibleIf / height while open (the screen is not rebuilt).
        private void RefreshPane()
        {
            if (_title != null)
            {
                Env.Look.Style(_title, MenuTextRole.Title, MenuLook.ItemSize);
                SetText(_title, TextOf(Def.Label));
            }

            IReadOnlyList<WidgetDef> defs = ChildDefs ?? Def.Children;
            bool rebuild = false;
            for (int i = 0; defs != null && i < defs.Count && !rebuild; i++)
            {
                rebuild = i >= _shown.Count || _shown[i] != Env.Actions.Holds(defs[i].VisibleIf);
            }

            if (rebuild)
            {
                foreach (WidgetView child in _children)
                {
                    Env.Factory.Release(child);
                }

                _children.Clear();
                _held = null;
                _focus = -1;
                MakeChildren();
                Place(Rect);
                return;
            }

            foreach (WidgetView child in _children)
            {
                if (child.SizeChanged)
                {
                    Place(Rect);
                    return;
                }
            }
        }

        private void MakeChildren()
        {
            _shown.Clear();
            IReadOnlyList<WidgetDef> defs = ChildDefs ?? Def.Children;
            if (defs == null)
            {
                return;
            }

            foreach (WidgetDef d in defs)
            {
                bool shown = Env.Actions.Holds(d.VisibleIf);
                _shown.Add(shown);
                if (shown)
                {
                    _children.Add(Env.Factory.Create(d, Env, _content));
                }
            }
        }

        private Vector2 ToContent(Vector2 at) => new Vector2(at.x - Area.x + Horizontal.Offset, at.y - Area.y + Vertical.Offset);

        private void PlaceChildren()
        {
            if (_content == null)
            {
                return;
            }

            float width = ContentWidth;
            _content.anchoredPosition = new Vector2(-Horizontal.Offset, Vertical.Offset);
            _content.sizeDelta = new Vector2(width, Vertical.Total);
            for (int i = 0; i < _children.Count; i++)
            {
                // A labelled row in a wide pane stays readable: label and value no further apart than FormMax.
                float w = IsPane && _children[i] is FormRowView && !string.IsNullOrEmpty(_children[i].Def.Label) ? Mathf.Min(width, FormMax) : width;
                _children[i].Place(new Rect(0f, _tops[i], w, _heights[i]));
            }
        }

        /// <summary>The widest a labelled row gets in a pane.</summary>
        public const float FormMax = 760f;

        private int FirstFocusable()
        {
            for (int i = 0; i < _children.Count; i++)
            {
                if (_children[i].Focusable)
                {
                    return i;
                }
            }

            return -1;
        }

        private int LastFocusable()
        {
            for (int i = _children.Count - 1; i >= 0; i--)
            {
                if (_children[i].Focusable)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
