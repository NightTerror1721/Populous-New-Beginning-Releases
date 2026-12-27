using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Presentation.Fog;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// Who leaves <see cref="Footprints"/>: each turn, everybody drawn with a run of the common people (draw numbers 0, 0x28
    /// and 0x48: wild, brave … firewarrior, the same with wood). The shaman's run is another (616 …) and leaves none, nor does
    /// the angel, which flies. Nobody the viewer does not see leaves any.
    /// </summary>
    public sealed class FootprintTracker
    {
        private long _turn = long.MinValue;

        /// <summary>Adds the prints of the turn <paramref name="world"/> is in, once a turn. 0 B.</summary>
        public void Update(IWorldView world, ViewerSight sight, Footprints footprints)
        {
            long turn = world.Tick / System.Math.Max(1, world.Definitions.Converter.TicksPerUnit);
            if (turn == _turn)
            {
                return;
            }

            _turn = turn;
            EntityPoolView<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (Leaves(world, in unit) && (sight == null || !sight.Hides(unit.Owner, unit.Transform.Position)))
                {
                    footprints.Add(unit.Transform.Position);
                }
            }
        }

        private static bool Leaves(IWorldView world, in UnitData unit)
        {
            if ((unit.Pose != UnitPose.Walking && unit.Pose != UnitPose.Fleeing) || unit.InBuilding || unit.InVehicle)
            {
                return false;
            }

            UnitRole role = world.Definitions.Unit(unit.Definition).Role;
            return role != UnitRole.Shaman && role != UnitRole.AngelOfDeath;
        }
    }
}
