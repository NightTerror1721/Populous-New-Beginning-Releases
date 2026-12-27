namespace Populous.UI.Spells
{
    /// <summary>The tooltip of a spell button.</summary>
    public enum SpellTooltip : byte
    {
        /// <summary>None (the empty slot).</summary>
        None = 0,

        /// <summary>The spell's own (in the original: texts 814 …; key <c>spell-{id}</c>).</summary>
        Spell = 1,

        /// <summary>"This spell is not available yet" (text 0x342 = 834; key <c>spell-unavailable</c>), for a discoverable spell.</summary>
        NotAvailable = 2,
    }
}
