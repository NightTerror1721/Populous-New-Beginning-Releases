namespace Populous.AI.Operations
{
    /// <summary>Where a defence post stands (inspector, scripts).</summary>
    public enum AiPostState : byte
    {
        /// <summary>No unit on it and none on the way: it waits to be staffed (remakeDelay, budget, no soldier free).</summary>
        Waiting = 0,

        /// <summary>Units are on the way and none is there yet.</summary>
        OnTheWay = 1,

        /// <summary>Fewer units than it wants.</summary>
        Short = 2,

        /// <summary>Every unit it wants.</summary>
        Staffed = 3,
    }
}
