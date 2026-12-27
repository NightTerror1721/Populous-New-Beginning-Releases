using Populous.AI.Knowledge;
using Populous.AI.Operations;
using Populous.AI.Parameters;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;

namespace Populous.AI.Squads
{
    /// <summary>
    /// An engaged squad's orders (plan F15.8b, design module <c>squads</c>, MicroRules): the plain rule sends the idle members
    /// an area attack of <c>engageRadius</c> round the target. With chance <c>microQuality</c> a turn the better rules apply
    /// too: up to <c>focusFire</c> warriors (nearest first) go for the most valuable enemy in reach (the shaman, else a preacher, else the
    /// nearest firewarrior), sent on a new focus and again every <see cref="RefocusTicks"/> (firewarriors shoot
    /// groups and preachers preach, so only warriors focus); and once no enemy person stands in reach, idle braves hit the nearest
    /// known enemy building (buildingHit). Scratch buffers only.
    /// </summary>
    public sealed class SquadMicro
    {
        /// <summary>The same focus is sent again after this long, so new warriors take over from fallen ones (2 s).</summary>
        public const int RefocusTicks = 96;

        private readonly EntityId[] _list = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _picked = new EntityId[16];
        private readonly KnownEntity[] _detached = new KnownEntity[MaxDetachments];

        /// <summary>Most detachments an engaged squad splits into (detachSize).</summary>
        public const int MaxDetachments = 3;

        /// <summary>Orders the <paramref name="listed"/> idle members (<paramref name="idle"/>) of the <paramref name="count"/> in <paramref name="members"/>.</summary>
        public void Engage(ref Squad squad, in AiTask task, in AiContext context, EntityId[] idle, int listed, EntityId[] members, int count)
        {
            AiMilitaryParameters ids = context.Ai.MilitaryParameters;
            int radius = context.Parameters.Get(ids.EngageRadius);
            bool micro = context.Rng.Chance(context.Parameters.Get(ids.MicroQuality));
            int plain = listed;
            int size = context.Parameters.Get(ids.DetachSize);
            bool detach = size > 0 && count >= 2 * size;
            bool clear = false;
            if (detach || (micro && listed > 0))
            {
                clear = FieldClear(context, squad, radius); // once a turn
            }

            if (detach && clear && Detach(ref squad, task, context, idle, listed, members, count, count / size, radius * 2))
            {
                plain = 0; // every idle member went to its detachment's building
            }
            else if (micro && listed > 0 && clear && NearestBuilding(context, squad, radius * 2, out KnownEntity building))
            {
                int braves = 0;
                plain = 0;
                for (int i = 0; i < listed; i++)
                {
                    if (RoleOf(context.View, idle[i]) == UnitRole.Brave)
                    {
                        _list[braves++] = idle[i];
                    }
                    else
                    {
                        idle[plain++] = idle[i];
                    }
                }

                if (braves > 0)
                {
                    context.Orders.Send(AttackCommand.ForUnits(building.Id, building.Position, 1, _list, braves), task.Id);
                }
            }

            if (plain > 0)
            {
                // A target sitting down to an own or allied preacher is being won: the area then, whose searches leave listeners be.
                EntityId target = TaskUnits.IsBeingWon(context, squad.TargetEntity) ? EntityId.None : squad.TargetEntity;
                context.Orders.Send(AttackCommand.ForUnits(target, squad.Target, radius, idle, plain), task.Id);
            }

            if (micro)
            {
                Focus(ref squad, task, context, members, count, radius);
            }
        }

        // Detachments: the area round the target is clear of enemy people, so the members split over up to `wanted` (≤
        // MaxDetachments) known standing enemy buildings within `radiusCells` of the target, nearest first: member i of the
        // squad goes to building i % k. At the split all members get their building (busy ones too: they were all on the one
        // target), afterwards only the idle ones (a fallen building's detachment moves on). False = fewer than two buildings
        // there (one group, the plain rule).
        private bool Detach(ref Squad squad, in AiTask task, in AiContext context, EntityId[] idle, int listed, EntityId[] members, int count,
            int wanted, int radiusCells)
        {
            int k = NearestBuildings(context, squad, radiusCells, System.Math.Min(wanted, MaxDetachments));
            if (k < 2)
            {
                return false;
            }

            bool all = squad.DetachTick == 0;
            if (all)
            {
                squad.DetachTick = context.Tick;
            }

            for (int j = 0; j < k; j++)
            {
                int n = 0;
                for (int i = 0; i < count; i++)
                {
                    if (i % k == j && (all || IsListed(members[i], idle, listed)))
                    {
                        _list[n++] = members[i];
                    }
                }

                if (n > 0)
                {
                    context.Orders.Send(AttackCommand.ForUnits(_detached[j].Id, _detached[j].Position, 1, _list, n), task.Id);
                }
            }

            return true;
        }

        private static bool IsListed(EntityId id, EntityId[] list, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (list[i] == id)
                {
                    return true;
                }
            }

            return false;
        }

        // The `most` known standing enemy buildings nearest the squad's target within `radiusCells` into _detached; their count.
        private int NearestBuildings(in AiContext context, in Squad squad, int radiusCells, int most)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int reach = radiusCells * MapMetrics.UnitsPerCell;
            int found = 0;
            var known = new KnownEnemyCursor(context.Knowledge, context.View, squad.Enemy, EntityKind.Building);
            while (known.MoveNext())
            {
                KnownEntity building = known.Current;
                int distance = metrics.DistanceUnits(building.Position, squad.Target);
                if (distance > reach || !context.View.Entities.Buildings.TryRead(building.Id, out _))
                {
                    continue;
                }

                int at = found;
                while (at > 0 && metrics.DistanceUnits(_detached[at - 1].Position, squad.Target) > distance)
                {
                    at--;
                }

                if (at >= most)
                {
                    continue;
                }

                for (int move = System.Math.Min(found, most - 1); move > at; move--)
                {
                    _detached[move] = _detached[move - 1];
                }

                _detached[at] = building;
                found = System.Math.Min(found + 1, most);
            }

            return found;
        }

        private void Focus(ref Squad squad, in AiTask task, in AiContext context, EntityId[] members, int count, int radius)
        {
            if (!Valuable(context, squad, radius, out KnownEntity target)
                || (target.Id == squad.Focus && context.Tick - squad.FocusTick < context.Clock.Ticks(RefocusTicks)))
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            int wanted = System.Math.Min(_picked.Length, context.Parameters.Get(context.Ai.MilitaryParameters.FocusFire));
            int picked = 0;
            while (picked < wanted)
            {
                int best = -1;
                int bestDistance = int.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    if (RoleOf(context.View, members[i]) != UnitRole.Warrior || IsPicked(members[i], picked)
                        || !Operations.TaskUnits.TryPosition(context.View, members[i], out WorldCoord at))
                    {
                        continue;
                    }

                    int distance = metrics.DistanceUnits(at, target.Position);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = i;
                    }
                }

                if (best < 0)
                {
                    break;
                }

                _picked[picked++] = members[best];
            }

            if (picked > 0)
            {
                context.Orders.Send(AttackCommand.ForUnits(target.Id, target.Position, 1, _picked, picked), task.Id);
                squad.Focus = target.Id;
                squad.FocusTick = context.Tick;
            }
        }

        private bool IsPicked(EntityId id, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_picked[i] == id)
                {
                    return true;
                }
            }

            return false;
        }

        // The enemy shaman in reach of the target, else the nearest preacher (he converts the wave's members, the losses that
        // turned waves back unhurt), else the nearest firewarrior there.
        private static bool Valuable(in AiContext context, in Squad squad, int radiusCells, out KnownEntity target)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int reach = radiusCells * MapMetrics.UnitsPerCell;
            target = default;
            int bestRank = 0;
            int bestDistance = int.MaxValue;
            var known = new KnownEnemyCursor(context.Knowledge, context.View, squad.Enemy, EntityKind.Unit);
            while (known.MoveNext())
            {
                KnownEntity unit = known.Current;
                int distance = metrics.DistanceUnits(unit.Position, squad.Target);
                if (distance > reach || TaskUnits.IsBeingWon(context, unit.Id))
                {
                    continue;
                }

                int rank = Rank(context, unit.Definition);
                if (rank == 0 || rank < bestRank || (rank == bestRank && distance >= bestDistance))
                {
                    continue;
                }

                target = unit;
                bestRank = rank;
                bestDistance = distance;
            }

            return bestRank > 0;
        }

        // Focus rank: shaman 3, preacher 2, firewarrior 1, else 0.
        private static int Rank(in AiContext context, int definition)
        {
            if (context.Content.IsShaman(definition))
            {
                return 3;
            }

            UnitRole role = context.View.Definitions.Unit(DefinitionIndex.FromInt(definition)).Role;
            if (role == UnitRole.Preacher)
            {
                return 2;
            }

            return role == UnitRole.Firewarrior ? 1 : 0;
        }

        private static bool FieldClear(in AiContext context, in Squad squad, int radiusCells)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            var known = new KnownEnemyCursor(context.Knowledge, context.View, squad.Enemy, EntityKind.Unit);
            while (known.MoveNext())
            {
                if (metrics.IsWithinUnits(known.Current.Position, squad.Target, radiusCells * MapMetrics.UnitsPerCell))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool NearestBuilding(in AiContext context, in Squad squad, int radiusCells, out KnownEntity building)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            building = default;
            int bestDistance = radiusCells * MapMetrics.UnitsPerCell + 1;
            bool found = false;
            var known = new KnownEnemyCursor(context.Knowledge, context.View, squad.Enemy, EntityKind.Building);
            while (known.MoveNext())
            {
                int distance = metrics.DistanceUnits(known.Current.Position, squad.Target);
                if (distance < bestDistance && context.View.Entities.Buildings.TryRead(known.Current.Id, out _))
                {
                    bestDistance = distance;
                    building = known.Current;
                    found = true;
                }
            }

            return found;
        }

        internal static UnitRole RoleOf(IWorldView view, EntityId unit)
        {
            if (!view.Entities.Units.TryRead(unit, out int slot))
            {
                return UnitRole.Creature;
            }

            return view.Definitions.Unit(view.Entities.Units.Read(slot).Definition).Role;
        }
    }
}
