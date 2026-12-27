namespace Populous.UI.Spells
{
    public enum SpellButtonState : byte
    {
        /// <summary>Not owned, no charge, not in a discovery: the empty slot (translucent normal frame only, off).</summary>
        None = 0,

        /// <summary>Owned, no charge: enabled.</summary>
        Owned = 1,

        /// <summary>Has charges (normal or bonus; every spell with the cheat): enabled.</summary>
        Charged = 3,

        /// <summary>Not owned, no charge, but a discovery of the level can give it: "?", tooltip 834, off.</summary>
        Discoverable = 4,
    }
}
