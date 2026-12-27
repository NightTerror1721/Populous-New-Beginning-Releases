namespace Populous.UI.Info
{
    /// <summary>What a click on an info popup asks for.</summary>
    public enum ThingInfoClickKind : byte
    {
        /// <summary>Nothing (not on a module that takes clicks).</summary>
        None = 0,

        /// <summary>Left on a person slot: select that person (Shift: all of them).</summary>
        SelectSlot = 1,

        /// <summary>Right on a person slot: the camera to that person and his popup.</summary>
        FocusSlot = 2,

        /// <summary>Left on the house: toggle dismantling.</summary>
        Dismantle = 3,

        /// <summary>Left on a vehicle popup's button: everyone off (the original action 96 with 1).</summary>
        LeaveVehicle = 5,

        /// <summary>On the popup's box but no module: the click is the popup's (nothing reaches the world).</summary>
        Box = 4,

        /// <summary>A right click on a person popup's order icon: the camera to that order's place.</summary>
        ShowOrder = 6,
        /// <summary>
        /// Left on a guard post marker popup's slot: select every person guarding or patrolling its cell, or deselect them when
        /// the one shown is selected (the original action 0x66).
        /// </summary>
        SelectGuards = 7,
    }
}
