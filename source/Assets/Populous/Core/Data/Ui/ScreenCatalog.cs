using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>
    /// Every menu screen of the game (plan F13.9a, D17; <c>Content/Ui/screens.json</c>), by id. A mod patches it by screen id
    /// (<see cref="Patch"/>): a screen with an existing id replaces it, a new id is added.
    /// </summary>
    public sealed class ScreenCatalog
    {
        private readonly List<ScreenDef> _screens;
        private readonly Dictionary<string, ScreenDef> _byId;
        private readonly List<BoxStyle> _boxes;

        /// <summary>A catalog of <paramref name="screens"/> (ids unique).</summary>
        public ScreenCatalog(IEnumerable<ScreenDef> screens)
            : this(screens, null)
        {
        }

        /// <summary>A catalog of <paramref name="screens"/> (ids unique) with box looks <paramref name="boxes"/> (one per context at most).</summary>
        public ScreenCatalog(IEnumerable<ScreenDef> screens, IEnumerable<BoxStyle> boxes)
        {
            _boxes = new List<BoxStyle>();
            if (boxes != null)
            {
                foreach (BoxStyle b in boxes)
                {
                    if (b == null || _boxes.Exists(x => x.Context == b.Context))
                    {
                        throw new ArgumentException("a box context twice", nameof(boxes));
                    }

                    _boxes.Add(b);
                }
            }

            _screens = new List<ScreenDef>(screens ?? throw new ArgumentNullException(nameof(screens)));
            _byId = new Dictionary<string, ScreenDef>(StringComparer.Ordinal);
            foreach (ScreenDef s in _screens)
            {
                if (s == null || string.IsNullOrEmpty(s.Id))
                {
                    throw new ArgumentException("a screen without an id", nameof(screens));
                }

                if (!_byId.TryAdd(s.Id, s))
                {
                    throw new ArgumentException("screen \"" + s.Id + "\" twice", nameof(screens));
                }
            }
        }

        /// <summary>Screens, in file order.</summary>
        public IReadOnlyList<ScreenDef> Screens => _screens;

        /// <summary>Screen count.</summary>
        public int Count => _screens.Count;

        /// <summary>The box looks the file sets (the others are the original's, <see cref="BoxStyle.Default"/>).</summary>
        public IReadOnlyList<BoxStyle> Boxes => _boxes;

        /// <summary>The box look of <paramref name="context"/>.</summary>
        public BoxStyle BoxFor(BoxContext context)
        {
            foreach (BoxStyle b in _boxes)
            {
                if (b.Context == context)
                {
                    return b;
                }
            }

            return BoxStyle.Default(context);
        }

        /// <summary>The screen <paramref name="id"/>.</summary>
        public bool TryGet(string id, out ScreenDef screen) => _byId.TryGetValue(id ?? string.Empty, out screen);

        /// <summary>This catalog with <paramref name="mod"/>'s screens over it: same id replaces (in place), a new id is appended.</summary>
        public ScreenCatalog Patch(ScreenCatalog mod)
        {
            if (mod == null)
            {
                return this;
            }

            var screens = new List<ScreenDef>(_screens);
            foreach (ScreenDef s in mod._screens)
            {
                int at = screens.FindIndex(x => x.Id == s.Id);
                if (at >= 0)
                {
                    screens[at] = s;
                }
                else
                {
                    screens.Add(s);
                }
            }

            var boxes = new List<BoxStyle>(_boxes);
            foreach (BoxStyle b in mod._boxes)
            {
                boxes.RemoveAll(x => x.Context == b.Context);
                boxes.Add(b);
            }

            return new ScreenCatalog(screens, boxes);
        }

        /// <summary>The action id of <paramref name="action"/> (before <c>:</c>).</summary>
        public static string ActionName(string action)
        {
            if (string.IsNullOrEmpty(action))
            {
                return string.Empty;
            }

            int colon = action.IndexOf(':');
            return colon < 0 ? action : action.Substring(0, colon);
        }

        /// <summary>The argument of <paramref name="action"/> (after <c>:</c>), or null.</summary>
        public static string ActionArgument(string action)
        {
            int colon = action != null ? action.IndexOf(':') : -1;
            return colon < 0 ? null : action.Substring(colon + 1);
        }

        /// <summary>
        /// The problems of the catalog against what the game knows: actions not registered (<paramref name="isAction"/>),
        /// <c>menu.open</c> to a missing screen; empty when it is sound.
        /// </summary>
        public List<string> Validate(Func<string, bool> isAction)
        {
            var problems = new List<string>();
            foreach (ScreenDef s in _screens)
            {
                Check(s, s.Id, isAction, problems);
                if (s.OnBack != null)
                {
                    CheckAction(s.OnBack, s.Id + ".onBack", isAction, problems);
                }

                if (s.Confirm != null && !TryGet(s.Confirm, out _))
                {
                    problems.Add(s.Id + ".confirm: no screen '" + s.Confirm + "'");
                }
            }

            return problems;
        }

        private void Check(ScreenDef screen, string path, Func<string, bool> isAction, List<string> problems)
        {
            if (screen.Widgets != null)
            {
                for (int i = 0; i < screen.Widgets.Count; i++)
                {
                    CheckWidget(screen.Widgets[i], path + ".widgets[" + i + "]", isAction, problems);
                }
            }

            if (screen.Tabs != null)
            {
                foreach (ScreenDef tab in screen.Tabs)
                {
                    Check(tab, path + "." + tab.Id, isAction, problems);
                }
            }
        }

        private void CheckWidget(WidgetDef w, string path, Func<string, bool> isAction, List<string> problems)
        {
            if (w.Action != null)
            {
                CheckAction(w.Action, path, isAction, problems);
            }

            if (w.RowTemplate != null)
            {
                CheckWidget(w.RowTemplate, path + ".rowTemplate", isAction, problems);
            }

            if (w.Children != null)
            {
                for (int i = 0; i < w.Children.Count; i++)
                {
                    CheckWidget(w.Children[i], path + ".children[" + i + "]", isAction, problems);
                }
            }
        }

        private void CheckAction(string action, string path, Func<string, bool> isAction, List<string> problems)
        {
            string name = ActionName(action);
            if (isAction != null && !isAction(name))
            {
                problems.Add(path + ": unknown action \"" + name + "\"");
            }

            if (name == "menu.open" && !_byId.ContainsKey(ActionArgument(action) ?? string.Empty))
            {
                problems.Add(path + ": no screen \"" + ActionArgument(action) + "\"");
            }
        }
    }
}
