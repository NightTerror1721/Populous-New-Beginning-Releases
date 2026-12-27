namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The order icon the pointer shows (research SelectionAndOrders §10; in the original: the icon of the order under the
    /// pointer).
    /// </summary>
    public enum CursorOrderIcon : byte
    {
        /// <summary>No icon.</summary>
        None = 0,

        Move = 1,

        GatherTree = 2,

        GatherPile = 3,

        Enter = 4,

        Build = 5,

        Dismantle = 6,

        Worship = 7,

        /// <summary>
        /// <c>ATTACK_TARGET</c> (28) on an enemy person or building, any follower: the fist, animation 1 (sprites 84-89; our
        /// reading of the order table, plan F11.5). Drawn once its frames are in the selection style.
        /// </summary>
        Attack = 8,

        BoardBoat = 9,

        BoardBalloon = 10,

        Guard = 11,
    }
}
