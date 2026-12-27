namespace Populous.Data.Definitions
{
    /// <summary>Where a unit waits when an order of a kind is done.</summary>
    public enum WaitWhenDone : byte
    {
        /// <summary>At the order's point (move).</summary>
        OrderPoint = 0,

        /// <summary>Where it stands (wood).</summary>
        WhereItStands = 1,
    }
}
