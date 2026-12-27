namespace Populous.UI.Hud.Announcements
{
    /// <summary>What a found reward shows.</summary>
    public enum AnnounceRewardKind : byte
    {
        /// <summary>Mana (and any reward without its own sequence): the sparkles fly to the shaman icon.</summary>
        Mana = 0,

        /// <summary>A spell: its icon flies to its button, with the companion spray.</summary>
        Spell = 1,

        /// <summary>A building: its model breaks up and flies to its button, with the companion spray.</summary>
        Building = 2,
    }
}
