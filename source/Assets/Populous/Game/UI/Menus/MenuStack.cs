using System;
using System.Collections.Generic;
using Populous.Data.Ui;

namespace Populous.UI.Menus
{
    /// <summary>
    /// The open menu screens, bottom to top (plan F13.9a, D17): <see cref="Open"/> pushes a screen of the catalog,
    /// <see cref="Back"/> pops the top one, <see cref="CloseAll"/> empties it. Only the top screen takes input; a modal screen
    /// also keeps the world (and the HUD) from taking any. Pure logic: the view follows <see cref="Version"/>.
    /// </summary>
    public sealed class MenuStack
    {
        private readonly List<Entry> _open = new List<Entry>();
        private ScreenCatalog _catalog;

        /// <summary>A stack over <paramref name="catalog"/>.</summary>
        public MenuStack(ScreenCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        /// <summary>Raised after every change.</summary>
        public event Action Changed;

        /// <summary>The screens.</summary>
        public ScreenCatalog Catalog
        {
            get => _catalog;
            set => _catalog = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>Grows on every change.</summary>
        public int Version { get; private set; }

        /// <summary>Open screens.</summary>
        public int Count => _open.Count;

        /// <summary>The top screen's id, or null.</summary>
        public string Top => _open.Count > 0 ? _open[_open.Count - 1].Screen.Id : null;

        /// <summary>The top screen, or null.</summary>
        public ScreenDef TopScreen => _open.Count > 0 ? _open[_open.Count - 1].Screen : null;

        /// <summary>The argument the top screen was opened with, or null.</summary>
        public string TopArgument => _open.Count > 0 ? _open[_open.Count - 1].Argument : null;

        /// <summary>True when an open screen is modal: the world and the HUD take no input.</summary>
        public bool BlocksWorld
        {
            get
            {
                foreach (Entry e in _open)
                {
                    if (e.Screen.Modal)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>True when an open screen pauses the game.</summary>
        public bool PausesGame
        {
            get
            {
                foreach (Entry e in _open)
                {
                    if (e.Screen.PausesGame)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Screen <paramref name="depth"/> from the bottom.</summary>
        public ScreenDef this[int depth] => _open[depth].Screen;

        /// <summary>The argument of screen <paramref name="depth"/>.</summary>
        public string ArgumentAt(int depth) => _open[depth].Argument;

        /// <summary>True when screen <paramref name="depth"/> takes input: only the top one does.</summary>
        public bool TakesInput(int depth) => depth == _open.Count - 1;

        /// <summary>Opens screen <paramref name="screenId"/> on top; false when the catalog has none.</summary>
        public bool Open(string screenId, string arg = null)
        {
            if (!_catalog.TryGet(screenId, out ScreenDef screen))
            {
                return false;
            }

            _open.Add(new Entry(screen, arg));
            Bump();
            return true;
        }

        /// <summary>Replaces the top screen's argument (a reopen with new contents).</summary>
        public void SetTopArgument(string arg)
        {
            if (_open.Count > 0)
            {
                _open[_open.Count - 1] = new Entry(_open[_open.Count - 1].Screen, arg);
                Bump();
            }
        }

        /// <summary>Closes the top screen; false when none is open.</summary>
        public bool Back()
        {
            if (_open.Count == 0)
            {
                return false;
            }

            _open.RemoveAt(_open.Count - 1);
            Bump();
            return true;
        }

        /// <summary>Closes screen <paramref name="screenId"/> and every screen above it; false when it is not open.</summary>
        public bool Close(string screenId)
        {
            for (int i = _open.Count - 1; i >= 0; i--)
            {
                if (_open[i].Screen.Id == screenId)
                {
                    _open.RemoveRange(i, _open.Count - i);
                    Bump();
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when screen <paramref name="screenId"/> is open.</summary>
        public bool IsOpen(string screenId)
        {
            foreach (Entry e in _open)
            {
                if (e.Screen.Id == screenId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Closes every screen.</summary>
        public void CloseAll()
        {
            if (_open.Count == 0)
            {
                return;
            }

            _open.Clear();
            Bump();
        }

        private void Bump()
        {
            Version++;
            Changed?.Invoke();
        }

        private readonly struct Entry
        {
            public Entry(ScreenDef screen, string argument)
            {
                Screen = screen;
                Argument = argument;
            }

            public ScreenDef Screen { get; }

            public string Argument { get; }
        }
    }
}
