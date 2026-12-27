namespace Populous.Simulation.Commands.Orders
{
    /// <summary>Sizes of the commands that list units (plan F6, D9 and Q13).</summary>
    public static class OrderLimits
    {
        /// <summary>
        /// Most unit ids one command lists: 4 bytes of count + 500 × 8 bytes fit the 4,096-byte blob
        /// (<see cref="CommandSink.MaxBlobBytes"/>). Scripts split bigger sets.
        /// </summary>
        public const int MaxListedUnits = 500;
    }
}
