namespace Populous.Simulation.Commands
{
    /// <summary>A command's inline data: four 64-bit fields (32 bytes), enough for ids, cells and amounts. Bigger data goes to the blob.</summary>
    public struct CommandPayload
    {
        /// <summary>First field.</summary>
        public long A;

        /// <summary>Second field.</summary>
        public long B;

        /// <summary>Third field.</summary>
        public long C;

        /// <summary>Fourth field.</summary>
        public long D;
    }
}
