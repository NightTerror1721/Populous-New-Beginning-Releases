using System.Collections.Generic;
using Populous.Data.Ui;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// Its children side by side on one line (plan F17.3, the Load mock-up's "chips · sort" and "search · autosaves" lines):
    /// a child with a <c>width</c> keeps it, the others share the rest. A press goes to the child under it; the keys to
    /// the focused child, then Left / Right move the focus.
    /// </summary>
    public sealed class RowView : WidgetView
    {
        private const float Space = 10f;

        private readonly List<WidgetView> _children = new List<WidgetView>();
        private RectTransform _parent;
        private WidgetView _held;
        private int _focus = -1;

        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.Row;

        /// <summary>The children.</summary>
        public IReadOnlyList<WidgetView> Children => _children;

        /// <inheritdoc/>
        public override bool Focusable
        {
            get
            {
                if (!Enabled)
                {
                    return false;
                }

                foreach (WidgetView c in _children)
                {
                    if (c.Focusable)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <inheritdoc/>
        public override float Measure(float width)
        {
            float[] widths = Widths(width);
            float height = 0f;
            for (int i = 0; i < _children.Count; i++)
            {
                height = Mathf.Max(height, _children[i].Measure(widths[i]));
            }

            return Mathf.Max(RowHeight, height);
        }

        /// <inheritdoc/>
        public override void Detach()
        {
            foreach (WidgetView c in _children)
            {
                Env.Factory.Release(c);
            }

            _children.Clear();
            _held = null;
            _focus = -1;
        }

        /// <inheritdoc/>
        public override void Place(Rect rect)
        {
            base.Place(rect);
            float[] widths = Widths(rect.width);
            float x = rect.x;
            for (int i = 0; i < _children.Count; i++)
            {
                float h = Mathf.Min(rect.height, _children[i].Measure(widths[i]));
                _children[i].Place(new Rect(Mathf.Round(x), Mathf.Round(rect.y + ((rect.height - h) * 0.5f)), Mathf.Round(widths[i]), h));
                x += widths[i] + Space;
            }
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].Draw(g, focused && i == _focus);
            }
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].Enabled = Enabled && Env.Actions.Holds(_children[i].Def.EnabledIf);
                _children[i].Refresh(focused && i == _focus);
            }
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            for (int i = 0; i < _children.Count; i++)
            {
                if (_children[i].Rect.Contains(at))
                {
                    if (_children[i].Focusable)
                    {
                        _focus = i;
                    }

                    if (_children[i].Press(at))
                    {
                        _held = _children[i];
                        return true;
                    }
                }
            }

            return false;
        }

        /// <inheritdoc/>
        public override void Drag(Vector2 at) => _held?.Drag(at);

        /// <inheritdoc/>
        public override void Release()
        {
            _held?.Release();
            _held = null;
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (_focus < 0 || _focus >= _children.Count || !_children[_focus].Focusable)
            {
                _focus = Next(-1, 1);
            }

            if (_focus >= 0 && _children[_focus].Key(key))
            {
                return true;
            }

            if (key == MenuKey.Left || key == MenuKey.Right)
            {
                int next = Next(_focus, key == MenuKey.Right ? 1 : -1);
                if (next >= 0)
                {
                    _focus = next;
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc/>
        public override bool Tick(float seconds)
        {
            bool changed = false;
            foreach (WidgetView c in _children)
            {
                changed |= c.Tick(seconds);
            }

            return changed;
        }

        /// <inheritdoc/>
        public override bool Holds(WidgetView view)
        {
            if (view == this)
            {
                return true;
            }

            foreach (WidgetView c in _children)
            {
                if (c.Holds(view))
                {
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
            _parent = parent;
            if (Def.Children == null)
            {
                return;
            }

            foreach (WidgetDef d in Def.Children)
            {
                if (Env.Actions.Holds(d.VisibleIf))
                {
                    _children.Add(Env.Factory.Create(d, Env, _parent));
                }
            }
        }

        private int Next(int from, int step)
        {
            for (int i = from + step; i >= 0 && i < _children.Count; i += step)
            {
                if (_children[i].Focusable)
                {
                    return i;
                }
            }

            return -1;
        }

        private float[] Widths(float width)
        {
            var widths = new float[_children.Count];
            float rest = width - (Space * Mathf.Max(0, _children.Count - 1));
            int flexible = 0;
            for (int i = 0; i < _children.Count; i++)
            {
                widths[i] = _children[i].Def.Width;
                rest -= widths[i];
                flexible += widths[i] <= 0 ? 1 : 0;
            }

            for (int i = 0; i < _children.Count; i++)
            {
                if (widths[i] <= 0f)
                {
                    widths[i] = Mathf.Max(40f, rest / Mathf.Max(1, flexible));
                }
            }

            return widths;
        }
    }
}
