using Populous.Simulation.Entities;

namespace Populous.Input.Buildings
{
    /// <summary>What the temporary build mode holds (plan F9.6, D17): open or not, the building picked and its quarter turn.</summary>
    public readonly struct BuildModeState
    {
        /// <summary>A state.</summary>
        public BuildModeState(bool active, DefinitionIndex building, int key, int quarter)
        {
            Active = active;
            Building = building;
            Key = key;
            Quarter = quarter & 3;
        }

        /// <summary>True while build mode is open.</summary>
        public bool Active { get; }

        /// <summary>The building being placed.</summary>
        public DefinitionIndex Building { get; }

        /// <summary>Its key, 1 … 8.</summary>
        public int Key { get; }

        /// <summary>Quarter turns, 0 … 3.</summary>
        public int Quarter { get; }

        /// <summary>True when key 9 picked the guard post (plan F9.14, D17): one cell, placed as <c>order.guard</c>.</summary>
        public bool IsGuardPost => Key == BuildModeController.GuardPostKey;
    }
}
