using Populous.Core.Identity;

namespace Populous.Simulation.Events
{
    /// <summary>Why a command group's number shows (plan F6.6, D19).</summary>
    public enum GroupShownKind : byte
    {
        /// <summary>The group was made from the selection (Shift + key).</summary>
        Assigned = 0,

        /// <summary>The group was selected (key, Ctrl + key, Alt + key).</summary>
        Recalled = 1,
    }
}
