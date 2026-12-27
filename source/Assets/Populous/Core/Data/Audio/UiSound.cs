namespace Populous.Data.Audio
{
    /// <summary>
    /// The interface's sounds (plan F14.6): what the UI asks for, by meaning. <c>audio.json</c> <c>ui</c> names the sound of
    /// each (<see cref="UiSounds.Key"/>).
    /// </summary>
    public enum UiSound : byte
    {
        /// <summary>A button, a message or a panel entry pressed in a match.</summary>
        Click = 0,

        /// <summary>A window opens in a match.</summary>
        OpenWindow = 1,

        /// <summary>A front-end menu entry chosen (0x66 <c>selectfe</c>).</summary>
        FrontEndSelect = 2,

        /// <summary>A spell button of the panel (0x73).</summary>
        SpellButton = 3,

        /// <summary>A building button of the panel (0x60).</summary>
        BuildingButton = 4,

        /// <summary>A click inside the scanner circle moves the view (no sample in the original).</summary>
        ScannerClick = 5,

        /// <summary>A message drops in (0xe3).</summary>
        MessageCreate = 6,

        /// <summary>A falling message bounces (0xe4).</summary>
        MessageBounce = 7,

        /// <summary>A building plan placed.</summary>
        BuildingPlaced = 8,

        /// <summary>A placement refused (0x25).</summary>
        PlacementRefused = 9,

        /// <summary>The plan turned (0x26).</summary>
        BuildingRotated = 10,

        /// <summary>A camera point stored (0xdd, Shift + Z / X / C / V).</summary>
        ReturnZoomSet = 11,

        /// <summary>The tower intruder alarm (0x23 <c>fgtalarm</c>).</summary>
        TowerAlarm = 12,

        /// <summary>The commandee toggle turned to on-screen followers.</summary>
        LocalCountsOn = 13,

        /// <summary>The commandee toggle turned back to every follower.</summary>
        LocalCountsOff = 14,
    }
}
