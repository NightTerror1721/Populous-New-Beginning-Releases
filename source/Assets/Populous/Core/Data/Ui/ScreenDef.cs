using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>One screen (plan F13.9a): a template, a title and widgets (or tabs of widgets).</summary>
    public sealed class ScreenDef
    {
        /// <summary>Id (<c>pause</c>, <c>options</c>, <c>message</c>…).</summary>
        public string Id;

        /// <summary>Template.</summary>
        public ScreenTemplate Template;

        /// <summary>Title text key, or null.</summary>
        public string Title;

        /// <summary>Background id (front-end set <c>0</c>…<c>b</c>), or null.</summary>
        public string Background;

        /// <summary>Opening it pauses a single-player match.</summary>
        public bool PausesGame;

        /// <summary>Nothing below takes input while it is open.</summary>
        public bool Modal;

        /// <summary>Widgets (none for a tabbed form).</summary>
        public IReadOnlyList<WidgetDef> Widgets;

        /// <summary>Tabs of a tabbed form (each a screen without tabs).</summary>
        public IReadOnlyList<ScreenDef> Tabs;

        /// <summary>
        /// A <see cref="ScreenTemplate.Columns"/> screen's bottom row (buttons, an issues text), left to right; a
        /// <see cref="ScreenTemplate.Backdrop"/> screen's lines in the view's bottom-left corner (the version).
        /// </summary>
        public IReadOnlyList<WidgetDef> Footer;

        /// <summary>
        /// A <see cref="ScreenTemplate.Columns"/> screen's widgets on its title row, right-aligned (a "load the newest" button,
        /// a line of context), left to right.
        /// </summary>
        public IReadOnlyList<WidgetDef> Header;

        /// <summary>
        /// A <see cref="ScreenTemplate.Columns"/> screen's box width in game, px at the 1,080-px reference height; 0 = the
        /// whole view. Opened in game (the pause menu's Save / Load) the box is centred, opaque and framed; in the front end
        /// the screen keeps the whole view.
        /// </summary>
        public int Width;

        /// <summary>The in-game box height, px at the reference height (see <see cref="Width"/>); 0 = the whole view. An info panel
        /// has it too, in the menus' own px (0 = 380).</summary>
        public int Height;

        /// <summary>The action of Esc; null = <c>menu.back</c>.</summary>
        public string OnBack;

        /// <summary>
        /// The screen that asks this screen's confirmations (a text bound to <c>confirm.text</c>, <c>confirm.yes</c> /
        /// <c>menu.back</c>); null = the shared <c>confirm</c> question.
        /// </summary>
        public string Confirm;
    }
}
