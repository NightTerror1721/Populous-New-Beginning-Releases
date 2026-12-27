namespace Populous.Data.Audio
{
    /// <summary>Names of <see cref="UiSound"/> in <c>audio.json</c> and the original's sounds.</summary>
    public static class UiSounds
    {
        /// <summary>Number of <see cref="UiSound"/> values.</summary>
        public const int Count = 15;

        private static readonly string[] Keys =
        {
            "click", "openWindow", "frontEndSelect", "spellButton", "buildingButton", "scannerClick", "messageCreate", "messageBounce",
            "buildingPlaced", "placementRefused", "buildingRotated", "returnZoomSet", "towerAlarm",
            "localCountsOn", "localCountsOff",
        };

        private static readonly string[] Originals =
        {
            "original/confirm", "original/pageturn", "original/opt-select", "original/spell-click", "original/select-bldg",
            "original/gui-click", "original/info-bounce", "original/info-drop", "original/bldg-stamp", "original/nobldg-stamp",
            "original/bldg-rotate", "original/bookmark-set", "original/fight-alarm",
            "original/zoomin", "original/zoomout",
        };

        /// <summary>The key of <paramref name="sound"/> in <c>audio.json</c> <c>ui</c>.</summary>
        public static string Key(UiSound sound) => Keys[(int)sound];

        /// <summary>The value of <paramref name="key"/>, or -1.</summary>
        public static int IndexOf(string key) => System.Array.IndexOf(Keys, key);

        /// <summary>The original game's sound of each <see cref="UiSound"/> (the default table).</summary>
        public static string[] Defaults() => (string[])Originals.Clone();
    }
}
