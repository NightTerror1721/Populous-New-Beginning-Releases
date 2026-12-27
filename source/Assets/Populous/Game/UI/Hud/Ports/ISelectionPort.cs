using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.UI.Hud.Ports
{
    /// <summary>
    /// Selection presses of the panel (counts per type, followers page: select one / 5 / all, deselect, zoom and cycle). The
    /// composition root turns them into selection commands for the local tribe, as the pointer controller does.
    /// </summary>
    public interface ISelectionPort
    {
        /// <summary>
        /// Selects up to <paramref name="count"/> (0 = all) followers of <paramref name="tribe"/> of person type
        /// <paramref name="unit"/>, on screen only when <paramref name="onScreenOnly"/>; adds to the selection.
        /// </summary>
        void SelectOfType(TribeId tribe, DefinitionIndex unit, int count, bool onScreenOnly);

        /// <summary>Removes up to <paramref name="count"/> (0 = all) of type <paramref name="unit"/> from the selection.</summary>
        void DeselectOfType(TribeId tribe, DefinitionIndex unit, int count);

        /// <summary>Moves the camera to the next follower of type <paramref name="unit"/> (cycles on repeated calls).</summary>
        void ZoomToNextOfType(TribeId tribe, DefinitionIndex unit);

        /// <summary>Adds the tribe's shaman to the selection (her portrait; inside a building too, never a ghost).</summary>
        void SelectShaman(TribeId tribe);

        /// <summary>Moves the camera to the tribe's shaman (her portrait), if it has one.</summary>
        void ZoomToShaman(TribeId tribe);
    }
}
