namespace Populous.AI.Tasks
{
    /// <summary>
    /// Priority class of a task (AI design, module "allocator"): a lower value wins. Task slots are kept free for the two
    /// highest classes (<c>reservedEmergency</c>, <c>reservedTactic</c>), so defence always finds room.
    /// </summary>
    public enum AiPriorityClass : byte
    {
        /// <summary>The base or the shaman is in danger.</summary>
        Emergency = 0,

        /// <summary>A strategic plan.</summary>
        Tactic = 1,

        /// <summary>Economy, housing, repairs.</summary>
        Maintenance = 2,

        /// <summary>Nice to have: worship, extra wood.</summary>
        Opportunistic = 3,
    }
}
