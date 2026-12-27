namespace Populous.Core.Serialization
{
    /// <summary>
    /// State that goes into a match save (plan F17.3). Written and read by hand, field by field, in the same order:
    /// <see cref="ReadState"/> restores exactly what <see cref="WriteState"/> wrote into an object built the same way
    /// (the load builds the match as a new one first). Every field that changes during a match must be in both.
    /// </summary>
    public interface ISavedState
    {
        /// <summary>Writes the state.</summary>
        void WriteState(StateWriter writer);

        /// <summary>Restores the state written by <see cref="WriteState"/>; throws <see cref="StateFormatException"/> on bad data.</summary>
        void ReadState(StateReader reader);
    }
}
