using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>
    /// One widget of a screen (plan F13.9a). Texts are keys: <c>orig.N</c> is the original game's text N, anything else an
    /// entry of our <c>Ui</c> table. Actions are ids (<c>menu.open:options</c>): a screen names them, C# or Lua registers
    /// them, so data never runs code.
    /// </summary>
    public sealed class WidgetDef
    {
        /// <summary>Id within the screen (optional; needed to patch it).</summary>
        public string Id;

        /// <summary>Kind.</summary>
        public WidgetKind Kind;

        /// <summary>Label text key.</summary>
        public string Label;

        /// <summary>Tooltip text key.</summary>
        public string Tooltip;

        /// <summary>Action id (with an optional <c>:argument</c>), or null.</summary>
        public string Action;

        /// <summary>A confirmation text key: the action runs after the menu's question says yes.</summary>
        public string Confirm;

        /// <summary>Setting path (<c>audio.music</c>) or data source (<c>levels</c>, <c>row.name</c>).</summary>
        public string Bind;

        /// <summary>A slider's range and step (integers: settings store percents, steps and counts).</summary>
        public int Min;

        /// <summary>A slider's maximum.</summary>
        public int Max = 100;

        /// <summary>A slider's step.</summary>
        public int Step = 1;

        /// <summary>A selector's or dropdown's option values (labels are <c>Label + "." + value</c> keys unless they are keys).</summary>
        public string[] Options;

        /// <summary>A condition id: hidden unless it holds.</summary>
        public string VisibleIf;

        /// <summary>A condition id: greyed unless it holds.</summary>
        public string EnabledIf;

        /// <summary>Scroll axes (lists, grids, texts, tables, scroll views).</summary>
        public ScrollAxis Scroll;

        /// <summary>When its scroll bars show.</summary>
        public ScrollBarMode ScrollBar;

        /// <summary>The widget each row or cell of a list / grid is built from.</summary>
        public WidgetDef RowTemplate;

        /// <summary>A table's column ids (header keys <c>Label + "." + column</c>, values <c>row.column</c>).</summary>
        public string[] Columns;

        /// <summary>An image's sprite name in the theme atlas.</summary>
        public string Image;

        /// <summary>Rows visible at once (lists, tables, scroll views); 0 = the template's default.</summary>
        public int Rows;

        /// <summary>A scroll view's children.</summary>
        public IReadOnlyList<WidgetDef> Children;

        /// <summary>Width in the screen's reference px (panes, seat-table columns); 0 = the room left.</summary>
        public int Width;

        /// <summary>A header text key (a seat-table column's heading).</summary>
        public string Header;

        /// <summary>A choice binding whose value names a colour (a seat-table row's chip; <c>{seat}</c> replaced).</summary>
        public string Swatch;

        /// <summary>A swatch picker's option condition: an option is greyed unless it holds (<c>{value}</c> replaced).</summary>
        public string OptionIf;

        /// <summary>An icon grid's second on / off binding (charging), drawn as a mark; a press cycles off, on, marked.</summary>
        public string Mark;

        /// <summary>A shallow copy with <paramref name="token"/> replaced by <paramref name="value"/> in its texts and ids.</summary>
        public WidgetDef With(string token, string value)
        {
            var copy = (WidgetDef)MemberwiseClone();
            copy.Id = Replace(Id, token, value);
            copy.Label = Replace(Label, token, value);
            copy.Tooltip = Replace(Tooltip, token, value);
            copy.Action = Replace(Action, token, value);
            copy.Bind = Replace(Bind, token, value);
            copy.VisibleIf = Replace(VisibleIf, token, value);
            copy.EnabledIf = Replace(EnabledIf, token, value);
            copy.Image = Replace(Image, token, value);
            copy.Swatch = Replace(Swatch, token, value);
            copy.OptionIf = Replace(OptionIf, token, value);
            copy.Mark = Replace(Mark, token, value);
            return copy;
        }

        private static string Replace(string text, string token, string value) =>
            text == null || text.IndexOf(token, System.StringComparison.Ordinal) < 0 ? text : text.Replace(token, value);
    }
}
