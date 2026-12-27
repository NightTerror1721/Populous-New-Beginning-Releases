using System;
using System.Collections.Generic;
using Populous.Data.Ui;

namespace Populous.UI.Menus
{
    /// <summary>What an action runs with (plan F13.9a).</summary>
    public readonly struct MenuContext
    {
        /// <summary>A context on <paramref name="stack"/> for the screen <paramref name="screen"/> opened with <paramref name="screenArgument"/>.</summary>
        public MenuContext(MenuStack stack, ScreenDef screen, string screenArgument)
        {
            Stack = stack;
            Screen = screen;
            ScreenArgument = screenArgument;
        }

        /// <summary>The menus.</summary>
        public MenuStack Stack { get; }

        /// <summary>The screen the action came from.</summary>
        public ScreenDef Screen { get; }

        /// <summary>The argument that screen was opened with.</summary>
        public string ScreenArgument { get; }
    }
}
