using Populous.AI.Operations;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.AI.Squads
{
    /// <summary>
    /// A wave that sails along the coast of its own land. People aboard sent to a place their boat's shore is joined to on foot get
    /// off at once and walk, so it is sent to the water by its landing first and to the landing itself once it is near.
    /// </summary>
    public sealed partial class SquadRunner
    {
        /// <summary>A boat this near the landing, in cells, is told to put its people ashore there.</summary>
        public const int AshoreCells = 5;

        /// <summary>A boat at rest anywhere this long after the wave sailed (10 s) puts them ashore where it is.</summary>
        public const int AshoreTicks = 480;

        // Where a wave aboard is sent first.
        private static WorldCoord RideTo(in Squad squad, in AiContext context) =>
            SailsCoast(in squad, context) && RoutePlanner.TryWaterBy(context, squad.Landing, out WorldCoord water) ? water : squad.Landing;

        private static bool SailsCoast(in Squad squad, in AiContext context) =>
            squad.Mode == AttackMode.Boat && !squad.Homeward && CanWalk(context, squad.Rally, squad.Landing);

        // Once a second: the members whose boat has come near the landing, or lies still, go on to the landing itself.
        private void PutAshore(ref Squad squad, in AiTask task, in AiContext context, int count)
        {
            if (context.Tick - squad.OrderTick < context.Clock.Ticks(ResendTicks) || !SailsCoast(in squad, context))
            {
                return;
            }

            squad.OrderTick = context.Tick;
            IWorldView view = context.View;
            bool late = context.Tick - squad.Since >= context.Clock.Ticks(AshoreTicks);
            int listed = 0;
            for (int i = 0; i < count; i++)
            {
                if (!view.Entities.Units.TryRead(_units[i], out int slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref view.Entities.Units.Read(slot);
                if (!unit.InVehicle || !view.Entities.Vehicles.TryRead(unit.Inside, out int boat))
                {
                    continue;
                }

                ref readonly VehicleData vehicle = ref view.Entities.Vehicles.Read(boat);
                bool sent = vehicle.Movement.IsMoving && vehicle.Movement.RequestedGoal == squad.Landing;
                if (!sent && (view.Map.Metrics.IsWithinUnits(vehicle.Transform.Position, squad.Landing, AshoreCells * MapMetrics.UnitsPerCell)
                    || (late && !vehicle.Movement.IsMoving)))
                {
                    _list[listed++] = _units[i];
                }
            }

            if (listed > 0)
            {
                MoveCommand ashore = MoveCommand.ForUnits(squad.Landing, _list, listed);
                ashore.Flags = OrderFlags.Force;
                context.Orders.Send(ashore, task.Id);
            }
        }
    }
}
