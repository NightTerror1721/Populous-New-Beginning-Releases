namespace Populous.Data.Definitions
{
    /// <summary>
    /// One band of <c>economy.training.bands</c> (plan F11.6): from <see cref="From"/> people of the produced type the tribe
    /// has, training costs <see cref="Percent"/> % (the original's <c>TRAIN_MANA_BAND_*</c>).
    /// </summary>
    public readonly struct TrainingBand
    {
        /// <summary>A band.</summary>
        /// <exception cref="System.ArgumentException">A negative value.</exception>
        public TrainingBand(int from, int percent)
        {
            From = DefinitionId.NotNegative(from, "economy.training.bands", "from");
            Percent = DefinitionId.NotNegative(percent, "economy.training.bands", "percent");
        }

        /// <summary>Least count of the produced type for this band.</summary>
        public int From { get; }

        /// <summary>Cost percent.</summary>
        public int Percent { get; }
    }
}
