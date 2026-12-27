using System.Collections.Generic;
using Populous.Data.Ui;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// Makes widget views by kind and keeps released ones (plan F13.9a, D20 (2)): opening a screen a second time makes no new
    /// views. A view's labels go back to the <see cref="TextPool"/> on release.
    /// </summary>
    public sealed class WidgetFactory
    {
        private readonly Dictionary<WidgetKind, Stack<WidgetView>> _free = new Dictionary<WidgetKind, Stack<WidgetView>>();

        /// <summary>Views made so far.</summary>
        public int Created { get; private set; }

        /// <summary>Views parked now.</summary>
        public int Parked
        {
            get
            {
                int n = 0;
                foreach (Stack<WidgetView> s in _free.Values)
                {
                    n += s.Count;
                }

                return n;
            }
        }

        /// <summary>A view of <paramref name="def"/> under <paramref name="parent"/>.</summary>
        public WidgetView Create(WidgetDef def, WidgetEnv env, RectTransform parent) => Create(def, env, parent, null);

        /// <summary>A scroll view over <paramref name="children"/> (a tab page) under <paramref name="parent"/>.</summary>
        internal WidgetView Create(WidgetDef def, WidgetEnv env, RectTransform parent, IReadOnlyList<WidgetDef> children)
        {
            WidgetView view = _free.TryGetValue(def.Kind, out Stack<WidgetView> s) && s.Count > 0 ? s.Pop() : Make(def.Kind);
            if (children != null && view is ScrollViewWidget scroll)
            {
                scroll.ChildDefs = children;
            }

            view.Enabled = true;
            view.Substitute = null;
            view.Attach(def, env, parent);
            return view;
        }

        /// <summary>Releases <paramref name="view"/> (its labels go back; it waits for the next screen).</summary>
        public void Release(WidgetView view)
        {
            if (view == null)
            {
                return;
            }

            view.Detach();
            if (!_free.TryGetValue(view.Kind, out Stack<WidgetView> s))
            {
                s = new Stack<WidgetView>();
                _free.Add(view.Kind, s);
            }

            s.Push(view);
        }

        private WidgetView Make(WidgetKind kind)
        {
            Created++;
            switch (kind)
            {
                case WidgetKind.Toggle:
                    return new ToggleView();
                case WidgetKind.Slider:
                    return new SliderView();
                case WidgetKind.Selector:
                case WidgetKind.Dropdown:
                case WidgetKind.SwatchPicker:
                    var selector = new SelectorView();
                    selector.As(kind);
                    return selector;
                case WidgetKind.KeyBind:
                    return new KeyBindView();
                case WidgetKind.Text:
                    return new TextView();
                case WidgetKind.Image:
                    return new ImageView();
                case WidgetKind.Separator:
                    return new SeparatorView();
                case WidgetKind.List:
                case WidgetKind.Grid:
                case WidgetKind.Table:
                    var list = new ListView();
                    list.As(kind);
                    return list;
                case WidgetKind.ScrollView:
                case WidgetKind.Pane:
                    return new ScrollViewWidget();
                case WidgetKind.MapPreview:
                    return new MapPreviewView();
                case WidgetKind.SeatTable:
                    return new SeatTableView();
                case WidgetKind.IconToggleGrid:
                    return new IconToggleGridView();
                case WidgetKind.NumberInput:
                case WidgetKind.TextInput:
                    var input = new NumberInputView();
                    input.As(kind);
                    return input;
                case WidgetKind.Row:
                    return new RowView();
                case WidgetKind.Chips:
                    return new ChipsView();
                case WidgetKind.CardList:
                    return new CardListView();
                case WidgetKind.Detail:
                    return new DetailView();
                case WidgetKind.Roll:
                    return new RollView();
                default:
                    return new ButtonView();
            }
        }
    }
}
