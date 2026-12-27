using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// <c>garrison</c> (the drum tower; tower rule): every <c>economy.huts.occupyEveryTurns</c> a non-brave standing idle on
    /// the door cell goes in, and is shown on the tower's attach point 1 (<see cref="HutOccupancy"/>).
    /// </summary>
    public sealed class GarrisonWork : IBuildingWork
    {
        /// <inheritdoc />
        public string Name => "garrison";

        /// <inheritdoc />
        public bool KeepsOccupantsOut => false;

        /// <inheritdoc />
        public bool Turn(World world, EntityId id, ref BuildingData building, long own, SimContext context)
        {
            HutOccupancy.Prune(world, id.Index, id);
            if (world.Definitions.Building(building.Definition).Has(BuildingRoles.AutoOccupy)
                && BuildingTurn.Every(own, world.Definitions.Source.Economy.Huts.OccupyEveryTurns) && HutOccupancy.FreeRoom(world, id) > 0)
            {
                BuildingAutoOccupy.Try(world, id, in building, true, context);
            }

            return false;
        }
    }
}
