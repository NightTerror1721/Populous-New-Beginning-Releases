namespace Populous.Simulation.Selection
{
    /// <summary>How a selection command combines with the current selection (plan F6.2).</summary>
    public enum SelectionMode : byte
    {
        /// <summary>The new units become the selection (the old one is cleared first).</summary>
        Replace = 0,

        /// <summary>The new units join the selection (Ctrl).</summary>
        Add = 1,

        /// <summary>One unit: selected → deselected, else selected (Ctrl + click on a selected follower, plan F6, D21).</summary>
        Toggle = 2,
    }
}
