using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// Where the camera looks for a command group (plan F6.6, Q7): at its first member in slot order, as the 1.5 does
    /// (F6.0). Not an average: a group spread around the wrapped planet has no meaningful centre. Allocation-free.
    /// </summary>
    public static class GroupFocus
    {
        /// <summary>The focus point of <paramref name="tribe"/>'s group <paramref name="group"/>; false when it has no member.</summary>
        public static bool TryFind(IWorldView world, TribeId tribe, int group, out WorldCoord point)
        {
            if (world != null && !tribe.IsNeutral)
            {
                EntityPoolView<UnitData> units = world.Entities.Units;
                foreach (int slot in units.Slots)
                {
                    ref readonly UnitData unit = ref units.Read(slot);
                    if (unit.Owner == tribe && unit.Groups.Contains(group))
                    {
                        point = unit.Transform.Position;
                        return true;
                    }
                }
            }

            point = default;
            return false;
        }
    }
}
