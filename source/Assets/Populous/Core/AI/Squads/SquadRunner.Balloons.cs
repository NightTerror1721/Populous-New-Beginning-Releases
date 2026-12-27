using Populous.AI.MapAnalysis;
using Populous.AI.Tasks;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;

namespace Populous.AI.Squads
{
    /// <summary>The balloons of a wave that embarks: they come to the wave, which does not walk to wherever they hang.</summary>
    public sealed partial class SquadRunner
    {
        /// <summary>Cells between the places where a wave's balloons come down for it, three by three round its rally point.</summary>
        public const int BalloonGapCells = 2;

        // True when the vehicle in the slot is no crewed balloon, or one that waits at its place by the rally point: it can be
        // boarded. Any other is steered there by its driver (by the nearest of the waves that embark) and is passed over for now.
        private bool BalloonIsHere(in Squad squad, in AiTask task, in AiContext context, int vehicleSlot, ref int balloons)
        {
            IWorldView view = context.View;
            ref readonly VehicleData vehicle = ref view.Entities.Vehicles.Read(vehicleSlot);
            if (!view.Definitions.Vehicle(vehicle.Definition).Flies || view.Crew.Driver(vehicleSlot).IsNone)
            {
                return true;
            }

            MapMetrics metrics = view.Map.Metrics;
            CellCoord rally = metrics.CellOf(squad.Rally);
            CellCoord place = metrics.WrapCell(rally.X + (((balloons % 3) - 1) * BalloonGapCells), rally.Z + (((balloons / 3 % 3) - 1) * BalloonGapCells));
            balloons++;
            WorldCoord spot = WalkableLand.TrySnap(view, place, BalloonGapCells, out CellCoord open) ? metrics.CellCenter(open) : squad.Rally;
            if (metrics.IsWithinUnits(vehicle.Transform.Position, spot, MapMetrics.UnitsPerCell))
            {
                return view.Crew.IsUsable(vehicleSlot);
            }

            if (!vehicle.Movement.IsMoving && NearestWave(context, task.Id, squad.Rally, vehicleSlot))
            {
                _board[0] = view.Crew.Driver(vehicleSlot);
                context.Orders.Send(MoveCommand.ForUnits(spot, _board, 1), task.Id);
            }

            return false;
        }
    }
}
