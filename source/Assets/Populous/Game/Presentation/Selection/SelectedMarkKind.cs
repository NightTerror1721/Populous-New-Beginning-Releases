using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>What a selected follower shows (plan F6.7).</summary>
    public enum SelectedMarkKind : byte
    {
        /// <summary>A star above the head, as the original.</summary>
        Star = 0,

        /// <summary>The hover brackets, kept on.</summary>
        Brackets = 1,

        /// <summary>Nothing.</summary>
        None = 2,
    }
}
