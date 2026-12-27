using System;
using QFSW.QC;

namespace Populous.DevConsole.Menus
{
    /// <summary>Menus in the developer console (plan F13.9a): <c>menu.open</c> opens any screen of <c>screens.json</c> (the widget test screen is <c>menuTest</c>).</summary>
    public sealed class MenuConsoleCommands
    {
        private readonly Func<string, bool> _open;

        /// <summary>Commands opening screens through <paramref name="open"/> (screen id → opened).</summary>
        public MenuConsoleCommands(Func<string, bool> open)
        {
            _open = open ?? throw new ArgumentNullException(nameof(open));
        }

        /// <summary>Opens screen <paramref name="id"/>.</summary>
        [Command("menu.open", "Opens the menu screen with this id (menuTest: every widget kind)", MonoTargetType.Registry)]
        public string Open(string id) => _open(id) ? "opened " + id : "no screen '" + id + "'";
    }
}
