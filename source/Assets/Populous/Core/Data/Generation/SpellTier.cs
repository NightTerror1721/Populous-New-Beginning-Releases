namespace Populous.Data.Generation
{
    /// <summary>Spell quality by mana cost bands (F19.5 Q16): the spells a stone head may give.</summary>
    public enum SpellTier : byte
    {
        /// <summary>Cheap spells.</summary>
        Low = 0,

        /// <summary>Middle spells.</summary>
        Mid = 1,

        /// <summary>Expensive spells.</summary>
        High = 2,
    }
}
