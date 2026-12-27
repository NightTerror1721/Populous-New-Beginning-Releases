using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// The rows of a <c>cardList</c> widget (plan F17.3, the Load / Save mock-up): each row is a card with a picture, a title,
    /// a subtitle, coloured chips and two right-aligned facts, or a group header. The texts are cells of
    /// <see cref="IMenuRows"/>: <c>id</c> (the row template's <c>{row.id}</c>), <c>title</c>, <c>subtitle</c>, <c>right1</c>,
    /// <c>right2</c>, and <c>header</c> (non-empty: the row is a group header with this text instead of a card).
    /// </summary>
    public interface IMenuCards : IMenuRows
    {
        /// <summary>Row <paramref name="row"/>'s picture, or null (a plain tile; <see cref="Damaged"/>: a red "!").</summary>
        Texture Thumbnail(int row);

        /// <summary>True when row <paramref name="row"/> is the selected card (lit, outlined).</summary>
        bool Selected(int row);

        /// <summary>True when row <paramref name="row"/>'s item is damaged (its picture is a red "!").</summary>
        bool Damaged(int row);

        /// <summary>How many chips row <paramref name="row"/> shows under its subtitle.</summary>
        int ChipCount(int row);

        /// <summary>Chip <paramref name="i"/> of row <paramref name="row"/>: its text and colour (0xRRGGBB).</summary>
        MenuTag Chip(int row, int i);
    }
}
