namespace Populous.Simulation.Commands.Orders
{
    /// <summary>What <see cref="EditQueueCommand"/> does to each selected unit's order queue.</summary>
    public enum QueueEdit : byte
    {
        /// <summary>Drop the last queued order (the current one stays).</summary>
        RemoveLast = 0,

        /// <summary>Loop the queue: finished orders go to its back.</summary>
        RepeatOn = 1,

        /// <summary>Stop looping.</summary>
        RepeatOff = 2,
    }
}
