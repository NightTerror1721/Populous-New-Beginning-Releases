using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// What a <c>detail</c> widget shows (plan F17.3, the Load / Save mock-up's right side): a picture with a choice of
    /// pictures (minimap / screenshot) and a caption, a graph, a title, a note, badges, facts (key · value), rule chips with
    /// optional icons, a status box (compatibility), and a table of rows (tribes) with a colour swatch and a portrait.
    /// </summary>
    public interface IMenuDetail
    {
        /// <summary>Grows whenever anything it shows changes (the widget lays out again).</summary>
        int Version { get; }

        /// <summary>True when there is nothing to show: the widget shows <see cref="EmptyText"/> alone.</summary>
        bool Empty { get; }

        /// <summary>The text shown when <see cref="Empty"/>.</summary>
        string EmptyText { get; }

        /// <summary>The picture, or null (an empty frame).</summary>
        Texture Picture { get; }

        /// <summary>A short line over the picture's bottom edge, or null.</summary>
        string PictureCaption { get; }

        /// <summary>How many pictures it can show (the toggles over its top-left corner; under 2: none).</summary>
        int PictureKindCount { get; }

        /// <summary>Picture choice <paramref name="i"/>'s label.</summary>
        string PictureKindLabel(int i);

        /// <summary>The picture shown (a toggle's press sets it).</summary>
        int PictureKind { get; set; }

        /// <summary>The graph under the picture, or null.</summary>
        Texture Graph { get; }

        /// <summary>The graph's heading.</summary>
        string GraphLabel { get; }

        /// <summary>The big title.</summary>
        string Title { get; }

        /// <summary>A note under the title (italic), or empty.</summary>
        string Note { get; }

        /// <summary>Badges under the title.</summary>
        int BadgeCount { get; }

        /// <summary>Badge <paramref name="i"/>: text and colour.</summary>
        MenuTag Badge(int i);

        /// <summary>Facts (two columns: key, value).</summary>
        int FactCount { get; }

        /// <summary>Fact <paramref name="i"/>'s key.</summary>
        string FactKey(int i);

        /// <summary>Fact <paramref name="i"/>'s value.</summary>
        string FactValue(int i);

        /// <summary>Rule chips under the facts.</summary>
        int RuleCount { get; }

        /// <summary>Rule <paramref name="i"/>: text and colour.</summary>
        MenuTag Rule(int i);

        /// <summary>Rule <paramref name="i"/>'s icon sprite (atlas name), or null.</summary>
        string RuleIcon(int i);

        /// <summary>The status line in its box (compatibility), or empty for none.</summary>
        string Status { get; }

        /// <summary>True when the status is good (a green box; else red).</summary>
        bool StatusOk { get; }

        /// <summary>Rows of the table at the bottom (tribes).</summary>
        int RowCount { get; }

        /// <summary>Row <paramref name="row"/>'s text in column <paramref name="column"/> (the widget's <c>columns</c>).</summary>
        string Cell(int row, string column);

        /// <summary>Row <paramref name="row"/>'s colour (0xRRGGBB): the swatch of the first column.</summary>
        uint RowColour(int row);

        /// <summary>Row <paramref name="row"/>'s portrait (the <c>portrait</c> column), or null.</summary>
        MenuImage? RowPortrait(int row);
    }
}
