using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Roster;
using Populous.AI.Saving;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Scouting manager (plan F15.5c, design module <c>scouting</c>): only under fog of war (without it the tribe knows
    /// everything already). Every 32 turns it keeps <c>scouts</c> braves touring the land (<c>ScoutingModule.Tours.cs</c>): each goes from
    /// place to place, first to a known enemy base not checked for <c>recheckTicks</c>, else to where it uncovers most of its land mass for
    /// the walk, within <c>scoutRisk</c> and away from the others (<see cref="ExplorationTargets"/>). With <c>watchChokepoints</c> one unit
    /// guards the choke of each approach to the base. With no hostile base known after <c>firstAttackAfter</c>, a probe band of
    /// <see cref="ProbeBand"/> soldiers tours in force (danger ignored), and a balloon or boat explores beyond the home land mass
    /// (<c>ScoutingModule.Overseas.cs</c>).
    /// </summary>
    public sealed partial class ScoutingModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new ScoutingFactory();

        /// <summary>Most watch posts held at once.</summary>
        public const int MaxWatchPosts = 4;

        private readonly TribeAi _ai;
        private readonly long[] _checked = new long[TribeId.MaxTribes + 1];
        private readonly WorldCoord[] _targets = new WorldCoord[AiTaskStore.DefaultCapacity];
        private readonly ExploredMap _explored = new ExploredMap();

        private ScoutingModule(TribeAi ai)
        {
            _ai = ai;
            _probeFailedTick = -ai.Shared.Clock.Ticks(ProbeRetryTicks);
            _overseasFailedTick = -ai.Shared.Clock.Ticks(OverseasRetryTicks);
            for (int i = 0; i < _checked.Length; i++)
            {
                _checked[i] = long.MinValue / 2;
            }
        }

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Scouting;

        /// <inheritdoc />
        public int PeriodTurns => 32;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            BaseLayout layout = _ai.Base;
            if (!_ai.Shared.Fog || _ai.Knowledge.Omniscient || !layout.HasCentre)
            {
                return;
            }

            _explored.Look(context, _ai.Shared.Visibility);
            ContinueTours(context, layout);
            StartExplorers(context, layout);
            Probe(context, layout);
            Overseas(context, layout);
            bool watch = context.Parameters.Get(_ai.OperationsParameters.WatchChokepoints) != 0;
            DropStaleWatches(context, watch);
            if (watch)
            {
                Watch(context, layout);
            }
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
            if (task.Kind != AiTaskKind.Scout)
            {
                return;
            }

            if (task.Id == _probe && task.Status != AiTaskStatus.Succeeded)
            {
                _probeFailedTick = context.Tick; // a probe that failed waits ProbeRetryTicks
            }

            if (task.Id == _overseas && task.Status != AiTaskStatus.Succeeded)
            {
                _overseasFailedTick = context.Tick;
                if (task.Phase == ScoutTaskHandler.Boarding && context.Tick > task.Timer)
                {
                    BoardingFailed(context, task.TargetEntity);
                }
            }

            // An unexplored place nobody could reach is given up: from a vehicle, with what is seen from there (the place itself is on the sea).
            if (task.TargetTribe.IsNeutral)
            {
                bool rode = !task.TargetEntity.IsNone;
                if (task.Status == AiTaskStatus.Failed
                    && (task.FailReason == AiFailReason.Unreachable || ((task.Tours || rode) && task.FailReason == AiFailReason.Timeout)))
                {
                    _explored.GiveUp(context.Map, task.TargetPoint, task.Tours && rode ? FlownOver : 0);
                }

                return;
            }

            Checked(context, task.TargetTribe, task.Status == AiTaskStatus.Succeeded);
        }

        // A base counts as checked when somebody got there; a failed try waits half the re-check time.
        private void Checked(in AiContext context, TribeId tribe, bool gotThere)
        {
            if (tribe.Raw >= _checked.Length)
            {
                return;
            }

            long wait = 0;
            if (!gotThere)
            {
                wait = context.Parameters.Get(_ai.OperationsParameters.RecheckTicks) / 2;
            }

            _checked[tribe.Raw] = context.Tick - wait;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < _checked.Length; i++)
            {
                hasher.Add(_checked[i]);
            }

            hasher.Add(_probe.Value);
            hasher.Add(_probeFailedTick);
            _explored.AppendTo(ref hasher);
            AppendOverseasTo(ref hasher);
        }

        /// <summary>Coarse cells (<see cref="MapFacts"/>) the tribe has seen so far.</summary>
        public int ExploredCount => _explored.Count;

        private bool KnowsABase(in AiContext context)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId enemy = TribeId.FromRaw((byte)raw);
                if (enemy != context.Tribe && context.View.Tribes.IsStanding(enemy) && !context.View.Relations.IsAllied(context.Tribe, enemy)
                    && _ai.Knowledge.Estimate(enemy, context.Tick, metrics).HasBase)
                {
                    return true;
                }
            }

            return false;
        }

        // One idle unit near the base: a brave for scouting, a soldier first (else a brave) for a watch post.
        private bool TryIdleUnit(in AiContext context, BaseLayout layout, bool soldierFirst, out EntityId found)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            UnitQuery query = new UnitQuery { Roles = UnitRoleMask.Brave };
            if (soldierFirst)
            {
                query.Roles |= UnitRoleMask.Soldiers;
            }

            OwnUnits own = context.Units;
            found = EntityId.None;
            bool foundSoldier = false;
            for (int i = 0; i < own.Count; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                if (!own.Matches(i, in query, context.Claims) || !layout.IsWithin(metrics, unit.Position, layout.DefenceRadius))
                {
                    continue;
                }

                bool soldier = unit.Role != UnitRole.Brave;
                if (found.IsNone || (soldier && !foundSoldier))
                {
                    found = unit.Id;
                    foundSoldier = soldier;
                }
            }

            return !found.IsNone;
        }

        // A watch post on the choke of each approach (one unit each), up to MaxWatchPosts.
        private void Watch(in AiContext context, BaseLayout layout)
        {
            TribeMapFacts facts = context.TribeMap;
            MapMetrics metrics = context.View.Map.Metrics;
            for (int i = 0; i < facts.ApproachCount && Posts(context) < MaxWatchPosts; i++)
            {
                int choke = facts.ApproachAt(i).Choke;
                if (choke < 0 || choke >= context.Map.ChokeCount)
                {
                    continue;
                }

                CellCoord cell = metrics.CellOf(context.Map.ChokeAt(choke).Centre);
                if (IsWatched(context, cell) || !TryIdleUnit(context, layout, true, out EntityId guard)
                    || !context.Ai.TryCreateTask(AiTaskKind.Watch, AiPriorityClass.Opportunistic, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                {
                    continue;
                }

                context.Tasks.Get(task).TargetCell = cell;
                context.Claims.TryClaim(guard, ClaimOwner.ForTask(task));
            }
        }

        // Ends the watch posts no longer on the choke of a current approach (or all of them when watching is off).
        private void DropStaleWatches(in AiContext context, bool watch)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.Watch && (!watch || !IsApproachChoke(context, tasks.At(slot).TargetCell)))
                {
                    context.Ai.CancelTask(tasks.At(slot).Id);
                }
            }
        }

        private static bool IsApproachChoke(in AiContext context, CellCoord cell)
        {
            TribeMapFacts facts = context.TribeMap;
            MapMetrics metrics = context.View.Map.Metrics;
            for (int i = 0; i < facts.ApproachCount; i++)
            {
                int choke = facts.ApproachAt(i).Choke;
                if (choke >= 0 && choke < context.Map.ChokeCount && metrics.CellOf(context.Map.ChokeAt(choke).Centre) == cell)
                {
                    return true;
                }
            }

            return false;
        }

        private static int Posts(in AiContext context)
        {
            AiTaskStore tasks = context.Tasks;
            int count = 0;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.Watch)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool IsWatched(in AiContext context, CellCoord cell)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.Watch && tasks.At(slot).TargetCell.Equals(cell))
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class ScoutingFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new ScoutingModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_checked);
            writer.Add(_targets.Length);
            for (int i = 0; i < _targets.Length; i++)
            {
                writer.Add(_targets[i]);
            }

            writer.AddArray(_band);
            writer.Add(_probe);
            writer.Add(_probeFailedTick);
            _explored.WriteState(writer);
            writer.Add(_overseas);
            writer.Add(_overseasFailedTick);
            writer.Add(OverseasScouts);
            writer.Add(ScoutBridges);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ReadArray(_checked.AsSpan());
            reader.ExpectCount(_targets.Length);
            for (int i = 0; i < _targets.Length; i++)
            {
                _targets[i] = reader.ReadWorldCoord();
            }

            reader.ReadArray(_band.AsSpan());
            _probe = reader.ReadAiTaskId();
            _probeFailedTick = reader.ReadLong();
            _explored.ReadState(reader);
            _overseas = reader.ReadAiTaskId();
            _overseasFailedTick = reader.ReadLong();
            OverseasScouts = reader.ReadInt();
            ScoutBridges = reader.ReadInt();
        }
    }
}
