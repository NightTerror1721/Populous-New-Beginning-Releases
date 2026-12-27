using Populous.Core.Identity;

namespace Populous.Simulation.Selection
{
    /// <summary>
    /// Read side of the selection (plan F6.2), for presentation, the console and, from F15, scripts. Changes go through
    /// the selection commands.
    /// </summary>
    public interface ISelectionView
    {
        /// <summary>The match's selection rules.</summary>
        SelectionRules Rules { get; }

        /// <summary>A number that changes on every change of <paramref name="tribe"/>'s selection or groups (0 at the start).</summary>
        int VersionOf(TribeId tribe);

        /// <summary>Live selected units of <paramref name="tribe"/>; computed at most once per tick and version.</summary>
        int CountOf(TribeId tribe);

        /// <summary>True when <paramref name="unit"/> is a live unit selected by its owner.</summary>
        bool IsSelected(EntityId unit);

        /// <summary>The command groups of <paramref name="unit"/>; empty for a dead or foreign id.</summary>
        CommandGroupMask GroupsOf(EntityId unit);

        /// <summary>Live units of <paramref name="tribe"/> in command group <paramref name="group"/>.</summary>
        int CountInGroup(TribeId tribe, int group);

        /// <summary>The selected units of <paramref name="tribe"/>, in slot order (allocation-free <c>foreach</c>).</summary>
        SelectedUnits Selected(TribeId tribe);
    }
}
