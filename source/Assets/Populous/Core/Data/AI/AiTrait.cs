namespace Populous.Data.AI
{
    /// <summary>A personality trait of an AI character, 0-100 (catalogue <c>characters</c>, plan F15.11a).</summary>
    public enum AiTrait : byte
    {
        /// <summary>Attacks early and often.</summary>
        Aggression = 0,
        /// <summary>Defends, avoids risk.</summary>
        Caution = 1,
        /// <summary>Tricks, raids, unexpected sides.</summary>
        Cunning = 2,
        /// <summary>Grows and takes land.</summary>
        Expansion = 3,
        /// <summary>Worship and conversion.</summary>
        Faith = 4,
        /// <summary>Spells first.</summary>
        Magic = 5,
        /// <summary>Waits for the right moment.</summary>
        Patience = 6,
        /// <summary>Big, tight armies.</summary>
        Cohesion = 7,
        /// <summary>Grudges.</summary>
        Vengefulness = 8,
        /// <summary>Learns from what works.</summary>
        Adaptability = 9,
    }
}
