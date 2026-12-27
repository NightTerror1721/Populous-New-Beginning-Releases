namespace Populous.Input.Spells
{
    /// <summary>What a click on the map did in cast mode (actions 0x6a / 0x6b).</summary>
    public enum SpellCastResult : byte
    {
        /// <summary>No spell chosen: nothing.</summary>
        NotActive = 0,

        /// <summary>The cast was sent (the shaman walks into range first when she must).</summary>
        Sent = 1,

        /// <summary>No charge and no mana for it: hint 587 ("You don't have enough Mana…"), nothing sent, the mode stays.</summary>
        CannotPay = 2,

        /// <summary>The sink refused the command.</summary>
        Refused = 4,
    }
}
