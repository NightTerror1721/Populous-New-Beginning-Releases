namespace Populous.Simulation.Spells
{
    /// <summary>Which spells a <see cref="SetSpellChargingCommand"/> changes (the original's packets 0x56, 0x74, 0x75).</summary>
    public enum SpellChargingScope : byte
    {
        /// <summary>The one spell (packet 0x56: right click on its button).</summary>
        One = 0,

        /// <summary>Every available spell (packet 0x74).</summary>
        All = 1,

        /// <summary>
        /// Charge only this spell, or give the others back their charging when it is pressed again (packet 0x75: a toggle, the
        /// command's on/off value is not used).
        /// </summary>
        Only = 2,
    }
}
