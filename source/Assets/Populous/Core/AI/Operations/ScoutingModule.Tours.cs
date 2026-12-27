using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Tours (the AI must not get stuck in the fog): a scout task holds its explorers from place to place
    /// (<see cref="AiTask.Tours"/>), so they walk on from where they stand instead of a new brave leaving the base for every
    /// place. A tour is a brave (up to <c>scouts</c> of them), the probe band or the overseas one; it is let go with nothing
    /// left to see, or not needed any more.
    /// </summary>
    public sealed partial class ScoutingModule
    {
        /// <summary>A tribe with fewer people than this spares one explorer at most.</summary>
        public const int FewPeople = 10;

        // Life of a tour from one place to the next: a walk of so many turns a cell (twice what a brave needs on flat land) besides the
        // task's own, which covers the detours.
        private const int TurnsPerCell = 30;

        // Coarse cells to each side given up round the place a vehicle has been to: its driver does not get off to look closer.
        private const int FlownOver = 1;

        // A base with another scout's place within so many cells of it is being checked already.
        private const int TakenCells = 6;

        private readonly EntityId[] _tourists = new EntityId[ProbeBand];

        // Gives every tour that got to its place the next one, or lets it go.
        private void ContinueTours(in AiContext context, BaseLayout layout)
        {
            AiTaskStore tasks = context.Tasks;
            int spare = LiveExplorers(context) - WantedExplorers(context);
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (!tasks.IsUsed(slot) || tasks.At(slot).Kind != AiTaskKind.Scout || !tasks.At(slot).Tours
                    || tasks.At(slot).Phase != ScoutTaskHandler.Waiting)
                {
                    continue;
                }

                ref AiTask tour = ref tasks.At(slot);
                Arrived(context, in tour);
                bool explorer = tour.Id != _probe && tour.Id != _overseas;
                bool needed = explorer ? spare <= 0 : !KnowsABase(context) && (tour.Id != _probe || !HoldsAtHome());
                if (needed && TryNext(context, layout, in tour, explorer, out WorldCoord next, out TribeId tribe, out WorldCoord from))
                {
                    tour.TargetPoint = next;
                    tour.TargetTribe = tribe;
                    tour.Phase = ScoutTaskHandler.SetOff;
                    tour.TimeoutTurns = (int)(context.Turn - tour.CreatedTurn) + LegTurns(context, from, next, !tour.TargetEntity.IsNone);
                    continue;
                }

                tour.TargetTribe = TribeId.Neutral;
                if (TryLand(context, layout, in tour, out WorldCoord shore))
                {
                    tour.TargetPoint = shore;
                    tour.Tours = false;
                    tour.Phase = ScoutTaskHandler.SetOff;
                    tour.TimeoutTurns = (int)(context.Turn - tour.CreatedTurn) + LegTurns(context, layout.Centre, shore, true);
                    continue;
                }

                tour.Phase = ScoutTaskHandler.Released;
                spare -= explorer ? 1 : 0;
            }
        }

        // What the tribe learns from a tour that got to its place, or could not.
        private void Arrived(in AiContext context, in AiTask tour)
        {
            if (!tour.TargetTribe.IsNeutral)
            {
                Checked(context, tour.TargetTribe, tour.FailReason == AiFailReason.None);
                return;
            }

            // What it did not see from there it will not see by coming again.
            _explored.GiveUp(context.Map, tour.TargetPoint, tour.TargetEntity.IsNone ? 0 : FlownOver);
        }

        private bool TryNext(
            in AiContext context, BaseLayout layout, in AiTask tour, bool explorer, out WorldCoord next, out TribeId tribe, out WorldCoord from)
        {
            next = default;
            from = default;
            tribe = TribeId.Neutral;
            if (!tour.TargetEntity.IsNone)
            {
                return TryFromVehicle(context, layout, tour.TargetEntity, out from, out next);
            }

            if (context.Claims.Collect(ClaimOwner.ForTask(tour.Id), _tourists) == 0 || !TaskUnits.TryPosition(context.View, _tourists[0], out from))
            {
                return false;
            }

            ReadOnlySpan<WorldCoord> others = OtherTargets(context, tour.Id);
            if (explorer && TryRecheck(context, others, out next, out tribe))
            {
                return true;
            }

            int land = context.Map.LandmassOf(context.View, from);
            int risk = explorer ? context.Parameters.Get(_ai.OperationsParameters.ScoutRisk) : AnyDanger;
            return ExplorationTargets.TryOnLand(context, _explored, land >= 0 ? land : HomeLand.Mass(context, layout), from, risk, others, out next);
        }

        // One new explorer a think, from the base, while there are fewer than wanted.
        private void StartExplorers(in AiContext context, BaseLayout layout)
        {
            if (LiveExplorers(context) >= WantedExplorers(context) || !TryIdleUnit(context, layout, false, out EntityId scout)
                || !TaskUnits.TryPosition(context.View, scout, out WorldCoord from))
            {
                return;
            }

            ReadOnlySpan<WorldCoord> others = OtherTargets(context, default);
            if (!TryRecheck(context, others, out WorldCoord target, out TribeId tribe)
                && !ExplorationTargets.TryOnLand(
                    context, _explored, HomeLand.Mass(context, layout), from, context.Parameters.Get(_ai.OperationsParameters.ScoutRisk), others, out target))
            {
                return;
            }

            _tourists[0] = scout;
            TryTour(context, target, tribe, EntityId.None, _tourists.AsSpan(0, 1), out _);
        }

        private bool TryTour(
            in AiContext context, WorldCoord target, TribeId tribe, EntityId vehicle, ReadOnlySpan<EntityId> units, out AiTaskId task)
        {
            if (!context.Ai.TryCreateTask(AiTaskKind.Scout, AiPriorityClass.Opportunistic, AiTaskOriginKind.Module, Id.Value, out task))
            {
                return false;
            }

            ref AiTask tour = ref context.Tasks.Get(task);
            tour.TargetPoint = target;
            tour.TargetTribe = tribe;
            tour.TargetEntity = vehicle;
            tour.Tours = true;
            if (TaskUnits.TryPosition(context.View, units[0], out WorldCoord from))
            {
                tour.TimeoutTurns = LegTurns(context, from, target, !vehicle.IsNone);
            }

            for (int i = 0; i < units.Length; i++)
            {
                context.Claims.TryClaim(units[i], ClaimOwner.ForTask(task));
            }

            return true;
        }

        private static int LegTurns(in AiContext context, WorldCoord from, WorldCoord to, bool rides)
        {
            int cells = context.View.Map.Metrics.DistanceUnits(from, to) / MapMetrics.UnitsPerCell;
            long turns = (ScoutTaskHandler.WalkTurns * (rides ? OverseasTimeoutFactor : 1)) + (cells * TurnsPerCell);
            return (int)Math.Max(1, turns * context.Parameters.Get(context.Ai.Frame.TaskTimeoutPercent) / 100);
        }

        private int WantedExplorers(in AiContext context)
        {
            int wanted = context.Parameters.Get(_ai.OperationsParameters.Scouts);
            bool fewer = KnowsABase(context) || _ai.Shared.Census.Totals(context.Tribe).People < FewPeople;
            return fewer ? Math.Min(1, wanted) : wanted;
        }

        private int LiveExplorers(in AiContext context)
        {
            AiTaskStore tasks = context.Tasks;
            int count = 0;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && IsExplorer(in tasks.At(slot)))
                {
                    count++;
                }
            }

            return count;
        }

        // A scout of this module that is neither the probe nor the overseas one (a save of before the tours holds some that do not tour).
        private bool IsExplorer(in AiTask task) =>
            task.Kind == AiTaskKind.Scout && task.OriginKind == AiTaskOriginKind.Module && task.Id != _probe && task.Id != _overseas
            && !(task.Tours && task.Phase == ScoutTaskHandler.Released);

        // Where the live scouts go, but the one of except.
        private ReadOnlySpan<WorldCoord> OtherTargets(in AiContext context, AiTaskId except)
        {
            AiTaskStore tasks = context.Tasks;
            int count = 0;
            for (int slot = 0; slot < tasks.Capacity && count < _targets.Length; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.Scout && tasks.At(slot).Id != except)
                {
                    _targets[count++] = tasks.At(slot).TargetPoint;
                }
            }

            return _targets.AsSpan(0, count);
        }

        // A known enemy base due a re-check that nobody else goes to.
        private bool TryRecheck(in AiContext context, ReadOnlySpan<WorldCoord> others, out WorldCoord target, out TribeId tribe)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            long recheck = context.Parameters.Get(_ai.OperationsParameters.RecheckTicks);
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId enemy = TribeId.FromRaw((byte)raw);
                if (enemy == context.Tribe || context.View.Relations.IsAllied(context.Tribe, enemy) || context.Tick - _checked[raw] < recheck)
                {
                    continue;
                }

                EnemyEstimate estimate = _ai.Knowledge.Estimate(enemy, context.Tick, metrics);
                if (estimate.HasBase && !IsTaken(metrics, estimate.BaseCentre, others))
                {
                    target = estimate.BaseCentre;
                    tribe = enemy;
                    return true;
                }
            }

            target = default;
            tribe = TribeId.Neutral;
            return false;
        }

        private static bool IsTaken(MapMetrics metrics, WorldCoord at, ReadOnlySpan<WorldCoord> others)
        {
            for (int i = 0; i < others.Length; i++)
            {
                if (metrics.IsWithinUnits(others[i], at, TakenCells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
