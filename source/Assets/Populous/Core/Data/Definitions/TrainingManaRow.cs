namespace Populous.Data.Definitions
{
    /// <summary>
    /// One row of <c>economy.training.mana</c> (plan F11.6): the mana one trained person of <see cref="Unit"/> costs any tribe
    /// before the band percent (the original's human player's <c>HUMAN_TRAIN_MANA_*</c>; its computer player's
    /// <c>CP_TRAIN_MANA_*</c> are gone since every tribe plays by the same rules).
    /// </summary>
    public readonly struct TrainingManaRow
    {
        /// <summary>A row.</summary>
        /// <exception cref="System.ArgumentException">An empty unit id or a negative amount.</exception>
        public TrainingManaRow(string unit, int mana)
        {
            Unit = DefinitionId.Require(unit, "economy.training.mana unit");
            Mana = DefinitionId.NotNegative(mana, "economy.training.mana." + unit, "mana");
        }

        /// <summary>Unit definition id (the produced type).</summary>
        public string Unit { get; }

        /// <summary>Mana of one trained person.</summary>
        public int Mana { get; }
    }
}
