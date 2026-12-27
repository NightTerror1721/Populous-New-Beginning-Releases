using System;

namespace Populous.Simulation.Vehicles
{
    /// <summary>A vehicle's crew marks.</summary>
    [Flags]
    public enum VehicleFlags : byte
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>Its disembark point was found standable and it has kept slow since (<c>VF_VALID_DISEMBARK_POSITION</c>).</summary>
        ValidDisembark = 1,

        /// <summary>Everyone aboard leaves as soon as the disembark point is valid (the popup's leave-all button, action 96).</summary>
        LeaveAll = 2,

        /// <summary>Out of service: nobody may board.</summary>
        OutOfService = 4,
    }
}
