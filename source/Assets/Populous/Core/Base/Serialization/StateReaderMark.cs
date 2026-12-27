namespace Populous.Core.Serialization
{
    /// <summary>A place in a <see cref="StateReader"/> to go back to (<see cref="StateReader.Mark"/>, <see cref="StateReader.Reset"/>).</summary>
    public readonly struct StateReaderMark
    {
        internal StateReaderMark(int position, int depth)
        {
            Position = position;
            Depth = depth;
        }

        internal int Position { get; }

        internal int Depth { get; }
    }
}
