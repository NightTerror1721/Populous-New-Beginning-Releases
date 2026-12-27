namespace Populous.UI.Info
{
    /// <summary>
    /// The fixed icons of an info popup (plan F9.16), as the layout names them; the view loads each by its sprite name
    /// (<see cref="ThingInfoView"/>). Person and command icons are keys the view gives from <see cref="FirstDynamic"/> on.
    /// </summary>
    public enum ThingInfoIcon
    {
        /// <summary>No icon.</summary>
        None = 0,

        /// <summary>A brave: the empty slot's silhouette and the fallback person.</summary>
        Brave = 1,

        /// <summary>A log.</summary>
        Log = 2,

        /// <summary>The dismantle sign.</summary>
        Dismantle = 3,

        /// <summary>The dismantle sign's blink frame (follows <see cref="Dismantle"/>).</summary>
        DismantleBlink = 4,

        /// <summary>The house.</summary>
        House = 5,

        /// <summary>The house under the pointer (follows <see cref="House"/>).</summary>
        HouseHover = 6,

        /// <summary>The house pressed (follows <see cref="HouseHover"/>).</summary>
        HousePressed = 7,

        /// <summary>The stalk under the box.</summary>
        Stalk = 8,

        /// <summary>The selected person's marker.</summary>
        Selected = 9,

        /// <summary>A shaman: the empty slot's silhouette at a site only shamans worship (hfx 80).</summary>
        Shaman = 10,

        /// <summary>The vehicle popup's leave-all button (hfx 60).</summary>
        Leave = 11,

        /// <summary>The leave-all button under the pointer (hfx 61).</summary>
        LeaveHover = 12,

        /// <summary>The first key the view gives to person and command icons.</summary>
        FirstDynamic = 16,
    }
}
