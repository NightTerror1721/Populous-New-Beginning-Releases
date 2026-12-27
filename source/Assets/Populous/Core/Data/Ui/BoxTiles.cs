namespace Populous.Data.Ui
{
    /// <summary>The tiles a box is made of.</summary>
    public enum BoxTiles : byte
    {
        /// <summary><c>feboxes</c> 16 × 16: sunken edge (dark top-left, lit bottom-right).</summary>
        FeBoxes = 0,

        /// <summary>hfx 1450–1465 slab: raised edge (lit top-left, dark bottom-right), 2 × 2 checker inside.</summary>
        Slab = 1,

        /// <summary>No box: the texts float over what is behind (the original's front-end text menus).</summary>
        None = 2,
    }
}
