using System;
using System.Collections.Generic;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A long list where only the visible rows exist (plan F13.9a, D21): rows of <see cref="RowHeight"/> in a window
    /// <see cref="Viewport"/> high, scrolled by its <see cref="Scroll"/> bar; <see cref="Layout"/> binds a pooled view to each
    /// visible row (through <see cref="Bind"/>) and parks the rest, so 1,000 rows cost as 10. <see cref="Columns"/> &gt; 1 makes
    /// it a grid (rows of cells).
    /// </summary>
    /// <typeparam name="TView">The row view.</typeparam>
    public sealed class VirtualList<TView>
        where TView : class
    {
        private readonly Func<TView> _create;
        private readonly Stack<TView> _free = new Stack<TView>();
        private readonly Dictionary<int, TView> _alive = new Dictionary<int, TView>();
        private readonly List<int> _gone = new List<int>();

        /// <summary>A list making views with <paramref name="create"/>.</summary>
        public VirtualList(Func<TView> create)
        {
            _create = create ?? throw new ArgumentNullException(nameof(create));
        }

        /// <summary>Called for each row that comes into view: (view, item index, slot top in px, column).</summary>
        public Action<TView, int, float, int> Bind { get; set; }

        /// <summary>Called for each view that leaves (hide it).</summary>
        public Action<TView> Park { get; set; }

        /// <summary>The scroll state (rows' px).</summary>
        public ScrollBar Scroll { get; } = new ScrollBar();

        /// <summary>Items.</summary>
        public int ItemCount { get; private set; }

        /// <summary>Items per row (a grid), at least 1.</summary>
        public int Columns { get; private set; } = 1;

        /// <summary>Row height, px.</summary>
        public float RowHeight { get; private set; } = 16f;

        /// <summary>Window height, px.</summary>
        public float Viewport { get; private set; }

        /// <summary>Views alive now (bound to a visible item).</summary>
        public int AliveCount => _alive.Count;

        /// <summary>Views made so far (alive + parked).</summary>
        public int CreatedCount { get; private set; }

        /// <summary>Rows (of <see cref="Columns"/> items).</summary>
        public int RowCount => (ItemCount + Columns - 1) / Columns;

        /// <summary>Sets the content; call <see cref="Layout"/> after.</summary>
        public void SetContent(int items, float rowHeight, float viewport, int columns = 1)
        {
            ItemCount = Math.Max(0, items);
            Columns = Math.Max(1, columns);
            RowHeight = Math.Max(1f, rowHeight);
            Viewport = Math.Max(0f, viewport);
            Scroll.Line = RowHeight;
            Scroll.SetContent(RowCount * RowHeight, Viewport);
        }

        /// <summary>First visible item.</summary>
        public int FirstVisible => Math.Min(ItemCount, (int)(Scroll.Offset / RowHeight) * Columns);

        /// <summary>One past the last visible item.</summary>
        public int EndVisible => Math.Min(ItemCount, (int)Math.Ceiling((Scroll.Offset + Viewport) / RowHeight) * Columns);

        /// <summary>The view of item <paramref name="item"/> when visible, else null.</summary>
        public TView ViewOf(int item) => _alive.TryGetValue(item, out TView v) ? v : null;

        /// <summary>
        /// Binds a view to every visible item (reusing the ones still visible, then parked ones) and parks the views of
        /// items that left. <paramref name="rebindAll"/> binds the kept ones again (their data changed).
        /// </summary>
        public void Layout(bool rebindAll = false)
        {
            int first = FirstVisible, end = EndVisible;
            _gone.Clear();
            foreach (KeyValuePair<int, TView> pair in _alive)
            {
                if (pair.Key < first || pair.Key >= end)
                {
                    _gone.Add(pair.Key);
                }
            }

            foreach (int item in _gone)
            {
                TView view = _alive[item];
                _alive.Remove(item);
                Park?.Invoke(view);
                _free.Push(view);
            }

            for (int item = first; item < end; item++)
            {
                bool fresh = !_alive.TryGetValue(item, out TView view);
                if (fresh)
                {
                    if (_free.Count > 0)
                    {
                        view = _free.Pop();
                    }
                    else
                    {
                        view = _create();
                        CreatedCount++;
                    }

                    _alive.Add(item, view);
                }

                if (fresh || rebindAll)
                {
                    int row = item / Columns;
                    Bind?.Invoke(view, item, (row * RowHeight) - Scroll.Offset, item % Columns);
                }
            }
        }

        /// <summary>Scrolls item <paramref name="item"/> into view (keyboard focus); true when it scrolled.</summary>
        public bool Reveal(int item)
        {
            if (item < 0 || item >= ItemCount)
            {
                return false;
            }

            float top = (item / Columns) * RowHeight;
            return Scroll.Reveal(top, top + RowHeight);
        }

        /// <summary>Parks every view (the list is hidden).</summary>
        public void Clear()
        {
            foreach (TView view in _alive.Values)
            {
                Park?.Invoke(view);
                _free.Push(view);
            }

            _alive.Clear();
        }
    }
}
