using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Squads;
using Populous.AI.Tactics;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.AI.Trace;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.AI.Operations
{
    /// <summary>Military manager: who goes in a wave (force, collect, enemy defence).</summary>
    public sealed partial class MilitaryModule
    {
        // Free soldiers at home, then braves, into _picked; returns how many. The finale takes everyone free (braves down to 0).
        private int PickForce(in AiContext context, BaseLayout layout, bool finale)
        {
            AiMilitaryParameters ids = _ai.MilitaryParameters;
            int cap = _picked.Length;
            if (!finale)
            {
                cap = WaveCap(context);
            }

            bool shaped = !finale && _shaped;
            if (shaped && _shape.MaxCount > 0)
            {
                cap = System.Math.Min(cap, _shape.MaxCount);
            }

            int prefer = -1;
            if (shaped)
            {
                prefer = _shape.PreferRole;
            }

            int skip = -1;
            if (shaped)
            {
                skip = _shape.SkipRole;
            }

            int soldiers = Collect(context, layout, cap, 0, false, finale, prefer, skip);
            int room = cap - soldiers;
            int braves = room;
            int share = context.Parameters.Get(ids.BraveShare);
            if (shaped && _shape.BraveShare >= 0)
            {
                share = _shape.BraveShare;
            }
            if (share < 0)
            {
                share = 100;
                if (soldiers > 0)
                {
                    share = System.Math.Min(100, DoctrineBraveShare * context.Parameters.Get(ids.BraveUse) / 100);
                }
            }

            if (!finale && share < 100)
            {
                braves = System.Math.Min(braves, soldiers * share / (100 - share));
            }

            if (shaped && _shape.FillBraves)
            {
                braves = System.Math.Max(braves, System.Math.Min(room, context.Parameters.Get(ids.BandSizeMin) - soldiers));
            }

            int keep = context.Parameters.Get(_ai.OperationsParameters.MinBraves);
            if (finale)
            {
                keep = 0;
            }

            braves = System.Math.Min(braves, SpareBraves(context, keep));
            return soldiers + Collect(context, layout, braves, soldiers, true, finale || (shaped && _shape.WorkingBraves));
        }

        // bandSizeMax grown by waveGrowth a wave, at most maxWaveSize.
        private int WaveCap(in AiContext context)
        {
            AiMilitaryParameters ids = _ai.MilitaryParameters;
            int cap = context.Parameters.Get(ids.BandSizeMax);
            int growth = context.Parameters.Get(ids.WaveGrowth);
            int maxWave = System.Math.Min(context.Parameters.Get(ids.MaxWaveSize), _picked.Length);
            for (int w = 0; w < _waves && cap < maxWave; w++)
            {
                cap = (int)System.Math.Min(maxWave, (long)cap * (100 + growth) / 100);
            }

            cap = System.Math.Min(cap, maxWave);
            if (_ai.StrategyState.Active && _ai.StrategyState.Raiding)
            {
                cap = System.Math.Min(cap, System.Math.Max(context.Parameters.Get(ids.BandSizeMin), cap / 2)); // Harass: raids
            }

            return cap;
        }

        // maxWaveRatio: drops picked units (last first) while the wave is stronger than that share of the enemy's known army,
        // never below bandSizeMin.
        private int TrimToRatio(in AiContext context, TribeId enemy, int count)
        {
            int ratio = context.Parameters.Get(_ai.MilitaryParameters.MaxWaveRatio);
            if (ratio < 0)
            {
                return count;
            }

            var army = default(GroupPower);
            var known = new KnownEnemyCursor(_ai.Knowledge, context.View, enemy, EntityKind.Unit);
            while (known.MoveNext())
            {
                if (context.View.Definitions.Unit(DefinitionIndex.FromInt(known.Current.Definition)).Role != UnitRole.Brave)
                {
                    army.Add(in _ai.Valuation.Power(known.Current.Definition));
                }
            }

            if (army.Strength == 0)
            {
                return count; // no army known: nothing to measure the wave against
            }

            int floor = System.Math.Max(1, context.Parameters.Get(_ai.MilitaryParameters.BandSizeMin));
            while (count > floor && SquadRunner.StrengthOf(context, _picked, count) * 100 > army.Strength * ratio)
            {
                count--;
            }

            return count;
        }

        // Up to `wanted` free own units at home (soldiers or braves) appended to _picked after `already`; returns how many.
        // Only idle ones carrying no wood, unless `busyToo` (the finale takes people from their work). Soldiers of role
        // `prefer` (a tactic's WaveSpec.PreferRole, -1 = none) are taken first; role `skip` (WaveSpec.SkipRole) never.
        private int Collect(in AiContext context, BaseLayout layout, int wanted, int already, bool braves, bool busyToo, int prefer = -1, int skip = -1)
        {
            int count = 0;
            if (!braves && prefer >= 0)
            {
                count = CollectPass(context, layout, wanted, already, braves, busyToo, prefer, true, skip);
            }

            count += CollectPass(context, layout, wanted - count, already + count, braves, busyToo, prefer, false, skip);
            if (count < wanted && !braves)
            {
                // short of free soldiers: the guards and patrols join (Defence mans the posts again)
                count += CollectPass(context, layout, wanted - count, already + count, braves, busyToo, -1, false, skip, postsOnly: true);
            }

            return count;
        }

        // A free soldier's order that no task follows any more: work it cannot do (a brave's build or wood order it was trained
        // with), or a standing guard, patrol, preach or walk home.
        private static bool IsLeftover(IWorldView view, int slot)
        {
            OrderHandle current = view.OrderQueues.Current(slot);
            if (!view.Orders.IsLive(current))
            {
                return true;
            }

            switch (view.Orders.Get(current).Kind)
            {
                case OrderKind.GatherWood:
                case OrderKind.DropWood:
                case OrderKind.Build:
                case OrderKind.Dismantle:
                case OrderKind.Guard:
                case OrderKind.Patrol:
                case OrderKind.Preach:
                case OrderKind.EnterBuilding:
                    return true;
                default:
                    return false;
            }
        }

        // One pass of Collect: only role `prefer` when `onlyPrefer`, else every fitting role but `prefer` and `skip`.
        private int CollectPass(in AiContext context, BaseLayout layout, int wanted, int already, bool braves, bool busyToo, int prefer, bool onlyPrefer,
            int skip, bool postsOnly = false)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            int reach = layout.DefenceRadius + context.Parameters.Get(_ai.OperationsParameters.PursueCells);
            OwnUnits own = context.Units;
            int count = 0;
            if (postsOnly)
            {
                Array.Clear(_postTaken, 0, _postTaken.Length);
            }

            for (int i = 0; i < own.Count && count < wanted; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                UnitRole role = unit.Role;
                bool fits = UnitRoles.Has(UnitRoleMask.Fighters, role);
                if (braves)
                {
                    fits = role == UnitRole.Brave;
                }
                else if ((prefer >= 0 && ((int)role == prefer) != onlyPrefer) || (int)role == skip)
                {
                    fits = false;
                }

                // Soldiers resting in a hut (housedSoldiers) count: an order brings them out first.
                // The last sweep (postsOnly) takes only guards and patrols (YieldsToWave): Tactic outranks Maintenance.
                int post = -1;
                bool onPost = postsOnly && YieldsToWave(context, unit.Id, out post);
                if (!fits || !unit.IsOutOrResting || unit.Panicking || postsOnly != onPost || unit.HutKeeper
                    || (!onPost && !context.Claims.IsFree(unit.Id))
                    || (!busyToo && !onPost && ((unit.HasOrders && (braves || !IsLeftover(view, unit.Slot))) || unit.CarriedWood > 0))
                    || !layout.IsWithin(metrics, unit.Position, reach))
                {
                    continue;
                }

                if (post >= 0)
                {
                    _postTaken[post]++;
                }

                _picked[already + count++] = unit.Id;
            }

            return count;
        }

        /// <summary>A wave takes units only from guard and patrol posts below this relevance.</summary>
        public const int WaveTakesBelowRelevance = 50;

        // On a guard or patrol post below WaveTakesBelowRelevance that keeps half of what it wants after this sweep's takes
        // (`post` = its plan index), or held by a live Guard or Patrol task below Tactic (on its way to a post, a script's guard).
        private bool YieldsToWave(in AiContext context, EntityId unit, out int post)
        {
            post = -1;
            ClaimOwner owner = context.Claims.OwnerOf(unit);
            if (owner.IsPost)
            {
                int index = context.Ai.Defence.IndexOf(owner.Post);
                if (index < 0)
                {
                    return false;
                }

                ref readonly DefencePost on = ref context.Ai.Defence.At(index);
                if (on.Kind == DefencePostKind.Tower || on.Relevance >= WaveTakesBelowRelevance
                    || on.Held - _postTaken[index] - 1 < on.Wanted / 2)
                {
                    return false;
                }

                post = index;
                return true;
            }

            AiTaskId task = owner.Task;
            if (task.IsNone || !context.Tasks.IsLive(task))
            {
                return false;
            }

            ref readonly AiTask held = ref context.Tasks.Get(task);
            return (held.Kind == AiTaskKind.Guard || held.Kind == AiTaskKind.Patrol) && held.Class >= AiPriorityClass.Maintenance;
        }

        // Braves above `keep`, hut keepers left out (Collect never takes them).
        private static int SpareBraves(in AiContext context, int keep) => System.Math.Max(0, context.Units.Braves - context.Units.HutKeepers - keep);

        // Strength of the enemy units known within engageRadius + DefenceMarginCells of the target, plus one firewarrior for
        // every known guard tower there.
        private long EnemyDefence(in AiContext context, TribeId enemy, WorldCoord target) =>
            EnemyForce.Near(context, enemy, target, context.Parameters.Get(_ai.MilitaryParameters.EngageRadius) + DefenceMarginCells);
    }
}
