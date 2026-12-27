namespace Populous.UI.Hud
{
    /// <summary>
    /// The kinds of game data the HUD watches (plan F13 D3): each has a version number (<see cref="IHudWorld.Version"/>)
    /// that grows when that data changes, so a presenter rebuilds its view model only when the number it saw moved.
    /// </summary>
    public enum HudDataKind : byte
    {
        /// <summary>The local tribe's mana, people, housing and buildings counts.</summary>
        Economy = 0,

        /// <summary>The local tribe's spells: availability, charges, bonus shots, progress, pauses.</summary>
        Spells = 1,

        /// <summary>The local tribe's buildings: availability and uses left.</summary>
        Buildings = 2,

        /// <summary>The follower census (counts per type and state; F13.4).</summary>
        Census = 3,

        /// <summary>The tribes in the level: in play, defeated, won.</summary>
        Tribes = 4,

        /// <summary>The terrain's heights (scanner base; F13.5).</summary>
        Terrain = 5,

        /// <summary>The message queue (F13.7).</summary>
        Messages = 6,

        /// <summary>The local tribe's selection.</summary>
        Selection = 7,

        /// <summary>
        /// Mana the local tribe was given at once (<c>mana.given</c>: the start mana, <c>give-mana</c>): the charge bars show
        /// their new state without gliding.
        /// </summary>
        ManaGiven = 8,
    }
}
