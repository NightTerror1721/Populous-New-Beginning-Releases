namespace Populous.Input.Orders
{
    /// <summary>What the player asked for (plan F6.5, D8). Later phases add kinds.</summary>
    public enum IntentKind : byte
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>One follower: replace, add or toggle.</summary>
        SelectUnit = 1,

        /// <summary>The followers in a box on the ground.</summary>
        SelectArea = 2,

        /// <summary>Deselect everything.</summary>
        ClearSelection = 3,

        /// <summary>The selection walks to a point.</summary>
        Move = 4,

        /// <summary>Shift + group key (F6.6).</summary>
        AssignGroup = 5,

        /// <summary>A group key (F6.6).</summary>
        SelectGroup = 6,

        /// <summary>Alt + group key or a double tap: the camera goes to the group (F6.6, D18).</summary>
        FocusGroup = 7,

        /// <summary>A double-click on a follower: the visible own followers of his type (D22).</summary>
        SelectSameType = 8,

        /// <summary>Shift + Backspace: the previous selection (F6.6, D23).</summary>
        PreviousSelection = 9,

        /// <summary>The selection gathers wood at a tree or pile (plan F8.5).</summary>
        GatherWood = 10,

        /// <summary>The selection builds an own plan or building (plan F9.7).</summary>
        Build = 11,

        /// <summary>The selection goes into an own building (plan F9.9, <c>order.enter</c>).</summary>
        Enter = 12,

        /// <summary>The selection worships at a site (plan F10.7).</summary>
        Worship = 13,

        /// <summary>The selection attacks an enemy person or building (plan F11.5).</summary>
        Attack = 14,

        /// <summary>The selection gets on a vehicle (plan F12.1.3, <c>order.board</c>).</summary>
        Board = 15,

        /// <summary>The selection guards a guard post (the original's <c>GUARD_AREA</c> on <c>ON_GUARD_POST</c>).</summary>
        Guard = 16,

        /// <summary>
        /// A click on a guard post marker with nobody selected: its guards and patrollers are selected
        /// (<c>selection.guards</c>).
        /// </summary>
        SelectGuards = 17,

        /// <summary>Everyone aboard an own vehicle gets off (Shift + click, <c>vehicle.leave</c>).</summary>
        LeaveVehicle = 18,
    }
}
