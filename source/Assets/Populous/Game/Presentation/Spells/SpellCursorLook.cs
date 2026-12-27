namespace Populous.Presentation.Spells
{
    /// <summary>What the cast-mode pointer draws.</summary>
    public enum SpellCursorLook : byte
    {
        /// <summary>The pointer alone (over the panel).</summary>
        Pointer = 0,

        /// <summary>The pointer and the spell's icon: a cast here is fine.</summary>
        Valid = 1,

        /// <summary>The icon under the red "no" sign: not over ground, no shaman, no charge or mana, or a target the spell refuses.</summary>
        Invalid = 2,

        /// <summary>
        /// Out of the shaman's range: the "no" sign and, right of the icon, the walk icon — she will walk there before she
        /// casts (the click is accepted).
        /// </summary>
        OutOfRange = 3,
    }
}
