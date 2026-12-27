namespace Populous.Simulation.Worship
{
    /// <summary>
    /// The door of a vault of knowledge: what its model shows. The view morphs from one to the next.
    /// </summary>
    public enum SiteDoor : byte
    {
        /// <summary>Shut, as it stands waiting (model 154).</summary>
        Shut = 0,

        /// <summary>Opened for the shaman (154 → 153 over 40 frames, then 153).</summary>
        Open = 1,

        /// <summary>Closing for good: the vault waits <c>sinkWait</c> turns (153 → 155 over 40 frames).</summary>
        Closing = 2,

        /// <summary>Closed (model 155): the vault waits <c>closedWait</c> turns more, then puts out who is inside and goes down.</summary>
        Closed = 3,
    }
}
