using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Armageddon
{
    /// <summary>Read view of the Armageddon mode (plan F11.5): what the views, the AI and scripts may see.</summary>
    public interface IArmageddonView
    {
        /// <summary>True while the mode runs.</summary>
        bool IsActive { get; }

        /// <summary>The phase.</summary>
        ArmageddonPhase Phase { get; }

        /// <summary>Turns since the phase began.</summary>
        int PhaseTurns { get; }

        /// <summary>The phase's countdown, −1 when not running.</summary>
        int Countdown { get; }

        /// <summary>The arena's centre.</summary>
        WorldCoord Centre { get; }

        /// <summary>The tribe that cast it (neutral for a command or a script).</summary>
        TribeId Caster { get; }

        /// <summary>Tribes with a slot.</summary>
        int SlotCount { get; }

        /// <summary>The camera rumble level.</summary>
        int Rumble { get; }

        /// <summary>Turns to the next shaman duel.</summary>
        int DuelCountdown { get; }

        /// <summary>Turns of war cries left.</summary>
        int CryTurns { get; }

        /// <summary>True once the charge was given.</summary>
        bool Charged { get; }

        /// <summary>True when the armies were drawn at random.</summary>
        bool RandomArmies { get; }

        /// <summary>The slot of <paramref name="tribe"/>, −1 when it has none.</summary>
        int OrderOf(TribeId tribe);

        /// <summary>The heading of <paramref name="tribe"/>'s slot, 2,048ths of a turn.</summary>
        int HeadingOf(TribeId tribe);

        /// <summary>Its people after the muster.</summary>
        int PopulationOf(TribeId tribe);

        /// <summary>People of <paramref name="tribe"/> not yet lined up.</summary>
        int PendingCount(TribeId tribe);
    }
}
