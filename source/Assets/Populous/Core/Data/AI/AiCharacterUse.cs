namespace Populous.Data.AI
{
    /// <summary>Where a character plays (catalogue <c>characters</c>).</summary>
    public enum AiCharacterUse : byte
    {
        /// <summary>Skirmish (offered and drawn at random) and campaign.</summary>
        Both = 0,
        /// <summary>Only when a level or script names it.</summary>
        Campaign = 1,
        /// <summary>
        /// Offered in the skirmish menu and named by levels or scripts, but never drawn at random: the reference character
        /// (<c>balanced</c>) that the self-play league measures every other one against.
        /// </summary>
        Standard = 2,
    }
}
