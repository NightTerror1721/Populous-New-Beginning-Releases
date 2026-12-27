namespace Populous.Simulation.Commands
{
    /// <summary>Why a command had no effect (reported as a <c>CommandRejected</c> event; commands never throw in the tick).</summary>
    public enum CommandRejectReason : byte
    {
        /// <summary>Not rejected: applied.</summary>
        None = 0,

        /// <summary>No handler for its kind.</summary>
        UnknownKind = 1,

        /// <summary>Not allowed here or now (e.g. a session command reaching the tick).</summary>
        NotAllowed = 2,

        /// <summary>Arguments out of range.</summary>
        InvalidArguments = 3,

        /// <summary>The target does not exist or belongs to someone else.</summary>
        WrongTarget = 4,

        /// <summary>A cheat, and cheats are off in this match.</summary>
        CheatsDisabled = 5,

        /// <summary>The target is hidden by the fog of war from the issuing tribe (plan F13.12).</summary>
        NotVisible = 6,
    }
}
