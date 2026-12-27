namespace Populous.UI.Hud.Announcements
{
    /// <summary>A sparkle colour as a script names it; resolved to a tint (0 = untinted, else a tribe) when it starts.</summary>
    public enum AnnounceColour : byte
    {
        /// <summary>Untinted sprite (remap page 0).</summary>
        Plain = 0,

        /// <summary>Each sparkle one of tribes 1–4 at random (colour ≥ 100 in the original).</summary>
        RandomTribe = 1,

        /// <summary>The local tribe.</summary>
        Local = 2,

        /// <summary>The dead shaman's tribe.</summary>
        Victim = 3,

        /// <summary>The killer's tribe.</summary>
        Killer = 4,
    }
}
