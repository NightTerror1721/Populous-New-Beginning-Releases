using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>How a screen is laid out (plan F13.9a, D17): one look per template, chosen by data.</summary>
    public enum ScreenTemplate : byte
    {
        /// <summary>A column of widgets in a framed box (pause menu, main menu).</summary>
        List = 0,

        /// <summary>Tabs, each a form of widgets (options).</summary>
        TabbedForm = 1,

        /// <summary>
        /// A small modal box: text and a row of buttons, the original message slab. Only for the game's own messages: a menu's
        /// questions (yes / no, save before leaving…) are menu screens (<see cref="List"/>) that take the menu's box.
        /// </summary>
        Dialog = 2,

        /// <summary>A grid of items picked by click (level list).</summary>
        GridPicker = 3,

        /// <summary>A framed panel of texts and tables (end of match).</summary>
        InfoPanel = 4,

        /// <summary>A full-screen background behind other screens (front end).</summary>
        Backdrop = 5,

        /// <summary>
        /// A full screen of side-by-side panes (its widgets), its tabs as the last, widest pane and a footer row, laid out at
        /// a 1,080-px reference height (skirmish setup, plan F19.5.6).
        /// </summary>
        Columns = 6,

        /// <summary>
        /// The whole view: its background picture, dimmed, under its widgets stretched over the view (the credits' roll). A
        /// press or Esc runs its <c>onBack</c>.
        /// </summary>
        Roll = 7,
    }
}
