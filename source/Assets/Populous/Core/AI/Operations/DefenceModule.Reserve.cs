using Populous.AI.Knowledge;
using Populous.AI.Roster;
using Populous.AI.Squads;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The reserve (AI study 2026-12-26, P12): the soldiers with nothing to do wait together on the side of the base the enemy comes
    /// from, instead of each where it was trained. With few defenders near half of the attacks cost buildings, with many one in eleven.
    /// Nobody is claimed: waves, posts, defence and huts take them as before, and its place is worked out anew every time (nothing to save).
    /// </summary>
    public sealed partial class DefenceModule
    {
        /// <summary>A soldier this near the reserve's place, in cells, is there.</summary>
        public const int ReserveCells = 5;

        /// <summary>Soldiers with nothing to do from which they gather.</summary>
        public const int ReserveMin = 3;

        // Quiet thinks (16 turns each) between two looks: about 10 s.
        private const int ReserveEveryThinks = 8;

        // The reserve's place stays this far inside the build radius: beyond it Economy walks the idle back to the centre.
        private const int ReserveInsetCells = 2;

        private void KeepReserve(in AiContext context, BaseLayout layout)
        {
            if (_ai.Threats.Count > 0 || (context.Turn / PeriodTurns) % ReserveEveryThinks != 0 || !TryReservePlace(context, layout, out WorldCoord place))
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            OwnUnits own = context.Units;
            int idle = 0;
            int away = 0;
            for (int i = 0; i < own.Count && away < _units.Length; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                if (!unit.IsIdleOutside || !UnitRoles.Has(UnitRoleMask.Soldiers, unit.Role) || !context.Claims.IsFree(unit.Id)
                    || !layout.IsWithin(metrics, unit.Position, layout.DefenceRadius))
                {
                    continue;
                }

                idle++;
                if (!metrics.IsWithinUnits(unit.Position, place, ReserveCells * MapMetrics.UnitsPerCell) && SquadRunner.CanWalk(context, unit.Position, place))
                {
                    _units[away++] = unit.Id;
                }
            }

            if (idle >= ReserveMin && away > 0)
            {
                context.Orders.Send(MoveCommand.ForUnits(place, _units, away), AiTaskId.None);
            }
        }

        // The approach post nearest the known enemy building nearest home, drawn in to the build radius; false without one.
        private bool TryReservePlace(in AiContext context, BaseLayout layout, out WorldCoord place)
        {
            place = default;
            if (!TryNearestEnemy(context, layout.Centre, out WorldCoord enemy))
            {
                return false;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            DefencePlan plan = _ai.Defence;
            int best = int.MaxValue;
            for (int i = 0; i < plan.Count; i++)
            {
                ref readonly DefencePost post = ref plan.At(i);
                if (post.Kind != DefencePostKind.Guard || post.Origin != DefencePostOrigin.Ai || IsCore(in post))
                {
                    continue;
                }

                WorldCoord at = metrics.CellCenter(post.Cell);
                int distance = metrics.DistanceUnits(at, enemy);
                if (distance < best)
                {
                    best = distance;
                    place = at;
                }
            }

            if (best == int.MaxValue)
            {
                return false;
            }

            int reach = System.Math.Max(1, layout.BuildRadius - ReserveInsetCells) * MapMetrics.UnitsPerCell;
            int far = metrics.DistanceUnits(layout.Centre, place);
            if (far > reach)
            {
                WorldOffset way = metrics.Offset(layout.Centre, place);
                place = metrics.Wrap(layout.Centre + WorldOffset.FromRaw((int)((long)way.RawX * reach / far), (int)((long)way.RawZ * reach / far)));
            }

            if (!SnapToLand(context, metrics.CellOf(place), out CellCoord cell))
            {
                return false;
            }

            place = metrics.CellCenter(cell);
            return true;
        }

        private static bool TryNearestEnemy(in AiContext context, WorldCoord home, out WorldCoord at)
        {
            IWorldView view = context.View;
            at = default;
            int best = int.MaxValue;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribe == context.Tribe || view.Relations.IsAllied(tribe, context.Tribe))
                {
                    continue;
                }

                var known = new KnownEnemyCursor(context.Knowledge, view, tribe, EntityKind.Building);
                while (known.MoveNext())
                {
                    int distance = view.Map.Metrics.DistanceUnits(home, known.Current.Position);
                    if (distance < best)
                    {
                        best = distance;
                        at = known.Current.Position;
                    }
                }
            }

            return best < int.MaxValue;
        }
    }
}
