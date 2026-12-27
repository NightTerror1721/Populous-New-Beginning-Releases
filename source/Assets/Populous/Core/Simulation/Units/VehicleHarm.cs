using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// Damage to boats and balloons (in the original: health −= damage when the vehicle is not the attacker's; an ally's is
    /// hurt). A vehicle at 0 health is wrecked by the vehicle rules of F12; until then its health only falls.
    /// </summary>
    public static class VehicleHarm
    {
        /// <summary>Takes <paramref name="amount"/> of the health of <paramref name="vehicle"/> for <paramref name="by"/>; false when nothing happened.</summary>
        public static bool Damage(World world, EntityId vehicle, int amount, TribeId by)
        {
            if (amount <= 0 || vehicle.Kind != EntityKind.Vehicle || !world.Entities.Vehicles.IsAlive(vehicle))
            {
                return false;
            }

            ref VehicleData data = ref world.Entities.Vehicles.Get(vehicle);
            if (data.Owner == by || data.Health <= 0)
            {
                return false;
            }

            data.Health = Math.Max(0, data.Health - amount);
            return true;
        }
    }
}
