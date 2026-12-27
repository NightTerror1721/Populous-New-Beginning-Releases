namespace Populous.Simulation.Armageddon
{
    /// <summary>The phases of Armageddon (Script4 <c>ARMA_SS_*</c>), and off.</summary>
    public enum ArmageddonPhase : byte
    {
        /// <summary>The mode is not running.</summary>
        Off = 0,

        /// <summary>Phase 0 <c>PREPARE_LAND</c>: the arena rises, the sites go.</summary>
        Land = 1,

        /// <summary>Phase 1 <c>PREPARE_FIGHTERS</c>: shamans placed, people sent to their ranks in batches, then the wait.</summary>
        LineUp = 2,

        /// <summary>Phase 2 <c>FIGHTING</c>: silence, the charge, war cries, the shaman duel, until one side is left.</summary>
        Fight = 3,
    }
}
