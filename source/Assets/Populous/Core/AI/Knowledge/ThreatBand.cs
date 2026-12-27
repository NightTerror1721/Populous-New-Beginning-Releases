namespace Populous.AI.Knowledge
{
    /// <summary>How strongly to answer a threat, from its severity (design module <c>threats</c>, decision Bands).</summary>
    public enum ThreatBand : byte
    {
        /// <summary>0-19: watch it (scouts, towers).</summary>
        Watch = 0,
        /// <summary>20-49: local defence.</summary>
        Local = 1,
        /// <summary>50-79: all free military and defensive spells.</summary>
        AllMilitary = 2,
        /// <summary>80-100: call to arms; shaman to safety or to the front; the strategist may switch to Defend.</summary>
        CallToArms = 3,
    }
}
