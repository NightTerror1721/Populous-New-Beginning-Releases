using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>A widget's kind (plan F13.9a, D17 / D21).</summary>
    public enum WidgetKind : byte
    {
        /// <summary>Runs its action.</summary>
        Button = 0,

        /// <summary>On / off bound to a setting.</summary>
        Toggle = 1,

        /// <summary>An integer between min and max by step, bound to a setting.</summary>
        Slider = 2,

        /// <summary>One of its options, ◀ ▶.</summary>
        Selector = 3,

        /// <summary>One of its options from a drop list.</summary>
        Dropdown = 4,

        /// <summary>A key binding (rebinds an input action).</summary>
        KeyBind = 5,

        /// <summary>A text: its label, or the text of its binding.</summary>
        Text = 6,

        /// <summary>A sprite of the theme.</summary>
        Image = 7,

        /// <summary>Rows of a data source, each built from the row template.</summary>
        List = 8,

        /// <summary>Cells of a data source, each built from the row template.</summary>
        Grid = 9,

        /// <summary>A line between groups.</summary>
        Separator = 10,

        /// <summary>A scrolling area around its children.</summary>
        ScrollView = 11,

        /// <summary>Rows of a data source in columns.</summary>
        Table = 12,

        /// <summary>A framed, titled, scrolling column of its children: a column of a <c>columns</c> screen (plan F19.5.6).</summary>
        Pane = 13,

        /// <summary>A map picture with clickable start markers (an <c>IMenuPreview</c> binding; plan F19.5.5).</summary>
        MapPreview = 14,

        /// <summary>One row per seat built from its row template (<c>{seat}</c> replaced), under its column headers.</summary>
        SeatTable = 15,

        /// <summary>Icon toggles over a data source's rows (spells, buildings), with an optional second mark.</summary>
        IconToggleGrid = 16,

        /// <summary>A drop list whose values may show a colour chip and whose options can be greyed (taken).</summary>
        SwatchPicker = 17,

        /// <summary>A typed number (digits), written through its binding's text setter (a seed).</summary>
        NumberInput = 18,

        /// <summary>A typed text (a preset's name): press or Enter, type, Enter or a press elsewhere writes it, Esc drops it.</summary>
        TextInput = 19,

        /// <summary>Its children side by side on one line (a fixed <c>width</c> kept, the others share the rest).</summary>
        Row = 20,

        /// <summary>A row of buttons over a choice, the chosen one lit (the Load screen's filters).</summary>
        Chips = 21,

        /// <summary>Rich cards over a row source: picture, title, subtitle, chips, two facts; group headers (saves).</summary>
        CardList = 22,

        /// <summary>A detail sheet: picture with toggles, graph, title, facts, chips, status, a table (the selected save).</summary>
        Detail = 23,

        /// <summary>
        /// Lines of a data source (columns <c>style</c>, <c>key</c>, <c>text</c>, <c>count</c>) rising through the view in a
        /// loop, as the original's credits: a <c>roll</c> screen's content.
        /// </summary>
        Roll = 24,
    }
}
