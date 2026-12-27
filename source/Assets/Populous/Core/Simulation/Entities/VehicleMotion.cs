namespace Populous.Simulation.Entities
{
    /// <summary>Motion state of a vehicle (plan F7, D28); 4–6 are reserved for F10 and F12.</summary>
    public enum VehicleMotion : byte
    {
        /// <summary>Not moving.</summary>
        Stand = 0,

        /// <summary>Travelling to a goal.</summary>
        Travel = 1,

        /// <summary>Empty and drifting to the nearest shore.</summary>
        DriftToShore = 2,

        /// <summary>A vessel left on land.</summary>
        Stranded = 3,

        /// <summary>Wrecked on water: going down (F12.1.6, <c>vehicles.life</c>).</summary>
        Sinking = 4,

        /// <summary>Wrecked: rising to burst (a balloon; F12.1.6, <c>vehicles.life</c>).</summary>
        Rising = 5,

        /// <summary>Reserved (F10).</summary>
        Tumbling = 6,
    }
}
