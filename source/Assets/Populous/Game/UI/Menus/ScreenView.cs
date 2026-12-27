using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using Populous.UI.Messages;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Menus
{
    /// <summary>
    /// One open screen built from its template (plan F13.9a): a box (<c>menu-box</c>, D18 art) with its title, tabs and a
    /// scrolling column of widgets, or — for <see cref="ScreenTemplate.Dialog"/> — the original message slab laid out by
    /// <see cref="MessageBoxLayout"/> with framed buttons, growing from an origin rect. Coordinates are virtual px from the
    /// screen's top-left, y down; widgets live in the box's frame.
    /// </summary>
    public sealed class ScreenView
    {
        /// <summary>Dialog grow / shrink time, s (as the message box).</summary>
        public const float GrowSeconds = 0.2f;

        /// <summary>Top of a front-end menu box under the logo, virtual px (logo 20 + 101 high, then its shadow and a gap).</summary>
        public const float FrontEndTop = 150f;

        /// <summary>Reference height of a <see cref="ScreenTemplate.Columns"/> screen, px: it is laid out at this height, then scaled.</summary>
        public const float ColumnsHeight = 1080f;

        private const float Padding = 18f;
        private const float TabHeight = 24f;
        private const float ColumnsPadding = 14f;
        private const float ColumnsGap = 12f;
        private const float ColumnsTitle = 46f;
        private const float ColumnsFooter = 50f;
        private const float CornerWidth = 400f;
        private const float ColumnsTabs = 34f;
        private const float ColumnsTabMin = 880f;
        private const float BoxMargin = 24f;
        private const byte RollDim = 130; // a roll screen's picture dims a little under its lines (the credits read on it)

        /// <summary>The colour under an in-game columns box's slab: the box is opaque (Krampus, F17.3: the HUD showed
        /// through).</summary>
        public static readonly Color32 SolidBase = new Color32(24, 17, 9, 255);

        private readonly WidgetEnv _env;
        private readonly RectTransform _root;
        private readonly RectTransform _box;
        private readonly MenuGraphic _graphic;
        private readonly List<WidgetView> _widgets = new List<WidgetView>();
        private readonly List<TextMeshProUGUI> _tabLabels = new List<TextMeshProUGUI>();
        private readonly List<Rect> _tabRects = new List<Rect>();
        private readonly List<ScrollViewWidget> _panes = new List<ScrollViewWidget>();
        private readonly List<WidgetView> _footer = new List<WidgetView>(); // a columns screen's footer, its header widgets first
        private readonly List<bool> _footerShown = new List<bool>(); // which header and footer widgets showed when they were made
        private readonly List<WidgetView> _header = new List<WidgetView>(); // the header widgets (also in _footer: hover, press, keys)
        private readonly List<WidgetView> _corner = new List<WidgetView>(); // a backdrop screen's footer: the view's bottom-left corner
        private readonly float _scale = 1f;
        private ScrollViewWidget _tabPane;
        private WidgetView _footerHover;
        private Vector2 _lastPointer = new Vector2(float.NaN, float.NaN); // a columns screen's last pointer: a still pointer leaves the keyboard's focus
        private Vector2 _outer;
        private readonly List<TextMeshProUGUI> _popupLabels = new List<TextMeshProUGUI>();
        private readonly List<TextMeshProUGUI> _popupTags = new List<TextMeshProUGUI>();
        private RawImage _backdrop;
        private readonly ScrollBar _popupScroll = new ScrollBar();
        private SelectorView _popupWidthOf;
        private int _popupWidthCount;
        private float _popupTextWidth;
        private int _popupFocusSeen = -1;
        private Image _dim;
        private RectTransform _popup;
        private MenuGraphic _popupGraphic;
        private Rect _popupRect;
        private int _popupFirst;
        private int _popupRows;
        private int _tabHover = -1;
        private RawImage _logo;
        private TextMeshProUGUI _title;
        private ScrollViewWidget _content;
        private WidgetView _held;
        private Rect _boxRect;
        private Rect _origin;
        private bool _hasOrigin;
        private float _grow = 1f;
        private int _growDirection;
        private int _tab;
        private int _focus = -1;
        private bool _dirty = true;
        private bool _labelsShown = true;
        private Vector2 _view;

        /// <summary>Builds <paramref name="env"/>'s screen under <paramref name="parent"/> in a view of <paramref name="view"/> virtual px.</summary>
        public ScreenView(WidgetEnv env, RectTransform parent, Vector2 view, Rect? origin)
        {
            _env = env;
            Screen = env.Screen;
            _outer = view;
            bool columns = Screen.Template == ScreenTemplate.Columns;
            if (columns)
            {
                // Laid out at a 1,080-px reference height (as the mock-up), then scaled into the virtual view: a dense screen.
                _scale = Mathf.Max(0.01f, view.y / ColumnsHeight);
                _env.Dark = true;
            }

            _view = view / _scale;
            _root = NewRect("Screen " + Screen.Id, parent);
            _root.sizeDelta = _view;
            _root.localScale = new Vector3(_scale, _scale, 1f);
            if (Screen.Template == ScreenTemplate.Backdrop)
            {
                BuildBackdrop(true);
            }
            else if (Screen.Template == ScreenTemplate.Roll)
            {
                BuildBackdrop(false);
            }
            else if (columns && env.FrontEnd)
            {
                BuildColumnsBack(); // in game (Save / Load from the pause menu) the match shows through the dimmed slab instead
            }

            _box = NewRect("Box", _root);
            _graphic = _box.gameObject.AddComponent<MenuGraphic>();
            _graphic.raycastTarget = false;
            _graphic.Use(env.Look.Atlas);
            LightSlot = columns ? null : NewRect("Light slot", _box); // first child: over the box's slab, under its texts and widgets
            _env.FramedButtons = Screen.Template == ScreenTemplate.Dialog;
            if (origin.HasValue && Screen.Template == ScreenTemplate.Dialog)
            {
                _origin = origin.Value;
                _hasOrigin = true;
                _grow = 0f;
                _growDirection = 1;
            }

            bool dark = _env.Look.Dark;
            _env.Look.Dark = _env.Dark;
            try
            {
                Build();
            }
            finally
            {
                _env.Look.Dark = dark;
            }
        }

        /// <summary>The screen.</summary>
        public ScreenDef Screen { get; }

        /// <summary>The screen's argument.</summary>
        public string Argument => _env.Argument;

        /// <summary>The box, virtual px.</summary>
        public Rect BoxRect => Out(_boxRect);

        /// <summary>The panes of a columns screen, left to right (the tab pane last); else the content column.</summary>
        public IReadOnlyList<ScrollViewWidget> Panes => _panes;

        /// <summary>A columns screen's footer widgets.</summary>
        public IReadOnlyList<WidgetView> Footer => _footer;

        /// <summary>A backdrop screen's footer widgets, in the view's bottom-left corner (the version).</summary>
        public IReadOnlyList<WidgetView> Corner => _corner;

        /// <summary>Virtual px per layout px (a columns screen: below 1).</summary>
        public float LayoutScale => _scale;

        /// <summary>The widgets (a dialog's text and buttons; else the content column).</summary>
        public IReadOnlyList<WidgetView> Widgets => _widgets;

        /// <summary>The content column (not dialogs).</summary>
        public ScrollViewWidget Content => _content;

        /// <summary>The selected tab.</summary>
        public int Tab => _tab;

        /// <summary>True once a closing dialog has shrunk away.</summary>
        public bool Gone => _growDirection < 0 && _grow <= 0f;

        /// <summary>True while it grows or shrinks.</summary>
        public bool Animating => _growDirection != 0;

        /// <summary>The focused dialog button / widget, −1 none.</summary>
        public int Focus => _focus;

        /// <summary>The environment.</summary>
        public WidgetEnv Env => _env;

        /// <summary>Hidden box (under another menu; a backdrop keeps its picture and logo).</summary>
        public bool Covered
        {
            get => !_box.gameObject.activeSelf;
            set
            {
                if (_box.gameObject.activeSelf == value)
                {
                    _box.gameObject.SetActive(!value);
                    _dirty = true; // the dim and an open dropdown follow
                }
            }
        }

        /// <summary>Starts shrinking back to <paramref name="origin"/> (dialogs); false when it just goes.</summary>
        public bool BeginClose(Rect origin)
        {
            if (Screen.Template != ScreenTemplate.Dialog)
            {
                return false;
            }

            _origin = origin;
            _hasOrigin = true;
            _growDirection = -1;
            return true;
        }

        /// <summary>The view size changed.</summary>
        public void Resize(Vector2 view)
        {
            if (view != _outer)
            {
                _outer = view;
                if (Screen.Template == ScreenTemplate.Columns)
                {
                    // The scale is fixed when built (labels keep their sizes): a new height keeps it, the width follows.
                    view.y = _view.y * _scale;
                }

                _view = view / _scale;
                _root.sizeDelta = _view;
                FitBackdrop();
                PlaceLogo();
                bool dark = _env.Look.Dark;
                _env.Look.Dark = _env.Dark;
                try
                {
                    Layout();
                }
                finally
                {
                    _env.Look.Dark = dark;
                }
            }
        }

        /// <summary>Marks it for a refresh (a setting or condition changed).</summary>
        public void Invalidate() => _dirty = true;

        /// <summary>Per-frame step: animation, values, frames.</summary>
        public void Tick(float seconds)
        {
            if (_growDirection != 0)
            {
                _grow = Mathf.Clamp01(_grow + (_growDirection * seconds / GrowSeconds));
                if (_grow >= 1f && _growDirection > 0)
                {
                    _growDirection = 0;
                }

                PlaceBox();
            }

            foreach (WidgetView w in _widgets)
            {
                _dirty |= w.Tick(seconds);
            }

            if (_dirty)
            {
                bool dark = _env.Look.Dark;
                _env.Look.Dark = _env.Dark;
                try
                {
                    if (FooterChanged())
                    {
                        RebuildFooter();
                    }

                    Refresh();
                }
                finally
                {
                    _env.Look.Dark = dark;
                }
            }

            UpdateHint(seconds);
        }

        /// <summary>The key of the explanation on screen, or null.</summary>
        public string HintShown => _hint?.Shown;

        // The explanation of what the pointer rests on; none while something is held or another screen has the pointer.
        private void UpdateHint(float seconds)
        {
            string key = _pointed && _held == null && !Covered && _growDirection == 0 ? HintKey() : null;
            _pointed = false;
            if (key == null && _hint == null)
            {
                return;
            }

            _hint ??= new HintBox(_env, _root);
            _hint.Tick(key, _hintAt, _view, 1f / _scale, seconds);
        }

        private string HintKey()
        {
            if (_env.OpenList != null)
            {
                return _env.OpenList.OptionHint(PopupRowAt(_hintAt));
            }

            Vector2 local = ToBox(_hintAt);
            ScrollViewWidget pane = PaneAt(local) ?? _content;
            if (pane != null && pane.Rect.Contains(local))
            {
                return pane.HintAt(local);
            }

            WidgetView over = FooterAt(local);
            if (over == null && _content == null)
            {
                int i = WidgetAt(local, false);
                over = i >= 0 ? _widgets[i] : null;
            }

            return over?.HintAt(local);
        }

        private HintBox _hint;
        private Vector2 _hintAt;
        private bool _pointed;

        /// <summary>The pointer at <paramref name="at"/> (virtual px): hover focus, drags.</summary>
        public void Pointer(Vector2 at)
        {
            at = In(at);
            _hintAt = at;
            _pointed = true;
            Vector2 local = ToBox(at);
            if (_held != null)
            {
                _held.Drag(local);
                _dirty = true;
                return;
            }

            if (Screen.Template == ScreenTemplate.Columns && _env.OpenList == null)
            {
                if (at == _lastPointer)
                {
                    return; // the pointer reads every frame: only a move takes the focus from the keyboard
                }

                _lastPointer = at;
            }

            if (_env.OpenList != null)
            {
                int row = PopupRowAt(at);
                if (row >= 0 && row != _env.OpenList.OpenFocus)
                {
                    _env.OpenList.OpenFocus = row;
                    _dirty = true;
                }

                return; // an open dropdown takes the pointer
            }

            int tab = -1;
            for (int i = 0; i < _tabRects.Count; i++)
            {
                if (_tabRects[i].Contains(local))
                {
                    tab = i;
                }
            }

            if (tab != _tabHover)
            {
                _tabHover = tab;
                _dirty = true;
            }

            if (_panes.Count > 1 || _footer.Count > 0)
            {
                WidgetView over = FooterAt(local);
                if (over != _footerHover)
                {
                    _footerHover = over;
                    _footerKeys = false;
                    _dirty = true;
                }

                ScrollViewWidget pane = PaneAt(local);
                if (pane != null)
                {
                    _content = pane;
                }
            }

            if (_content != null)
            {
                int child = _content.ChildAt(local);
                if (child >= 0 && child != _content.FocusChild)
                {
                    _content.Hover(child);
                    _dirty = true;
                }

                return;
            }

            int hover = WidgetAt(local, true);
            if (hover >= 0 && hover != _focus)
            {
                _focus = hover;
                _dirty = true;
            }
        }

        /// <summary>A press at <paramref name="at"/>; true when it was on the box (or the screen blocks).</summary>
        public bool Press(Vector2 at)
        {
            at = In(at);
            if (_growDirection != 0)
            {
                return Screen.Modal;
            }

            if (Screen.Template == ScreenTemplate.Roll)
            {
                _env.Run(Screen.OnBack ?? "menu.back", null); // A mouse button leaves the credits, as Esc
                return true;
            }

            _env.Editing?.Commit(); // a press anywhere ends the typing (on the field itself it starts again)
            if (_env.OpenList != null)
            {
                // An open dropdown: a row picks it, the list's bar scrolls, anything else closes it (taken either way).
                int row = PopupRowAt(at);
                if (row >= 0)
                {
                    _env.OpenList.Choose(row);
                }
                else if (PopupBar.Contains(at))
                {
                    ScrollPopup(at.y < PopupBar.center.y ? -_popupRows : _popupRows);
                }
                else
                {
                    _env.OpenList.Close();
                }

                _dirty = true;
                return true;
            }

            Vector2 local = ToBox(at);
            for (int i = 0; i < _tabRects.Count; i++)
            {
                if (_tabRects[i].Contains(local))
                {
                    SelectTab(i);
                    return true;
                }
            }

            WidgetView footer = FooterAt(local);
            if (footer != null)
            {
                if (footer.Press(local))
                {
                    _held = footer;
                }
            }
            else if (_panes.Count > 1)
            {
                ScrollViewWidget pane = PaneAt(local);
                if (pane != null)
                {
                    _content = pane;
                    if (pane.Press(local))
                    {
                        _held = pane;
                    }
                }
            }
            else if (_content != null)
            {
                if (_content.Rect.Contains(local) && _content.Press(local))
                {
                    _held = _content;
                }
            }
            else
            {
                int i = WidgetAt(local, false);
                if (i >= 0 && _widgets[i].Press(local))
                {
                    _held = _widgets[i];
                    if (_widgets[i].Focusable)
                    {
                        _focus = i;
                    }
                }
            }

            _dirty = true;
            return Screen.Modal || new Rect(Vector2.zero, _boxRect.size).Contains(local);
        }

        /// <summary>The press ended.</summary>
        public void Release()
        {
            WidgetView held = _held;
            _held = null;
            held?.Release();
            _dirty = true;
        }

        /// <summary>A wheel over <paramref name="at"/>.</summary>
        public bool Wheel(Vector2 at, float notches, bool shift)
        {
            at = In(at);
            if (_env.OpenList != null)
            {
                ScrollPopup(notches > 0f ? 1 : -1); // wheel down (positive): later options, as every other list
                _dirty = true;
                return true;
            }

            Vector2 local = ToBox(at);
            bool moved = false;
            ScrollViewWidget under = _panes.Count > 1 ? PaneAt(local) : _content;
            if (under != null)
            {
                moved = under.WheelAt(local, notches, shift);
            }
            else
            {
                foreach (WidgetView w in _widgets)
                {
                    if (w.Rect.Contains(local) && w.Wheel(notches, shift))
                    {
                        moved = true;
                        break;
                    }
                }
            }

            _dirty |= moved;
            return moved;
        }

        /// <summary>A typed character for the field being typed in; true when it took it.</summary>
        public bool Type(char c)
        {
            if (_env.Editing == null || !_env.Editing.Type(c))
            {
                return false;
            }

            _dirty = true;
            return true;
        }

        /// <summary>A key; true when the screen used it (Back is the host's).</summary>
        public bool Key(MenuKey key)
        {
            if (_growDirection != 0 || key == MenuKey.None)
            {
                return false;
            }

            _dirty = true;
            if (_env.OpenList != null)
            {
                _env.OpenList.Key(key); // Up / Down / Enter / Esc on the open list; nothing else gets through
                return true;
            }

            if (_env.Editing != null && _env.Editing.Key(key))
            {
                return true; // Enter writes the typed number, Esc drops it
            }

            if (key == MenuKey.NextTab || key == MenuKey.PreviousTab)
            {
                if (Screen.Tabs == null || Screen.Tabs.Count == 0)
                {
                    return false;
                }

                SelectTab(((_tab + (key == MenuKey.NextTab ? 1 : -1)) % Screen.Tabs.Count + Screen.Tabs.Count) % Screen.Tabs.Count);
                return true;
            }

            if (Screen.Template == ScreenTemplate.Columns && _content != null)
            {
                return ColumnsKey(key);
            }

            if (_content != null)
            {
                if (_content.FocusChild < 0 && (key == MenuKey.Up || key == MenuKey.Down))
                {
                    _content.Enter(key == MenuKey.Down);
                    return true;
                }

                return _content.Key(key);
            }

            if (_focus >= 0 && _focus < _widgets.Count && _widgets[_focus].Key(key))
            {
                return true;
            }

            // Dialog buttons: any arrow moves along the row.
            int step = key == MenuKey.Left || key == MenuKey.Up ? -1 : key == MenuKey.Right || key == MenuKey.Down ? 1 : 0;
            if (step == 0)
            {
                return false;
            }

            for (int n = 1; n <= _widgets.Count; n++)
            {
                int i = (((_focus < 0 ? (step > 0 ? -1 : 0) : _focus) + (step * n)) % _widgets.Count + _widgets.Count) % _widgets.Count;
                if (_widgets[i].Focusable && _widgets[i] is ButtonView)
                {
                    _focus = i;
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when <paramref name="at"/> is on the box.</summary>
        public bool Contains(Vector2 at) => _boxRect.Contains(In(at));

        /// <summary>Selects tab <paramref name="i"/> (rebuilds the content column).</summary>
        public void SelectTab(int i)
        {
            if (Screen.Tabs == null || i < 0 || i >= Screen.Tabs.Count || i == _tab)
            {
                return;
            }

            _tab = i;
            bool dark = _env.Look.Dark;
            _env.Look.Dark = _env.Dark;
            try
            {
                if (_tabPane != null)
                {
                    // A columns screen keeps its other panes (their scroll, their focus): only the tab pane is rebuilt.
                    _env.OpenList?.Close();
                    ShowPopup(false);
                    int at = _widgets.IndexOf(_tabPane);
                    _panes.Remove(_tabPane);
                    _env.Factory.Release(_tabPane);
                    _held = null;
                    _tabPane = NewTabPane();
                    _widgets[at] = _tabPane;
                    _panes.Add(_tabPane);
                    _content = _tabPane;
                }
                else
                {
                    ReleaseWidgets();
                    BuildContent();
                }

                Layout();
            }
            finally
            {
                _env.Look.Dark = dark;
            }
        }

        /// <summary>Releases everything (pooled parts go back) and destroys its objects.</summary>
        public void Dispose()
        {
            ReleaseWidgets();
            foreach (TextMeshProUGUI t in _tabLabels)
            {
                _env.Texts.Return(t);
            }

            _tabLabels.Clear();
            _hint?.Dispose();
            _hint = null;
            ShowPopup(false);
            if (_title != null)
            {
                _env.Texts.Return(_title);
                _title = null;
            }

            if (_root != null) // already gone when the whole scene is torn down (leaving Play mode)
            {
                Drop(_root.gameObject);
            }
        }

        private void Build()
        {
            if (Screen.Title != null)
            {
                _title = _env.Texts.Get(_box);
                _title.alignment = TextAlignmentOptions.Center;
            }

            if ((Screen.Template == ScreenTemplate.TabbedForm || Screen.Template == ScreenTemplate.Columns) && Screen.Tabs != null)
            {
                for (int i = 0; i < Screen.Tabs.Count; i++)
                {
                    TextMeshProUGUI t = _env.Texts.Get(_box);
                    t.alignment = TextAlignmentOptions.Center;
                    _tabLabels.Add(t);
                }
            }

            BuildContent();
            Layout();
        }

        private void BuildContent()
        {
            if (Screen.Template == ScreenTemplate.Dialog)
            {
                foreach (WidgetDef d in Screen.Widgets ?? Array.Empty<WidgetDef>())
                {
                    if (_env.Actions.Holds(d.VisibleIf))
                    {
                        _widgets.Add(_env.Factory.Create(d, _env, _box));
                    }
                }

                _focus = -1;
                return;
            }

            if (Screen.Template == ScreenTemplate.Columns)
            {
                BuildColumns();
                return;
            }

            if (Screen.Template == ScreenTemplate.Roll)
            {
                foreach (WidgetDef d in Screen.Widgets ?? Array.Empty<WidgetDef>())
                {
                    if (_env.Actions.Holds(d.VisibleIf))
                    {
                        _widgets.Add(_env.Factory.Create(d, _env, _box));
                    }
                }

                return;
            }

            IReadOnlyList<WidgetDef> defs = Screen.Template == ScreenTemplate.TabbedForm && Screen.Tabs != null && Screen.Tabs.Count > 0
                ? Screen.Tabs[_tab].Widgets
                : Screen.Widgets;
            var column = new WidgetDef { Id = Screen.Id + ".content", Kind = WidgetKind.ScrollView, Scroll = ScrollAxis.Vertical, ScrollBar = ScrollBarMode.Auto };
            _content = (ScrollViewWidget)_env.Factory.Create(column, _env, _box, defs ?? Array.Empty<WidgetDef>());
            _widgets.Add(_content);
            _panes.Add(_content);
            if (Screen.Template == ScreenTemplate.Backdrop)
            {
                foreach (WidgetDef d in Screen.Footer ?? Array.Empty<WidgetDef>())
                {
                    if (_env.Actions.Holds(d.VisibleIf))
                    {
                        WidgetView view = _env.Factory.Create(d, _env, _box);
                        _widgets.Add(view);
                        _corner.Add(view);
                    }
                }
            }
        }

        // A columns screen: its widgets (panes) left to right, its tabs as the last pane, its footer.
        private void BuildColumns()
        {
            foreach (WidgetDef d in Screen.Widgets ?? Array.Empty<WidgetDef>())
            {
                if (_env.Actions.Holds(d.VisibleIf))
                {
                    WidgetView view = _env.Factory.Create(d, _env, _box);
                    _widgets.Add(view);
                    if (view is ScrollViewWidget pane)
                    {
                        _panes.Add(pane);
                    }
                }
            }

            if (Screen.Tabs != null && Screen.Tabs.Count > 0)
            {
                _tabPane = NewTabPane();
                _widgets.Add(_tabPane);
                _panes.Add(_tabPane);
            }

            BuildFooter();
            _content = _tabPane ?? (_panes.Count > 0 ? _panes[0] : null);
        }

        // A columns screen's header and footer widgets that show now, after its panes.
        private void BuildFooter()
        {
            _footerShown.Clear();
            AddFooter(Screen.Header, true);
            AddFooter(Screen.Footer, false);
        }

        private void AddFooter(IReadOnlyList<WidgetDef> defs, bool header)
        {
            for (int i = 0; defs != null && i < defs.Count; i++)
            {
                bool shown = _env.Actions.Holds(defs[i].VisibleIf);
                _footerShown.Add(shown);
                if (!shown)
                {
                    continue;
                }

                WidgetView view = _env.Factory.Create(defs[i], _env, _box);
                _widgets.Add(view);
                _footer.Add(view);
                if (header)
                {
                    _header.Add(view);
                }
            }
        }

        // The conditions of a columns screen's header and footer changed since they were made (the skirmish: Start / Watch).
        private bool FooterChanged()
        {
            if (Screen.Template != ScreenTemplate.Columns)
            {
                return false;
            }

            int at = 0;
            return Differs(Screen.Header, ref at) || Differs(Screen.Footer, ref at);
        }

        private bool Differs(IReadOnlyList<WidgetDef> defs, ref int at)
        {
            for (int i = 0; defs != null && i < defs.Count; i++, at++)
            {
                if (_env.Actions.Holds(defs[i].VisibleIf) != _footerShown[at])
                {
                    return true;
                }
            }

            return false;
        }

        // The panes stay as they are (scroll, focus, an open dropdown); the pointer or the keys stay on the same place of the footer.
        private void RebuildFooter()
        {
            int focused = _footerHover != null ? _footer.IndexOf(_footerHover) : -1;
            foreach (WidgetView w in _footer)
            {
                if (_held == w)
                {
                    _held = null;
                }

                _widgets.Remove(w);
                _env.Factory.Release(w);
            }

            _footer.Clear();
            _header.Clear();
            _footerHover = null;
            BuildFooter();
            if (focused >= 0 && focused < _footer.Count)
            {
                _footerHover = _footer[focused];
            }

            Layout();
        }

        private ScrollViewWidget NewTabPane()
        {
            var def = new WidgetDef { Id = Screen.Id + ".tab", Kind = WidgetKind.Pane, Scroll = ScrollAxis.Vertical, ScrollBar = ScrollBarMode.Auto, Max = 0 };
            var pane = (ScrollViewWidget)_env.Factory.Create(def, _env, _box, Screen.Tabs[_tab].Widgets ?? Array.Empty<WidgetDef>());
            pane.HeaderHeight = ColumnsTabs;
            return pane;
        }

        private void ReleaseWidgets()
        {
            foreach (WidgetView w in _widgets)
            {
                _env.Factory.Release(w);
            }

            _widgets.Clear();
            _panes.Clear();
            _footer.Clear();
            _header.Clear();
            _corner.Clear();
            _tabPane = null;
            _footerHover = null;
            _content = null;
            _held = null;
            _focus = -1;
            _env.OpenList = null;
            _env.Editing = null;
            ShowPopup(false);
        }

        private void Layout()
        {
            if (Screen.Template == ScreenTemplate.Dialog)
            {
                LayoutDialog();
            }
            else if (Screen.Template == ScreenTemplate.Columns)
            {
                LayoutColumns();
            }
            else if (Screen.Template == ScreenTemplate.Roll)
            {
                // The whole view, every widget over all of it.
                _boxRect = new Rect(Vector2.zero, _view);
                foreach (WidgetView w in _widgets)
                {
                    w.Place(new Rect(Vector2.zero, _view));
                }
            }
            else
            {
                LayoutBox();
            }

            PlaceBox();
            _dirty = true;
        }

        private void LayoutBox()
        {
            float width;
            float maxHeight = _view.y - (Screen.Height > 0 ? 12f : 40f); // one that asks for a height takes nearly the whole view
            float top = 0f;
            switch (Screen.Template)
            {
                case ScreenTemplate.TabbedForm:
                    width = 520f;
                    break;
                case ScreenTemplate.GridPicker:
                    width = 480f;
                    break;
                case ScreenTemplate.InfoPanel:
                    width = 560f;
                    break;
                case ScreenTemplate.Backdrop:
                    width = 300f;
                    top = (_logo != null ? _logo.rectTransform.sizeDelta.y : 0f) + 24f;
                    maxHeight = _view.y - top - 24f;
                    break;
                default:
                    width = 320f;
                    break;
            }

            if (_env.FrontEnd && Screen.Template != ScreenTemplate.Backdrop)
            {
                top = FrontEndTop; // below the logo, as the original's menus (level list at about 35 % of the height)
                maxHeight = _view.y - top - 16f;
            }

            width = Mathf.Min(width, _view.x - 16f);
            float inner = width - (2f * Padding);
            float y = Padding;
            if (_title != null)
            {
                _env.Look.Style(_title, MenuTextRole.Title, MenuLook.TitleSize);
                _title.text = _env.Look.Get(Screen.Title);
                TextPool.Place(_title, new Rect(Padding, y, inner, 30f));
                y += 34f;
            }

            _tabRects.Clear();
            if (_tabLabels.Count > 0)
            {
                float w = inner / _tabLabels.Count;
                for (int i = 0; i < _tabLabels.Count; i++)
                {
                    var r = new Rect(Padding + (i * w), y, w, TabHeight);
                    _tabRects.Add(r);
                    TextPool.Place(_tabLabels[i], r);
                }

                y += TabHeight + 6f;
            }

            float wanted = 0f;
            foreach (WidgetView child in _content.Children)
            {
                wanted += child.Measure(inner) + 2f;
            }

            bool fixedHeight = Screen.Template == ScreenTemplate.TabbedForm || Screen.Template == ScreenTemplate.InfoPanel
                || Screen.Template == ScreenTemplate.GridPicker;
            float contentHeight = fixedHeight ? Mathf.Min(maxHeight, Screen.Height > 0 ? Screen.Height : 380f) - y - Padding : Mathf.Min(wanted, maxHeight - y - Padding);
            contentHeight = Mathf.Max(24f, contentHeight);
            _content.Place(new Rect(Padding, y, inner, contentHeight));
            float height = y + contentHeight + Padding;
            _boxRect = new Rect(Mathf.Round((_view.x - width) * 0.5f), Mathf.Round(top > 0f ? top : (_view.y - height) * 0.5f), width, height);
            PlaceCorner();
        }

        // A backdrop screen's footer: one line each, stacked up from the view's bottom-left corner (box coordinates).
        private void PlaceCorner()
        {
            const float Margin = 12f;
            float width = Mathf.Min(CornerWidth, _view.x - (2f * Margin));
            float y = _view.y - Margin;
            for (int i = _corner.Count - 1; i >= 0; i--)
            {
                _corner[i].Refresh(false);
                float height = Mathf.Ceil(_corner[i].Measure(width));
                y -= height;
                _corner[i].Place(Local(new Rect(Margin, Mathf.Round(y), width, height)));
            }
        }

        // Columns at the reference height: title, panes side by side (fixed widths, growing ones, the rest to the tab pane), footer.
        private void LayoutColumns()
        {
            float w = _view.x, h = _view.y;
            if (Boxed)
            {
                // In game a sized screen is a centred box over the dimmed match (the pause menu's Save / Load).
                w = Mathf.Min(Screen.Width, _view.x - (2f * BoxMargin));
                h = Mathf.Min(Screen.Height, _view.y - (2f * BoxMargin));
            }

            _boxRect = new Rect(Mathf.Round((_view.x - w) * 0.5f), Mathf.Round((_view.y - h) * 0.5f), w, h);
            if (_title != null)
            {
                _env.Look.Style(_title, MenuTextRole.Title, MenuLook.TitleSize + 8f);
                _title.alignment = TextAlignmentOptions.MidlineLeft;
                _title.text = _env.Look.Get(Screen.Title);
                TextPool.Place(_title, new Rect(ColumnsPadding + 4f, ColumnsPadding, w - (2f * ColumnsPadding), ColumnsTitle));
            }

            // Header widgets: right-aligned on the title row, left to right.
            float hx = w - ColumnsPadding;
            for (int i = _header.Count - 1; i >= 0; i--)
            {
                _header[i].Refresh(false);
                float hw = _header[i] is ButtonView hb ? Mathf.Max(160f, Mathf.Ceil(hb.PreferredWidth) + 40f) : Mathf.Min(520f, w * 0.4f);
                float hh = _header[i] is ButtonView ? ColumnsTitle - 6f : Mathf.Min(ColumnsTitle, _header[i].Measure(hw));
                hx -= hw;
                _header[i].Place(new Rect(Mathf.Round(hx), Mathf.Round(ColumnsPadding + ((ColumnsTitle - hh) * 0.5f)), Mathf.Round(hw), hh));
                hx -= ColumnsGap;
            }

            float top = ColumnsPadding + ColumnsTitle + (ColumnsGap * 0.5f);
            float bottom = h - ColumnsPadding - ColumnsFooter - ColumnsGap;
            float height = Mathf.Max(60f, bottom - top);

            // Widths: fixed panes, the tab pane's minimum, then growth (up to max) and the rest to the flexible ones.
            int count = _panes.Count;
            var widths = new float[count];
            float used = ColumnsGap * Mathf.Max(0, count - 1);
            int flexible = 0;
            for (int i = 0; i < count; i++)
            {
                WidgetDef d = _panes[i].Def;
                widths[i] = _panes[i] == _tabPane ? 0f : d.Width;
                used += widths[i];
                flexible += widths[i] <= 0f ? 1 : 0;
            }

            float tabMin = _tabPane != null ? ColumnsTabMin : 0f;
            float room = w - (2f * ColumnsPadding) - used - tabMin;
            for (int i = 0; i < count && room > 0f; i++)
            {
                WidgetDef d = _panes[i].Def;
                if (_panes[i] != _tabPane && d.Width > 0 && d.Max > d.Width)
                {
                    float grow = Mathf.Min(d.Max - d.Width, room);
                    widths[i] += grow;
                    room -= grow;
                }
            }

            float rest = w - (2f * ColumnsPadding) - (ColumnsGap * Mathf.Max(0, count - 1));
            for (int i = 0; i < count; i++)
            {
                rest -= widths[i];
            }

            float x = ColumnsPadding;
            for (int i = 0; i < count; i++)
            {
                if (widths[i] <= 0f)
                {
                    widths[i] = Mathf.Max(120f, rest / Mathf.Max(1, flexible));
                }

                _panes[i].Place(new Rect(Mathf.Round(x), Mathf.Round(top), Mathf.Round(widths[i]), Mathf.Round(height)));
                x += widths[i] + ColumnsGap;
            }

            _tabRects.Clear();
            if (_tabPane != null && _tabLabels.Count > 0)
            {
                Rect band = _tabPane.Header;
                float tw = Mathf.Min(320f, band.width / _tabLabels.Count);
                for (int i = 0; i < _tabLabels.Count; i++)
                {
                    var r = new Rect(band.x + (i * tw), band.y, tw - 4f, band.height - 4f);
                    _tabRects.Add(r);
                    TextPool.Place(_tabLabels[i], r);
                }
            }

            // Footer: buttons as wide as their labels (at least 180), texts share the rest, left to right.
            float fy = h - ColumnsPadding - ColumnsFooter;
            float fixedWidth = 0f;
            int texts = 0;
            int first = _header.Count, count2 = _footer.Count - first;
            var fw = new float[_footer.Count];
            for (int i = first; i < _footer.Count; i++)
            {
                _footer[i].Refresh(false);
                fw[i] = _footer[i] is ButtonView b ? Mathf.Max(180f, Mathf.Ceil(b.PreferredWidth) + 48f) : 0f;
                fixedWidth += fw[i];
                texts += fw[i] <= 0f ? 1 : 0;
            }

            float textWidth = Mathf.Max(80f, (w - (2f * ColumnsPadding) - fixedWidth - (ColumnsGap * Mathf.Max(0, count2 - 1))) / Mathf.Max(1, texts));
            float fx = ColumnsPadding;
            for (int i = first; i < _footer.Count; i++)
            {
                float width = fw[i] > 0f ? fw[i] : textWidth;
                float lineHeight = fw[i] > 0f ? ColumnsFooter : Mathf.Min(ColumnsFooter, _footer[i].Measure(width));
                _footer[i].Place(new Rect(Mathf.Round(fx), Mathf.Round(fy + ((ColumnsFooter - lineHeight) * 0.5f)), Mathf.Round(width), lineHeight)); // a text centred on the buttons' line
                fx += width + ColumnsGap;
            }
        }

        /// <summary>True while the keyboard is on the footer (a columns screen).</summary>
        public bool InFooter => _footerHover != null && _footerKeys;

        private bool _footerKeys;

        // A columns screen's keys: the pane under focus first; Down past its end goes to the footer (Back / Start), Left / Right
        // nobody used move to the next pane; in the footer Left / Right move along the buttons, Up goes back, Accept presses.
        private bool ColumnsKey(MenuKey key)
        {
            if (_footerHover != null && _footerKeys)
            {
                switch (key)
                {
                    case MenuKey.Left:
                    case MenuKey.Right:
                        int at = _footer.IndexOf(_footerHover), step = key == MenuKey.Right ? 1 : -1;
                        for (int i = at + step; i >= 0 && i < _footer.Count; i += step)
                        {
                            if (_footer[i] is ButtonView && _footer[i].Focusable)
                            {
                                _footerHover = _footer[i];
                                break;
                            }
                        }

                        return true;
                    case MenuKey.Up:
                        _footerHover = null;
                        _footerKeys = false;
                        _content.Enter(false);
                        return true;
                    case MenuKey.Down:
                        return true;
                    default:
                        return _footerHover.Key(key);
                }
            }

            _footerKeys = false;
            if (_content.FocusChild < 0 && (key == MenuKey.Up || key == MenuKey.Down))
            {
                _content.Enter(key == MenuKey.Down);
                return true;
            }

            if (_content.Key(key))
            {
                return true;
            }

            if (key == MenuKey.Down)
            {
                WidgetView button = FooterButton();
                if (button != null)
                {
                    _footerHover = button;
                    _footerKeys = true;
                    _content.Leave();
                    return true;
                }
            }

            if ((key == MenuKey.Left || key == MenuKey.Right) && _panes.Count > 1)
            {
                int i = _panes.IndexOf(_content) + (key == MenuKey.Right ? 1 : -1);
                if (i >= 0 && i < _panes.Count)
                {
                    _content.Leave();
                    _content = _panes[i];
                    _content.Enter(true);
                }

                return true;
            }

            return false;
        }

        // The footer button the keyboard lands on: the last one that can run (Start), else any.
        private WidgetView FooterButton()
        {
            WidgetView any = null;
            for (int i = _footer.Count - 1; i >= 0; i--)
            {
                if (_footer[i] is ButtonView && _footer[i].Focusable)
                {
                    if (_footer[i].Enabled)
                    {
                        return _footer[i];
                    }

                    any = any ?? _footer[i];
                }
            }

            return any;
        }

        private ScrollViewWidget PaneAt(Vector2 local)
        {
            foreach (ScrollViewWidget pane in _panes)
            {
                if (pane.Rect.Contains(local))
                {
                    return pane;
                }
            }

            return null;
        }

        private WidgetView FooterAt(Vector2 local)
        {
            foreach (WidgetView w in _footer)
            {
                if (w.Rect.Contains(local) && w.Focusable)
                {
                    return w;
                }
            }

            return null;
        }

        // Virtual px in, layout px; layout px out, virtual px (a columns screen is scaled).
        private Vector2 In(Vector2 at) => at / _scale;

        private Rect Out(Rect r) => new Rect(r.position * _scale, r.size * _scale);

        private void LayoutDialog()
        {
            TextView body = null;
            var buttons = new List<ButtonView>(3);
            foreach (WidgetView w in _widgets)
            {
                w.Refresh(false);
                if (w is TextView t && body == null)
                {
                    body = t;
                }
                else if (w is ButtonView b)
                {
                    buttons.Add(b);
                }
            }

            float cw = 8f, ch = 12f;
            Vector2 textSize = Vector2.zero;
            if (body != null)
            {
                float maxWidth = Mathf.Max(64f, _view.x * 0.6f);
                Vector2 wanted = body.Preferred(maxWidth);
                textSize = new Vector2(Mathf.Ceil(Mathf.Min(maxWidth, wanted.x)), 0f);
                textSize.y = Mathf.Ceil(body.Preferred(textSize.x).y);
                Vector2 a = body.Preferred("A");
                cw = Mathf.Max(1f, a.x);
                ch = Mathf.Max(1f, a.y);
            }

            var labels = new float[buttons.Count];
            for (int i = 0; i < buttons.Count; i++)
            {
                labels[i] = Mathf.Ceil(buttons[i].PreferredWidth);
            }

            MessageBoxLayout.Box box = MessageBoxLayout.Layout(textSize, labels, cw, ch, new Rect(0f, 0f, _view.x, _view.y));
            var rects = new Rect[buttons.Count];
            MessageBoxLayout.Buttons(box, labels, cw, rects);
            _boxRect = box.Rect;
            body?.Place(Local(box.Text));
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].Place(Local(rects[i]));
            }
        }

        private Rect Local(Rect r) => new Rect(r.x - _boxRect.x, r.y - _boxRect.y, r.width, r.height);

        private void PlaceBox()
        {
            Rect to = _boxRect;
            Rect at = to;
            if (_hasOrigin && _grow < 1f)
            {
                at = new Rect(Mathf.Lerp(_origin.x, to.x, _grow), Mathf.Lerp(_origin.y, to.y, _grow), Mathf.Lerp(_origin.width, to.width, _grow),
                    Mathf.Lerp(_origin.height, to.height, _grow));
            }

            _box.anchoredPosition = new Vector2(at.x, -at.y);
            _box.sizeDelta = to.size;
            _box.localScale = new Vector3(at.width / Mathf.Max(1f, to.width), at.height / Mathf.Max(1f, to.height), 1f);
            _dirty = true;
        }

        private void Refresh()
        {
            _dirty = false;
            bool shown = _grow >= 1f;
            if (_title != null)
            {
                _env.Look.Style(_title, MenuTextRole.Title, MenuLook.TitleSize + (_tabPane != null || _panes.Count > 1 ? 8f : 0f));
                string title = _env.Look.Get(Screen.Title);
                if (_title.text != title)
                {
                    _title.text = title;
                }
            }

            for (int i = 0; i < _tabLabels.Count; i++)
            {
                MenuTextRole role = _tabPane != null ? MenuTextRole.Ink : i == _tab || i == _tabHover ? MenuTextRole.Highlight : MenuTextRole.Normal; // framed tabs show the selection by their fill: the lit roles' big shadow does not sit on one
                _env.Look.Style(_tabLabels[i], role, _tabPane != null ? MenuLook.ItemSize : MenuLook.SmallSize + 4f);
                string t = _env.Look.Get(Screen.Tabs[i].Title);
                if (_tabLabels[i].text != t)
                {
                    _tabLabels[i].text = t;
                }
            }

            _graphic.Clear();
            BoxStyle style = Style;
            bool dialog = Screen.Template == ScreenTemplate.Dialog;

            // Dialogs always have their box; other menus only when the context frames them (in game, not the front end).
            BoxTiles tiles = dialog ? (style.Tiles != BoxTiles.None ? style.Tiles : BoxTiles.FeBoxes)
                : style.Frame && Screen.Template != ScreenTemplate.Roll ? style.Tiles : BoxTiles.None;
            var whole = new Rect(0f, 0f, _boxRect.width, _boxRect.height);
            if (Solid)
            {
                // An in-game columns screen is opaque: a dark base, the slab at full strength, a gold edge (the mock-up's).
                _graphic.Fill(new Rect(4f, 4f, whole.width - 8f, whole.height - 8f), SolidBase);
                _graphic.Box(tiles != BoxTiles.None ? tiles : BoxTiles.Slab, whole, new Color32(255, 255, 255, 255));
                ScrollViewWidget.Outline(_graphic, new Rect(6f, 6f, whole.width - 12f, whole.height - 12f), new Color32(0xc9, 0xa2, 0x4a, 255), 2f);
            }
            else
            {
                _graphic.Box(tiles, whole, new Color32(255, 255, 255, (byte)Mathf.Clamp(style.Opacity, 0, 255)));
            }
            UpdateDim(style, dialog);
            if (Screen.Template != ScreenTemplate.Dialog)
            {
                if (_tabRects.Count > 0 && _tabPane == null)
                {
                    Rect sel = _tabRects[_tab];
                    _graphic.Fill(new Rect(sel.x + 6f, sel.yMax - 2f, sel.width - 12f, 2f), new Color32(0xf3, 0xdb, 0x9b, 255));
                }
            }

            for (int i = 0; i < _widgets.Count; i++)
            {
                WidgetView w = _widgets[i];
                w.Enabled = _env.Actions.Holds(w.Def.EnabledIf);
                bool focused = _footer.Contains(w) ? w == _footerHover : _content != null || i == _focus;
                w.Refresh(focused);
                if (shown || _content != null)
                {
                    w.Draw(_graphic, focused);
                }
            }

            if (_tabPane != null)
            {
                // Tabs over the tab pane: framed, the selected one lit (drawn after the panes' panels).
                for (int i = 0; i < _tabRects.Count; i++)
                {
                    Rect r = _tabRects[i];
                    _graphic.Fill(r, i == _tab ? new Color32(0x55, 0x38, 0x14, 235) : new Color32(0x2e, 0x1e, 0x0c, 220));
                    if (i == _tab)
                    {
                        _graphic.Fill(new Rect(r.x + 1f, r.yMax - 4f, r.width - 2f, 3f), new Color32(0xf0, 0xc3, 0x5a, 255)); // the selected tab's gold edge
                    }

                    ScrollViewWidget.Outline(_graphic, r, i == _tab || i == _tabHover ? new Color32(0xf0, 0xc3, 0x5a, 255) : ScrollViewWidget.PaneLine, 1f);
                }
            }

            foreach (WidgetView w in _footer)
            {
                if (w is ButtonView)
                {
                    // Footer buttons are framed (the mock-up's Back / Start), greyed when they cannot run.
                    Rect r = new Rect(w.Rect.x, w.Rect.y + 4f, w.Rect.width, w.Rect.height - 8f);
                    bool lit = w == _footerHover && w.Enabled;
                    _graphic.Fill(r, !w.Enabled ? new Color32(0x3a, 0x30, 0x24, 200) : lit ? new Color32(0x9a, 0x6b, 0x1f, 240) : new Color32(0x4a, 0x32, 0x15, 235));
                    ScrollViewWidget.Outline(_graphic, r, w.Enabled ? new Color32(0xf0, 0xc3, 0x5a, 255) : ScrollViewWidget.PaneLine, 2f);
                }
            }

            UpdatePopup(style);

            // A growing dialog shows only its slab: its texts appear once it is full size.
            if (Screen.Template == ScreenTemplate.Dialog && shown != _labelsShown)
            {
                _labelsShown = shown;
                foreach (TMP_Text t in _box.GetComponentsInChildren<TMP_Text>(true))
                {
                    t.enabled = shown;
                }
            }
        }

        // A sized columns screen opened in game: a centred box, not the whole view.
        private bool Boxed => Screen.Template == ScreenTemplate.Columns && !_env.FrontEnd && Screen.Width > 0 && Screen.Height > 0;

        /// <summary>True when the box is drawn opaque: a columns screen in game (Save / Load from the pause menu).</summary>
        public bool Solid => Screen.Template == ScreenTemplate.Columns && !_env.FrontEnd;

        private BoxStyle Style => _env.Box ?? BoxStyle.Default(_env.FrontEnd ? BoxContext.FrontEnd : BoxContext.InGame);

        // The world behind an in-game menu dims a little (screens.json boxes dim): one dim, under the menu shown.
        private void UpdateDim(BoxStyle style, bool dialog)
        {
            bool on = !_env.FrontEnd && !dialog && style.Dim > 0 && !Covered;
            if (on && _dim == null)
            {
                RectTransform rt = NewRect("Dim", _root);
                rt.SetAsFirstSibling();
                _dim = rt.gameObject.AddComponent<Image>();
                _dim.raycastTarget = false;
            }

            if (_dim != null)
            {
                _dim.rectTransform.sizeDelta = _view;
                _dim.color = new Color32(0, 0, 0, (byte)Mathf.Clamp(style.Dim, 0, 255));
                if (_dim.enabled != on)
                {
                    _dim.enabled = on;
                }
            }
        }

        /// <summary>Commands in the box's own graphic (tests: a frameless menu draws none).</summary>
        internal int BoxCommands => _graphic.CommandCount;

        /// <summary>The dim behind it is on.</summary>
        internal bool Dimmed => _dim != null && _dim.enabled;

        /// <summary>The open dropdown's list, virtual px (empty when none).</summary>
        public Rect PopupRect => _env.OpenList != null ? Out(_popupRect) : Rect.zero;

        private float PopupRowHeight => _env.OpenList != null && _env.OpenList.HasImages ? PopupImageRow : _env.Dark ? 30f : 20f;

        /// <summary>An open list's row when its options have pictures (shaman portraits), px.</summary>
        public const float PopupImageRow = 48f;

        private const float PopupTag = 24f;
        private const float PopupInset = 8f;
        private const int PopupMaxRows = 8;

        private Rect PopupRows => new Rect(_popupRect.x + PopupInset, _popupRect.y + PopupInset, _popupRect.width - (2f * PopupInset), _popupRows * PopupRowHeight);

        private bool PopupScrolls => _env.OpenList != null && _env.OpenList.OptionCount > _popupRows;

        private Rect PopupBar => PopupScrolls
            ? new Rect(PopupRows.xMax - ScrollBarLook.Thickness, PopupRows.y, ScrollBarLook.Thickness, PopupRows.height)
            : Rect.zero;

        private int PopupRowAt(Vector2 at)
        {
            Rect rows = PopupRows;
            if (_env.OpenList == null || !rows.Contains(at) || PopupBar.Contains(at))
            {
                return -1;
            }

            int i = _popupFirst + (int)((at.y - rows.y) / PopupRowHeight);
            return i < _env.OpenList.OptionCount ? i : -1;
        }

        private void ScrollPopup(int rows)
        {
            if (_env.OpenList != null)
            {
                _popupFirst = Mathf.Clamp(_popupFirst + rows, 0, Mathf.Max(0, _env.OpenList.OptionCount - _popupRows));
            }
        }

        // An open dropdown: its options in a list-frame box over everything of the screen (under the pointer), sized to them,
        // below its value (above when it does not fit), up to 8 rows and a bar.
        private void UpdatePopup(BoxStyle style)
        {
            SelectorView open = _env.OpenList;
            if (open == null || Covered || _content == null)
            {
                ShowPopup(false);
                return;
            }

            if (_popup == null)
            {
                _popup = NewRect("Dropdown", _root);
                _popup.sizeDelta = _view;
                _popupGraphic = _popup.gameObject.AddComponent<MenuGraphic>();
                _popupGraphic.raycastTarget = false;
                _popupGraphic.Use(_env.Look.Atlas);
            }

            _popup.SetAsLastSibling();
            _popup.gameObject.SetActive(true);
            int count = open.OptionCount;
            _popupRows = Mathf.Min(count, PopupMaxRows);
            while (_popupLabels.Count < _popupRows)
            {
                TextMeshProUGUI t = _env.Texts.Get(_popup);
                t.alignment = TextAlignmentOptions.Center;
                _popupLabels.Add(t);
            }

            while (_popupLabels.Count > _popupRows)
            {
                _env.Texts.Return(_popupLabels[_popupLabels.Count - 1]);
                _popupLabels.RemoveAt(_popupLabels.Count - 1);
            }

            while (_popupTags.Count < _popupRows)
            {
                TextMeshProUGUI t = _env.Texts.Get(_popup);
                t.alignment = TextAlignmentOptions.Center;
                _popupTags.Add(t);
            }

            while (_popupTags.Count > _popupRows)
            {
                _env.Texts.Return(_popupTags[_popupTags.Count - 1]);
                _popupTags.RemoveAt(_popupTags.Count - 1);
            }

            // Bring the highlighted option into view when it moves (keys, opening); the wheel scrolls freely past it.
            if (_popupWidthOf != open)
            {
                _popupFocusSeen = -1; // another list opened straight over this one
            }

            if (open.OpenFocus != _popupFocusSeen)
            {
                _popupFocusSeen = open.OpenFocus;
                if (open.OpenFocus < _popupFirst)
                {
                    _popupFirst = open.OpenFocus;
                }
                else if (open.OpenFocus >= _popupFirst + _popupRows)
                {
                    _popupFirst = open.OpenFocus - _popupRows + 1;
                }
            }

            _popupFirst = Mathf.Clamp(_popupFirst, 0, Mathf.Max(0, count - _popupRows));
            float textWidth = 0f;
            for (int i = 0; i < _popupLabels.Count; i++)
            {
                TextMeshProUGUI t = _popupLabels[i];
                int option = _popupFirst + i;
                _env.Look.Style(t, option == open.OpenFocus ? MenuTextRole.Highlight : MenuTextRole.Normal, MenuLook.SmallSize + (_env.Dark ? 4f : 2f));
                t.alpha = open.OptionEnabled(option) ? 1f : 0.35f; // a swatch picker's taken options
                string text = open.OptionText(open.Options[option]);
                if (t.text != text)
                {
                    t.text = text;
                }

                textWidth = Mathf.Max(textWidth, t.GetPreferredValues(text).x);
                MenuTag? tag = open.OptionTag(option);
                _env.Look.Style(_popupTags[i], MenuTextRole.Ink, MenuLook.SmallSize + 2f);
                string tagText = tag.HasValue ? tag.Value.Text : string.Empty;
                if (_popupTags[i].text != tagText)
                {
                    _popupTags[i].text = tagText;
                }
            }

            // The list is as wide as its longest option, whichever ones show (measured once per opened list).
            if (_popupWidthOf != open || _popupWidthCount != count)
            {
                _popupWidthOf = open;
                _popupWidthCount = count;
                _popupTextWidth = 0f;
                if (_popupLabels.Count > 0)
                {
                    TextMeshProUGUI probe = _popupLabels[0];
                    for (int option = 0; option < count; option++)
                    {
                        _popupTextWidth = Mathf.Max(_popupTextWidth, probe.GetPreferredValues(open.OptionText(open.Options[option])).x);
                    }
                }
            }

            textWidth = Mathf.Max(textWidth, _popupTextWidth);
            ScrollViewWidget owner = _content;
            foreach (ScrollViewWidget pane in _panes)
            {
                if (pane.Holds(open))
                {
                    owner = pane;
                    break;
                }
            }

            Rect anchor = owner.ToBox(open.ValueRect);
            anchor.position += _boxRect.position;
            float bar = count > _popupRows ? ScrollBarLook.Thickness + 4f : 0f;
            float chips = HasChips(open) || open.HasImages ? PopupRowHeight : 0f;
            float tags = HasTags(open) ? PopupTag + 6f : 0f;
            float width = Mathf.Clamp(Mathf.Max(anchor.width, textWidth + 24f + bar + chips + tags) + (2f * PopupInset), 80f, _view.x - 16f);
            float height = (_popupRows * PopupRowHeight) + (2f * PopupInset);
            float x = Mathf.Clamp(anchor.center.x - (width * 0.5f), 8f, _view.x - width - 8f);
            float y = anchor.yMax + height <= _view.y - 8f ? anchor.yMax : Mathf.Max(8f, anchor.y - height);
            _popupRect = new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(width), Mathf.Round(height));

            Rect rows = PopupRows;
            for (int i = 0; i < _popupLabels.Count; i++)
            {
                TextPool.Place(_popupLabels[i], new Rect(rows.x + chips, rows.y + (i * PopupRowHeight), rows.width - bar - chips - tags, PopupRowHeight));
                TextPool.Place(_popupTags[i], TagRect(rows, i, bar));
            }

            _popupGraphic.Clear();
            BoxTiles tiles = style.ListFrame(true);
            _popupGraphic.Fill(new Rect(_popupRect.x + 3f, _popupRect.y + 3f, _popupRect.width - 6f, _popupRect.height - 6f), new Color32(0xb8, 0x86, 0x30, 240)); // a parchment backing: the rows under it do not show through, its dark texts read
            _popupGraphic.Box(tiles, _popupRect, new Color32(255, 255, 255, (byte)Mathf.Clamp(Mathf.Max(style.ListOpacity, style.Opacity), 0, 255)));
            int lit = open.OpenFocus - _popupFirst;
            if (lit >= 0 && lit < _popupRows)
            {
                _popupGraphic.Fill(new Rect(rows.x, rows.y + (lit * PopupRowHeight), rows.width - bar, PopupRowHeight), new Color32(0x3a, 0x22, 0x08, 150)); // a dark band under the lit (light) text
            }

            for (int i = 0; chips > 0f && i < _popupRows; i++)
            {
                byte alpha = (byte)(open.OptionEnabled(_popupFirst + i) ? 255 : 90);
                var chip = new Rect(rows.x + 4f, rows.y + (i * PopupRowHeight) + 4f, PopupRowHeight - 8f, PopupRowHeight - 8f);
                uint? rgb = open.OptionSwatch(_popupFirst + i);
                if (rgb.HasValue)
                {
                    _popupGraphic.Fill(chip, SelectorView.Rgb(rgb.Value, alpha));
                }

                MenuImage? image = open.OptionImage(_popupFirst + i);
                if (image.HasValue)
                {
                    SelectorView.DrawImage(_popupGraphic, image.Value, chip, alpha);
                }
            }

            for (int i = 0; tags > 0f && i < _popupRows; i++)
            {
                // A taken option says who has it: the holder's seat number on a chip of its colour.
                MenuTag? tag = open.OptionTag(_popupFirst + i);
                if (tag.HasValue)
                {
                    Rect chip = TagRect(rows, i, bar);
                    _popupGraphic.Fill(chip, SelectorView.Rgb(tag.Value.Rgb));
                    ScrollViewWidget.Outline(_popupGraphic, chip, new Color32(0, 0, 0, 200), 1f);
                }
            }

            if (count > _popupRows)
            {
                ScrollBar scroll = _popupScroll;
                scroll.SetContent(count * PopupRowHeight, _popupRows * PopupRowHeight);
                scroll.ScrollTo(_popupFirst * PopupRowHeight);
                ScrollBarLook.Draw(_popupGraphic, PopupBar, scroll, true, true, !_env.FrontEnd);
            }
        }

        private void ShowPopup(bool on)
        {
            if (on || _popup == null)
            {
                return;
            }

            foreach (TextMeshProUGUI t in _popupLabels)
            {
                _env.Texts.Return(t);
            }

            _popupLabels.Clear();
            foreach (TextMeshProUGUI t in _popupTags)
            {
                _env.Texts.Return(t);
            }

            _popupTags.Clear();
            _popupFirst = 0;
            _popupWidthOf = null; // the next opened list is measured again
            _popupFocusSeen = -1;
            if (_popup.gameObject.activeSelf)
            {
                _popupGraphic.Clear();
                _popup.gameObject.SetActive(false);
            }
        }

        private Rect TagRect(Rect rows, int i, float bar) =>
            new Rect(rows.xMax - bar - PopupTag - 4f, rows.y + (i * PopupRowHeight) + ((PopupRowHeight - PopupTag) * 0.5f), PopupTag, PopupTag);

        private static bool HasTags(SelectorView open)
        {
            for (int i = 0; i < open.OptionCount; i++)
            {
                if (open.OptionTag(i).HasValue)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasChips(SelectorView open)
        {
            for (int i = 0; i < open.OptionCount; i++)
            {
                if (open.OptionSwatch(i).HasValue)
                {
                    return true;
                }
            }

            return false;
        }

        // A columns screen's background: the front end's picture, darkened under the panels (the mock-up's).
        private void BuildColumnsBack()
        {
            string index = string.IsNullOrEmpty(Screen.Background) ? "0" : Screen.Background;
            Texture2D bg = _env.Look.Sprites.Texture("Ui/FrontEnd/background-" + index);
            if (bg != null)
            {
                _backdrop = NewRect("Background", _root).gameObject.AddComponent<RawImage>();
                _backdrop.texture = bg;
                _backdrop.raycastTarget = false;
                Stretch(_backdrop.rectTransform);
                FitBackdrop();
            }
        }

        private int WidgetAt(Vector2 local, bool focusableOnly)
        {
            for (int i = 0; i < _widgets.Count; i++)
            {
                if (_widgets[i].Rect.Contains(local) && (!focusableOnly || _widgets[i].Focusable))
                {
                    return i;
                }
            }

            return -1;
        }

        private Vector2 ToBox(Vector2 at) => new Vector2(at.x - _boxRect.x, at.y - _boxRect.y);

        // The front end's picture (a roll screen's too, dimmed, without the logo: the credits).
        private void BuildBackdrop(bool withLogo)
        {
            string index = string.IsNullOrEmpty(Screen.Background) ? "0" : Screen.Background;
            Texture2D bg = _env.Look.Sprites.Texture("Ui/FrontEnd/background-" + index);
            if (bg != null)
            {
                _backdrop = NewRect("Background", _root).gameObject.AddComponent<RawImage>();
                _backdrop.texture = bg;
                _backdrop.raycastTarget = false;
                Stretch(_backdrop.rectTransform);
                FitBackdrop();
            }

            if (!withLogo)
            {
                Image dim = NewRect("Roll dim", _root).gameObject.AddComponent<Image>();
                dim.raycastTarget = false;
                dim.color = new Color32(0, 0, 0, RollDim);
                Stretch(dim.rectTransform);
                return;
            }

            LightLayer = NewRect("Light", _root);
            string lang = MenuLook.LogoLanguage(_env.Look.Text);
            Texture2D shadow = _env.Look.Sprites.Texture("Ui/FrontEnd/logo-shadow-" + lang);
            Texture2D logo = _env.Look.Sprites.Texture("Ui/FrontEnd/logo-" + lang);
            if (shadow != null)
            {
                LogoShadow = NewRect("Logo shadow", _root).gameObject.AddComponent<RawImage>();
                LogoShadow.texture = shadow;
                LogoShadow.raycastTarget = false;
                LogoShadow.rectTransform.sizeDelta = new Vector2(shadow.width, shadow.height);
            }

            if (logo != null)
            {
                _logo = NewRect("Logo", _root).gameObject.AddComponent<RawImage>();
                _logo.texture = logo;
                _logo.raycastTarget = false;
                RectTransform rt = _logo.rectTransform;
                rt.sizeDelta = new Vector2(logo.width, logo.height);
            }

            PlaceLogo();
        }

        /// <summary>
        /// The cursor light's place on this screen's box: over the box, under its texts (the original draws the light after the
        /// layout and before the text). Kept the box's first child.
        /// </summary>
        public RectTransform LightSlot { get; }

        /// <summary>The front end's light with no box above: over the background, under the logo (D19).</summary>
        public RectTransform LightLayer { get; private set; }

        /// <summary>The logo's shadow (backdrops), or null.</summary>
        public RawImage LogoShadow { get; private set; }

        /// <summary>The logo's rect, virtual px (backdrops; zero without a logo).</summary>
        public Rect LogoRect { get; private set; }

        private void PlaceLogo()
        {
            if (_logo == null)
            {
                return;
            }

            Vector2 size = _logo.rectTransform.sizeDelta;
            LogoRect = new Rect(Mathf.Round((_view.x - size.x) * 0.5f), 20f, size.x, size.y);
            _logo.rectTransform.anchoredPosition = new Vector2(LogoRect.x, -LogoRect.y);
            if (LogoShadow != null)
            {
                LogoShadow.rectTransform.anchoredPosition = _logo.rectTransform.anchoredPosition;
            }
        }

        // The 640 × 480 picture fills the view without stretching: cropped to the view's aspect, centred.
        private void FitBackdrop()
        {
            if (_backdrop == null || _backdrop.texture == null || _view.y <= 0f)
            {
                return;
            }

            float picture = _backdrop.texture.width / (float)_backdrop.texture.height, view = _view.x / _view.y;
            _backdrop.uvRect = view >= picture
                ? new Rect(0f, (1f - (picture / view)) * 0.5f, 1f, picture / view)
                : new Rect((1f - (view / picture)) * 0.5f, 0f, view / picture, 1f);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // Destroys o (immediately outside play mode: edit-mode tests).
        internal static void Drop(UnityEngine.Object o)
        {
            if (o == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(o);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(o);
            }
        }

        internal static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            return rt;
        }
    }
}
