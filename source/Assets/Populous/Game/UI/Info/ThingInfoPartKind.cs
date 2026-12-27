namespace Populous.UI.Info
{
    /// <summary>What one drawn piece of an info popup is.</summary>
    public enum ThingInfoPartKind : byte
    {
        /// <summary>A module box: translucent fill and light top-left, dark bottom-right lines.</summary>
        Box = 0,

        /// <summary>An hfx0-0 sprite at 1:1, with or without its near-black shadow.</summary>
        Icon = 1,

        /// <summary>An hfx0-0 sprite drawn as a translucent near-black silhouette (an empty slot, a missing log).</summary>
        Silhouette = 2,

        /// <summary>A vertical bar filled from the bottom (birth, upgrade, health).</summary>
        Bar = 3,

        /// <summary>The 1.5's horizontal building health bar over the box.</summary>
        HealthBar = 4,

        /// <summary>The hover highlight behind a slot icon or the house.</summary>
        Highlight = 5,

        /// <summary>A training building's horizontal bar on top, in its owner's colour (<see cref="ThingInfoPart.Tint"/> = tribe raw).</summary>
        TrainingBar = 6,
    }
}
