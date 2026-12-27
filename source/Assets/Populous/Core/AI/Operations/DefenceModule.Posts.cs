using System;
using Populous.AI.Claims;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The defence plan (plan F15.7b): the AI's own posts follow the map and the base (a guard on the choke or entry of each
    /// walking approach, settlement guards at the centre, patrols between the approach posts, a garrison in every own tower,
    /// tower sites at the first approaches for Construction); every post, whoever made it, is staffed by relevance while the
    /// soldiers tied to posts stay within <c>postShareMax</c>; an emptied post waits <c>remakeDelay</c> x (100 - relevance) / 100.
    /// </summary>
    public sealed partial class DefenceModule
    {
        private const int ApproachRelevance = 70;
        private const int TowerRelevance = 60;
        private const int SettlementRelevance = 40;
        private const int PatrolRelevance = 30;
        private const int TowerSiteReachCells = 4;

        /// <summary>The relevance a level or script post of <paramref name="kind"/> gets when it names none: as the AI's own.</summary>
        public static int DefaultRelevance(DefencePostKind kind) =>
            kind == DefencePostKind.Tower ? TowerRelevance : kind == DefencePostKind.Patrol ? PatrolRelevance : ApproachRelevance;
        private const int MovedCentreCells = 4;

        private readonly CellCoord[] _approachCells = new CellCoord[DefencePlan.Capacity];
        private readonly EntityId[] _members = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _idle = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _housed = new EntityId[OrderLimits.MaxListedUnits];
        private int _seenMapVersion;
        private int _plannedTowers = -1;

        // Rebuilds the AI's own unlocked posts when the approach cells or the base centre change (the map facts are
        // republished often, e.g. for resources only, so their version alone is not a reason); tower garrisons every Think.
        private void KeepPlan(in AiContext context, BaseLayout layout)
        {
            DefencePlan plan = _ai.Defence;
            TribeMapFacts facts = context.TribeMap;
            MapMetrics metrics = context.View.Map.Metrics;
            bool moved = !metrics.IsWithinUnits(plan.Centre, layout.Centre, MovedCentreCells * MapMetrics.UnitsPerCell);
            int towers = WantedTowers(context);
            bool towersChanged = towers != _plannedTowers;
            if (facts.MapVersion != 0 && (facts.MapVersion != _seenMapVersion || moved || towersChanged || plan.Signature == 0))
            {
                _seenMapVersion = facts.MapVersion;
                int count = ApproachCells(context, layout, facts);
                int signature = Signature(count);
                if (moved || towersChanged || signature != plan.Signature)
                {
                    _plannedTowers = towers;
                    plan.Signature = signature;
                    plan.Centre = layout.Centre;
                    Rebuild(context, layout, plan, count);
                }
            }

            Garrisons(context, plan);
        }

        // The guard cell of every Foot approach within reach (its choke when that is in reach, else its entry), into _approachCells.
        private int ApproachCells(in AiContext context, BaseLayout layout, TribeMapFacts facts)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int reach = layout.DefenceRadius + context.Parameters.Get(_ai.OperationsParameters.PursueCells);
            int count = 0;
            for (int i = 0; i < facts.ApproachCount && count < _approachCells.Length; i++)
            {
                ref readonly Approach approach = ref facts.ApproachAt(i);
                if (approach.Domain != MoveDomain.Foot)
                {
                    continue;
                }

                CellCoord cell = metrics.CellOf(approach.Entry);
                if (approach.Choke >= 0 && approach.Choke < context.Map.ChokeCount
                    && layout.IsWithin(metrics, context.Map.ChokeAt(approach.Choke).Centre, reach))
                {
                    cell = metrics.CellOf(context.Map.ChokeAt(approach.Choke).Centre);
                }

                if (layout.IsWithin(metrics, metrics.CellCenter(cell), reach))
                {
                    _approachCells[count++] = cell;
                }
            }

            return count;
        }

        // towerSites, times the strategist's directive while it is active (F15.11a-3: Defend 150 %, Turtle 200 %).
        private int WantedTowers(in AiContext context)
        {
            int towers = context.Parameters.Get(_ai.OperationsParameters.TowerSites);
            if (_ai.StrategyState.Active)
            {
                towers = towers * _ai.StrategyState.TowerSitesPercent / 100;
            }

            return towers;
        }

        private int Signature(int count)
        {
            int signature = 17;
            for (int i = 0; i < count; i++)
            {
                signature = unchecked(signature * 31 + _approachCells[i].X);
                signature = unchecked(signature * 31 + _approachCells[i].Z);
            }

            if (signature == 0)
            {
                signature = 1;
            }

            return signature;
        }

        private void Rebuild(in AiContext context, BaseLayout layout, DefencePlan plan, int approaches)
        {
            for (int i = plan.Count - 1; i >= 0; i--)
            {
                ref DefencePost post = ref plan.At(i);
                if (post.Origin == DefencePostOrigin.Ai && !post.Locked && post.Kind != DefencePostKind.Tower)
                {
                    DropPost(context, plan, i);
                }
            }

            AiOperationsParameters ids = _ai.OperationsParameters;
            MapMetrics metrics = context.View.Map.Metrics;
            int guards = context.Parameters.Get(ids.GuardsPerPoint);
            int towers = _plannedTowers;
            plan.ClearTowerSites();
            for (int i = 0; i < approaches; i++)
            {
                CellCoord cell = _approachCells[i];
                if (SnapToLand(context, cell, out CellCoord guardAt) && !HasGuardAt(plan, guardAt))
                {
                    // Not when there is no walkable land near it or another approach's guard already stands there; its
                    // tower site is still offered.
                    plan.Add(Mixed(context, NewPost(DefencePostKind.Guard, guardAt, guardAt, guards, ApproachRelevance - i * 5)));
                }

                if (towers > 0 && layout.IsWithin(metrics, metrics.CellCenter(cell), layout.DefenceRadius + TowerSiteReachCells)
                    && plan.AddTowerSite(HighSite(context, layout, cell)))
                {
                    towers--;
                }
            }

            CellCoord centre = metrics.CellOf(layout.Centre);
            bool centreOnLand = SnapToLand(context, centre, out centre);
            int settlement = context.Parameters.Get(ids.SettlementGuards);
            if (settlement > 0 && centreOnLand)
            {
                plan.Add(Mixed(context, NewPost(DefencePostKind.Guard, centre, centre, settlement, SettlementRelevance)));
            }

            int patrols = 0;
            for (int p = 0; p < context.Parameters.Get(ids.Patrols) && approaches > 0; p++)
            {
                CellCoord from = _approachCells[p % approaches];
                CellCoord to = centre;
                if (approaches > 1)
                {
                    to = _approachCells[(p + 1) % approaches];
                }

                if (!SnapToLand(context, from, out from) || !SnapToLand(context, to, out to)
                    || metrics.DistanceUnits(metrics.CellCenter(from), metrics.CellCenter(to)) < MinPatrolCells * MapMetrics.UnitsPerCell)
                {
                    continue; // an end in the sea (orders clicked into the sea for ever) or no walk at all
                }

                plan.Add(Mixed(context, NewPost(DefencePostKind.Patrol, from, to, 2, PatrolRelevance)));
                patrols++;
            }

            if (patrols == 0 && context.Parameters.Get(ids.Patrols) > 0 && TryInnerPatrol(context, layout, out CellCoord a, out CellCoord b))
            {
                plan.Add(Mixed(context, NewPost(DefencePostKind.Patrol, a, b, 2, PatrolRelevance))); // no approach patrol: a walk across the base
            }
        }

        /// <summary>Shortest walk, in cells, between a patrol's ends.</summary>
        public const int MinPatrolCells = 4;

        /// <summary>How far, in cells, a post's cell may move to reach walkable land.</summary>
        public const int SnapCells = 6;

        // Two opposite points half the build radius from the centre, on walkable land (east-west, north-south, then the
        // diagonals), at least MinPatrolCells apart.
        private static bool TryInnerPatrol(in AiContext context, BaseLayout layout, out CellCoord from, out CellCoord to)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int reach = System.Math.Max(MinPatrolCells, layout.BuildRadius / 2) * MapMetrics.UnitsPerCell;
            for (int axis = 0; axis < 4; axis++)
            {
                int dx = reach;
                int dz = 0;
                if (axis == 1)
                {
                    dx = 0;
                    dz = reach;
                }
                else if (axis == 2)
                {
                    dx = reach * 7 / 10;
                    dz = dx;
                }
                else if (axis == 3)
                {
                    dx = reach * 7 / 10;
                    dz = -dx;
                }

                WorldOffset step = WorldOffset.FromUnits(dx, dz);
                if (SnapToLand(context, metrics.CellOf(metrics.Wrap(layout.Centre + step)), out from)
                    && SnapToLand(context, metrics.CellOf(metrics.Wrap(layout.Centre - step)), out to)
                    && metrics.DistanceUnits(metrics.CellCenter(from), metrics.CellCenter(to)) >= MinPatrolCells * MapMetrics.UnitsPerCell)
                {
                    return true;
                }
            }

            from = default;
            to = default;
            return false;
        }

        // `cell` on walkable land within SnapCells; false when there is none (a post there would send its units into the
        // sea or up a cliff again and again).
        private static bool SnapToLand(in AiContext context, CellCoord cell, out CellCoord snapped) =>
            WalkableLand.TrySnap(context.View, cell, SnapCells, out snapped);

        private static bool HasGuardAt(DefencePlan plan, CellCoord cell)
        {
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan.At(i).Kind == DefencePostKind.Guard && plan.At(i).Cell == cell)
                {
                    return true;
                }
            }

            return false;
        }

        private static DefencePost NewPost(DefencePostKind kind, CellCoord cell, CellCoord to, int wanted, int relevance) => new DefencePost
        {
            Kind = kind,
            Cell = cell,
            To = to,
            Wanted = (byte)System.Math.Max(1, System.Math.Min(wanted, 16)),
            Relevance = (byte)System.Math.Max(0, System.Math.Min(relevance, 100)),
            Mode = DefencePostMode.Auto,
            Origin = DefencePostOrigin.Ai,
        };

        // postFireShare of a guard or patrol post's units wanted as firewarriors (rounded).
        private DefencePost Mixed(in AiContext context, DefencePost post)
        {
            int share = context.Parameters.Get(_ai.OperationsParameters.PostFireShare);
            post.Fire = (byte)System.Math.Min(post.Wanted, ((post.Wanted * share) + 50) / 100);
            return post;
        }

        // A Tower post for every own finished tower without one; tower posts whose tower is gone (any origin) are dropped.
        private void Garrisons(in AiContext context, DefencePlan plan)
        {
            IWorldView view = context.View;
            for (int i = plan.Count - 1; i >= 0; i--)
            {
                ref DefencePost post = ref plan.At(i);
                if (post.Kind == DefencePostKind.Tower && !IsOwnTower(context, post.Tower))
                {
                    DropPost(context, plan, i);
                }
            }

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                EntityId id = buildings.IdAt(slot);
                if (!buildings.IsAliveSlot(slot) || !IsOwnTower(context, id) || HasTowerPost(plan, id))
                {
                    continue;
                }

                CellCoord at = view.Map.Metrics.CellOf(buildings.Read(slot).Transform.Position);
                DefencePost post = NewPost(DefencePostKind.Tower, at, default, 1, TowerRelevanceAt(context, plan, at));
                post.Tower = id;
                plan.Add(in post);
            }
        }

        /// <summary>Cells round an approach's guard cell searched for its high tower site.</summary>
        public const int HighSiteCells = 6;

        // The highest walkable cell outside reincarnation site areas within HighSiteCells of the approach cell and the tower
        // reach of the base (nearer on a tie); the approach cell when none is. An own tower already standing that near keeps
        // the site on it, so a rebuilt plan never asks for a second tower at the same approach.
        private static CellCoord HighSite(in AiContext context, BaseLayout layout, CellCoord approach)
        {
            if (BaseModule.TryOwnTower(context, approach, HighSiteCells, 0, out CellCoord held))
            {
                return held;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            CellCoord site = approach;
            long best = long.MinValue;
            for (int dz = -HighSiteCells; dz <= HighSiteCells; dz++)
            {
                for (int dx = -HighSiteCells; dx <= HighSiteCells; dx++)
                {
                    int d2 = (dx * dx) + (dz * dz);
                    CellCoord cell = metrics.WrapCell(approach.X + dx, approach.Z + dz);
                    if (d2 > HighSiteCells * HighSiteCells || !WalkableLand.IsWalkable(context.View, cell) || !context.View.Footprints[cell].SiteOwner.IsNeutral
                        || !layout.IsWithin(metrics, metrics.CellCenter(cell), layout.DefenceRadius + TowerSiteReachCells))
                    {
                        continue;
                    }

                    long score = ((long)context.View.Map.Heights[cell.X, cell.Z] * 4) - d2;
                    if (score > best)
                    {
                        best = score;
                        site = cell;
                    }
                }
            }

            return site;
        }

        // A tower's garrison relevance: +10 near an approach tower site, +5 per height band above the base centre (at most
        // +10), so fire warriors man the towers that reach farthest first.
        private int TowerRelevanceAt(in AiContext context, DefencePlan plan, CellCoord at)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int relevance = TowerRelevance;
            for (int i = 0; i < plan.TowerSiteCount; i++)
            {
                if (metrics.IsWithinUnits(metrics.CellCenter(plan.TowerSite(i)), metrics.CellCenter(at), (ConstructionModule.TowerCoverCells + 2) * MapMetrics.UnitsPerCell))
                {
                    relevance += 10;
                    break;
                }
            }

            int above = BaseModule.HeightBand(context, at) - BaseModule.HeightBand(context, metrics.CellOf(plan.Centre));
            return relevance + System.Math.Max(0, System.Math.Min(10, above * 5));
        }

        // An own finished garrison building that is neither a hut nor a training building.
        internal static bool IsOwnTower(in AiContext context, EntityId building)
        {
            IWorldView view = context.View;
            if (!view.Entities.Buildings.TryRead(building, out int slot))
            {
                return false;
            }

            ref readonly BuildingData data = ref view.Entities.Buildings.Read(slot);
            Simulation.Definitions.BuildingStats stats = view.Definitions.Building(data.Definition);
            return data.Owner == context.Tribe && data.Phase == BuildingPhase.Active && stats.Has(BuildingRoles.Garrison)
                && !stats.Has(BuildingRoles.Housing) && !stats.Has(BuildingRoles.Training);
        }

        private static bool HasTowerPost(DefencePlan plan, EntityId tower)
        {
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan.At(i).Kind == DefencePostKind.Tower && plan.At(i).Tower == tower)
                {
                    return true;
                }
            }

            return false;
        }

        // Removes post `index`: the task bringing units to it ends and its units are free again.
        private static void DropPost(in AiContext context, DefencePlan plan, int index)
        {
            ref DefencePost post = ref plan.At(index);
            if (!post.Task.IsNone)
            {
                context.Ai.CancelTask(post.Task);
            }

            context.Claims.ReleaseAll(ClaimOwner.ForPost(post.Id));
            plan.RemoveAt(index);
        }

        // Every Think, each post with units: guards and patrols out of a hut first, then the guard order again to the idle
        // ones (a patrol also the queued other end); a tower's unit back in when it is out and idle. Orders that go idle at once
        // GuardTaskHandler.MaxQuickIdle times in a row (the post cannot be reached or held), or a tower someone else filled,
        // free the units. A post whose units are gone (killed, taken by a wave) waits as an emptied one.
        private void KeepPosts(in AiContext context, BaseLayout layout)
        {
            DefencePlan plan = _ai.Defence;
            for (int i = 0; i < plan.Count; i++)
            {
                ref DefencePost post = ref plan.At(i);
                ClaimOwner owner = ClaimOwner.ForPost(post.Id);
                int count = context.Claims.Collect(owner, _members);
                bool had = post.Held > 0;
                post.Held = (byte)System.Math.Min(byte.MaxValue, count);
                if (count == 0)
                {
                    if (had && post.Task.IsNone)
                    {
                        post.QuickIdles = 0;
                        Emptied(context, ref post, AiFailReason.Lost);
                    }

                    continue;
                }

                AiFailReason failed = post.Kind == DefencePostKind.Tower ? KeepTower(context, layout, ref post) : KeepGuard(context, ref post, count);
                if (failed != AiFailReason.None)
                {
                    context.Claims.ReleaseAll(owner);
                    post.Held = 0;
                    post.QuickIdles = 0;
                    if (post.Task.IsNone)
                    {
                        Emptied(context, ref post, failed);
                    }
                }
            }
        }

        private AiFailReason KeepGuard(in AiContext context, ref DefencePost post, int count)
        {
            IWorldView view = context.View;
            int idle = 0;
            int housed = 0;
            for (int i = 0; i < count; i++)
            {
                if (TaskUnits.IsIdleOrResting(context.Ai, view, _members[i]) && !TaskUnits.IsIdle(view, _members[i]))
                {
                    _housed[housed++] = _members[i]; // resting in a hut: out first, the guard order follows when idle
                }
                else if (TaskUnits.IsIdle(view, _members[i]))
                {
                    _idle[idle++] = _members[i];
                }
            }

            if (housed > 0)
            {
                context.Orders.Send(LeaveBuildingCommand.ForUnits(_housed, housed), AiTaskId.None);
            }

            if (idle == 0)
            {
                return AiFailReason.None;
            }

            if (QuickIdle(context, ref post))
            {
                return AiFailReason.Unreachable;
            }

            context.Orders.Send(GuardCommand.ForUnits(post.Cell, _idle, idle), AiTaskId.None);
            if (post.Kind == DefencePostKind.Patrol)
            {
                context.Orders.Send(GuardCommand.ForUnits(post.To, _idle, idle, OrderFlags.Queue), AiTaskId.None);
            }

            return AiFailReason.None;
        }

        private AiFailReason KeepTower(in AiContext context, BaseLayout layout, ref DefencePost post)
        {
            IWorldView view = context.View;
            EntityId unit = _members[0];
            bool inside = view.Entities.Units.TryRead(unit, out int slot) && view.Entities.Units.Read(slot).Inside == post.Tower;
            if (inside)
            {
                if (BetterTowerUnit(context, layout, in post, view.Definitions.Unit(view.Entities.Units.Read(slot).Definition).Role))
                {
                    // Out for a better one: the post is free at once and its pick takes the best role.
                    context.Orders.Send(LeaveBuildingCommand.ForUnits(_members, 1), AiTaskId.None);
                    context.Claims.ReleaseAll(ClaimOwner.ForPost(post.Id));
                    post.Held = 0;
                    post.RemakeAt = context.Tick;
                }

                return AiFailReason.None;
            }

            if (!TaskUnits.IsIdle(view, unit))
            {
                return AiFailReason.None;
            }

            if (HutOccupancy.FreeRoom(view, post.Tower) <= 0)
            {
                return AiFailReason.TargetGone; // someone else got in (the door refuses without a rejection: never ask again)
            }

            if (QuickIdle(context, ref post))
            {
                return AiFailReason.Unreachable;
            }

            context.Orders.Send(EnterBuildingCommand.ForUnits(post.Tower, _members, 1), AiTaskId.None);
            return AiFailReason.None;
        }

        // Cells from a tower within which a free unit of a better role takes the place of the one inside.
        private const int SwapCells = 6;

        // A free unit of a better tower role (TowerRoles: firewarrior, warrior, preacher) than the one inside `role`, near the tower.
        private bool BetterTowerUnit(in AiContext context, BaseLayout layout, in DefencePost post, UnitRole role)
        {
            WorldCoord at = context.View.Map.Metrics.CellCenter(post.Cell);
            for (int r = 0; r < TowerRoles.Length && TowerRoles[r] != role; r++)
            {
                EntityId better = NearestOf(context, layout, at, TowerRoles[r], 0);
                if (!better.IsNone && context.View.Entities.Units.TryRead(better, out int slot)
                    && context.View.Map.Metrics.DistanceUnits(at, context.View.Entities.Units.Read(slot).Transform.Position)
                        <= SwapCells * MapMetrics.UnitsPerCell)
                {
                    return true; // only a unit already near the tower: a far one may never get in and the tower would stand empty
                }
            }

            return false;
        }

        // An order to a post's units now: true when they went idle within QuickIdleTicks of the last one MaxQuickIdle times in a row.
        private static bool QuickIdle(in AiContext context, ref DefencePost post)
        {
            if (context.Tick - post.LastOrderTick < context.Clock.Ticks(GuardTaskHandler.QuickIdleTicks))
            {
                post.QuickIdles++;
                if (post.QuickIdles >= GuardTaskHandler.MaxQuickIdle)
                {
                    return true;
                }
            }
            else
            {
                post.QuickIdles = 0;
            }

            post.LastOrderTick = context.Tick;
            return false;
        }

        // The post's units of `role`.
        private int HeldOf(in AiContext context, in DefencePost post, UnitRole role)
        {
            int count = context.Claims.Collect(ClaimOwner.ForPost(post.Id), _members);
            int of = 0;
            for (int i = 0; i < count; i++)
            {
                if (context.View.Entities.Units.TryRead(_members[i], out int slot)
                    && context.View.Definitions.Unit(context.View.Entities.Units.Read(slot).Definition).Role == role)
                {
                    of++;
                }
            }

            return of;
        }

        /// <inheritdoc />
        public int AddPost(in AiContext context, in DefencePost post)
        {
            DefencePlan plan = _ai.Defence;
            if (!plan.Add(in post))
            {
                return 0;
            }

            ref DefencePost added = ref plan.At(plan.Count - 1);
            added.Task = AiTaskId.None;
            added.Held = 0;
            added.Spent = false;
            added.RemakeAt = 0;
            return added.Id;
        }

        /// <inheritdoc />
        public bool RemovePost(in AiContext context, int id)
        {
            int index = _ai.Defence.IndexOf(id);
            if (index < 0)
            {
                return false;
            }

            DropPost(context, _ai.Defence, index);
            return true;
        }

        // Staffs the waiting posts. First the core ones (no guard nor patrol was ever seen): the settlement guard and the first
        // patrol get one unit each outside the budget, a warrior, firewarrior or preacher, else a brave. Then the rest, most
        // relevant first: towers take their one unit outside the budget too (a garrison does not eat the guards' share); guards
        // and patrols while the soldiers on them stay within postShareMax.
        private void StaffPosts(in AiContext context, BaseLayout layout)
        {
            DefencePlan plan = _ai.Defence;
            int settlement = CorePost(context, plan, DefencePostKind.Guard, SettlementRelevance);
            int patrol = CorePost(context, plan, DefencePostKind.Patrol, PatrolRelevance);
            StaffCore(context, layout, plan, settlement);
            StaffCore(context, layout, plan, patrol);
            int budget = Soldiers(context) * context.Parameters.Get(_ai.OperationsParameters.PostShareMax) / 100 - OnPosts(context, plan, settlement, patrol);
            for (int round = 0; round < plan.Count; round++)
            {
                int index = NextWaiting(context, plan);
                if (index < 0)
                {
                    break;
                }

                ref DefencePost post = ref plan.At(index);
                post.RemakeAt = long.MaxValue; // looked at this Think
                bool tower = post.Kind == DefencePostKind.Tower;
                bool escort = post.Origin == DefencePostOrigin.Escort; // outside the budget, like a tower
                if ((tower && Simulation.Buildings.HutOccupancy.FreeRoom(context.View, post.Tower) <= 0) || (!tower && !escort && budget <= 0))
                {
                    continue; // already manned (the shaman's station, a unit sent by a script…), or no share left
                }

                if (!tower && !EnsureFreeCells(context, ref post))
                {
                    post.RemakeAt = context.Tick + context.Parameters.Get(_ai.OperationsParameters.RemakeDelay);
                    continue;
                }

                int missing = System.Math.Max(0, post.Wanted - post.Held); // a short post is topped up
                int count = PickPost(context, layout, in post, tower ? 1 : escort ? missing : System.Math.Min(missing, budget));
                AiPriorityClass priority = AiPriorityClass.Opportunistic;
                if (post.Relevance >= 50)
                {
                    priority = AiPriorityClass.Maintenance;
                }

                AiTaskKind kind = TaskKindOf(post.Kind);
                if (count == 0 || !context.Ai.TryCreateTask(kind, priority, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                {
                    post.RemakeAt = context.Tick + 1;
                    continue;
                }

                ref AiTask created = ref context.Tasks.Get(task);
                created.TargetCell = post.Cell;
                created.TargetPoint = context.View.Map.Metrics.CellCenter(post.To);
                created.TargetEntity = post.Tower;
                post.Task = task;
                post.Spent = post.Mode == DefencePostMode.Once;
                Claim(context, task, count);
                if (!tower && !escort)
                {
                    budget -= count;
                }
            }

            for (int i = 0; i < plan.Count; i++)
            {
                if (plan.At(i).RemakeAt == long.MaxValue)
                {
                    plan.At(i).RemakeAt = context.Tick + 1;
                }
            }
        }

        // The first waiting-or-staffed AI post of the kind at the core relevance (the settlement guard, the first patrol); -1 when
        // the plan has none (settlementGuards or patrols 0, no approach for a patrol).
        private static int CorePost(in AiContext context, DefencePlan plan, DefencePostKind kind, int relevance)
        {
            for (int i = 0; i < plan.Count; i++)
            {
                ref readonly DefencePost post = ref plan.At(i);
                if (post.Kind == kind && post.Relevance == relevance && post.Origin == DefencePostOrigin.Ai && !post.Spent)
                {
                    return i;
                }
            }

            return -1;
        }

        // One unit for a core post when it is due and has no task: soldiers first (CoreRoles), else the nearest brave.
        private void StaffCore(in AiContext context, BaseLayout layout, DefencePlan plan, int index)
        {
            if (index < 0)
            {
                return;
            }

            ref DefencePost post = ref plan.At(index);
            if (!post.Task.IsNone || post.Held > 0 || post.RemakeAt > context.Tick)
            {
                return;
            }

            post.RemakeAt = long.MaxValue; // looked at this Think (the main pass skips it)
            if (!EnsureFreeCells(context, ref post))
            {
                post.RemakeAt = context.Tick + context.Parameters.Get(_ai.OperationsParameters.RemakeDelay);
                return;
            }

            WorldCoord at = context.View.Map.Metrics.CellCenter(post.Cell);
            EntityId unit = EntityId.None;
            // A brave only once the tribe has 2 x minBraves of them: a small start needs every brave building.
            int roles = CoreRoles.Length;
            if (!(context.Ai.Ports.Economy is IEconomyFacts economy)
                || economy.BravesTotal < 2 * context.Parameters.Get(_ai.OperationsParameters.MinBraves))
            {
                roles--;
            }

            for (int r = 0; r < roles && unit.IsNone; r++)
            {
                unit = NearestOf(context, layout, at, CoreRoles[r], 0);
            }

            if (unit.IsNone || !context.Ai.TryCreateTask(TaskKindOf(post.Kind), AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return;
            }

            _picked[0] = unit;
            ref AiTask created = ref context.Tasks.Get(task);
            created.TargetCell = post.Cell;
            created.TargetPoint = context.View.Map.Metrics.CellCenter(post.To);
            created.TargetEntity = post.Tower;
            post.Task = task;
            post.Spent = post.Mode == DefencePostMode.Once;
            Claim(context, task, 1);
        }

        /// <summary>Cells searched round (a square of this half-side) a guard or patrol cell that is no longer free for a post.</summary>
        private const int PostMoveCells = 3;

        // Guard and patrol cells must be free for a post (GuardHandler refuses the order otherwise: a building, a plan or a
        // rock went on it). The AI's own unlocked posts move to the nearest free cell within PostMoveCells; false when a cell
        // stays blocked (a locked or level/script post, or nothing free near), so the post waits remakeDelay.
        private static bool EnsureFreeCells(in AiContext context, ref DefencePost post)
        {
            bool movable = post.Origin == DefencePostOrigin.Ai && !post.Locked;
            CellCoord cell = post.Cell;
            CellCoord to = post.To;
            if (!FreeCell(context, ref cell, movable) || (post.Kind == DefencePostKind.Patrol && !FreeCell(context, ref to, movable)))
            {
                return false; // the post stays as it was
            }

            post.Cell = cell;
            post.To = to;
            return true;
        }

        private static bool FreeCell(in AiContext context, ref CellCoord cell, bool movable)
        {
            Simulation.Buildings.PlacementRules placement = context.View.Placement;
            if (placement.IsFreeForPost(cell))
            {
                return true;
            }

            if (!movable)
            {
                return false;
            }

            // The nearest free cell (squared distance; ties in scan order), so a side cell wins over a diagonal.
            MapMetrics metrics = context.View.Map.Metrics;
            int best = int.MaxValue;
            CellCoord found = cell;
            for (int dz = -PostMoveCells; dz <= PostMoveCells; dz++)
            {
                for (int dx = -PostMoveCells; dx <= PostMoveCells; dx++)
                {
                    int distance = (dx * dx) + (dz * dz);
                    if (distance == 0 || distance >= best)
                    {
                        continue;
                    }

                    CellCoord next = metrics.WrapCell(cell.X + dx, cell.Z + dz);
                    if (placement.IsFreeForPost(next))
                    {
                        best = distance;
                        found = next;
                    }
                }
            }

            cell = found;
            return best != int.MaxValue;
        }

        private static bool IsCore(in DefencePost post) =>
            post.Origin == DefencePostOrigin.Ai
            && ((post.Kind == DefencePostKind.Guard && post.Relevance == SettlementRelevance) || (post.Kind == DefencePostKind.Patrol && post.Relevance == PatrolRelevance));

        private static readonly UnitRole[] CoreRoles = { UnitRole.Warrior, UnitRole.Firewarrior, UnitRole.Preacher, UnitRole.Brave };

        private static AiTaskKind TaskKindOf(DefencePostKind kind)
        {
            if (kind == DefencePostKind.Tower)
            {
                return AiTaskKind.PopulateTower;
            }

            if (kind == DefencePostKind.Patrol)
            {
                return AiTaskKind.Patrol;
            }

            return AiTaskKind.Guard;
        }

        // The most relevant post short of units (none at all, or fewer than it wants) with no task bringing them, due and not
        // spent; -1 when none.
        private static int NextWaiting(in AiContext context, DefencePlan plan)
        {
            int best = -1;
            for (int i = 0; i < plan.Count; i++)
            {
                ref readonly DefencePost post = ref plan.At(i);
                if (!post.Task.IsNone || post.Held >= post.Wanted || post.Spent || post.RemakeAt > context.Tick || (best >= 0 && plan.At(best).Relevance >= post.Relevance))
                {
                    continue;
                }

                best = i;
            }

            return best;
        }

        // Units on guard and patrol posts that count against the share (towers and the core posts do not).
        private static int OnPosts(in AiContext context, DefencePlan plan, int settlement, int patrol)
        {
            int count = 0;
            for (int i = 0; i < plan.Count; i++)
            {
                ref readonly DefencePost post = ref plan.At(i);
                if (post.Kind != DefencePostKind.Tower && post.Origin != DefencePostOrigin.Escort && i != settlement && i != patrol)
                {
                    count += post.Held;
                    if (!post.Task.IsNone)
                    {
                        count += context.Claims.CountOf(ClaimOwner.ForTask(post.Task)); // on the way
                    }
                }
            }

            return count;
        }

        // Guards and patrols take warriors and firewarriors only, so preachers do not widen the posts' budget.
        private static int Soldiers(in AiContext context) => context.Units.CountOf(UnitRoleMask.Soldiers);

        // Nearest free units for a post into _picked: a tower takes one (firewarrior, else warrior, else preacher), guards
        // and patrols take the firewarriors they lack (Fire) and warriors for the rest.
        private int PickPost(in AiContext context, BaseLayout layout, in DefencePost post, int wanted)
        {
            WorldCoord at = context.View.Map.Metrics.CellCenter(post.Cell);
            if (post.Kind == DefencePostKind.Tower)
            {
                for (int r = 0; r < TowerRoles.Length; r++)
                {
                    EntityId unit = NearestOf(context, layout, at, TowerRoles[r], 0);
                    if (!unit.IsNone)
                    {
                        _picked[0] = unit;
                        return 1;
                    }
                }

                return 0;
            }

            // The firewarriors the post still lacks first, then warriors; a type that runs out is made up with the other.
            int fire = System.Math.Max(0, post.Fire - HeldOf(context, in post, UnitRole.Firewarrior));
            int count = 0;
            while (count < wanted && count < _picked.Length)
            {
                UnitRole first = count < fire ? UnitRole.Firewarrior : UnitRole.Warrior;
                UnitRole other = first == UnitRole.Warrior ? UnitRole.Firewarrior : UnitRole.Warrior;
                EntityId unit = NearestOf(context, layout, at, first, count);
                if (unit.IsNone)
                {
                    unit = NearestOf(context, layout, at, other, count);
                }

                if (unit.IsNone)
                {
                    break;
                }

                _picked[count++] = unit;
            }

            return count;
        }

        private static readonly UnitRole[] TowerRoles = { UnitRole.Firewarrior, UnitRole.Warrior, UnitRole.Preacher };

        private EntityId NearestOf(in AiContext context, BaseLayout layout, WorldCoord at, UnitRole role, int picked)
        {
            UnitQuery query = new UnitQuery
            {
                Roles = UnitRoles.Of(role), Resting = true, Busy = true, WoodCarriers = true, RestingPenalty = TaskUnits.RestingPenaltyUnits,
            };
            OwnUnits own = context.Units;
            int best = own.Nearest(in query, context.Claims, context.View.Map.Metrics, at, layout.Centre,
                layout.DefenceRadius * MapMetrics.UnitsPerCell, new ReadOnlySpan<EntityId>(_picked, 0, picked));
            if (best < 0)
            {
                return EntityId.None;
            }

            return own.At(best).Id;
        }

        // A post's task ended. Its units are on the post (Succeeded) or some of them are: the post keeps them. When none got
        // there, the post waits remakeDelay x (100 - relevance) / 100 before it is staffed again.
        private void PostTaskEnded(in AiTask task, in AiContext context)
        {
            DefencePlan plan = _ai.Defence;
            for (int i = 0; i < plan.Count; i++)
            {
                ref DefencePost post = ref plan.At(i);
                if (post.Task == task.Id)
                {
                    post.Task = AiTaskId.None;
                    post.Held = (byte)System.Math.Min(byte.MaxValue, context.Claims.CountOf(ClaimOwner.ForPost(post.Id)));
                    if (post.Held > 0)
                    {
                        return;
                    }

                    Emptied(context, ref post, task.FailReason);
                    return;
                }
            }
        }

        // An emptied post waits remakeDelay x (100 - relevance) / 100 (in full when it could not be reached or held; the core
        // posts only one tick when a wave took them).
        private void Emptied(in AiContext context, ref DefencePost post, AiFailReason reason)
        {
            post.RemakeAt = context.Tick + (context.Parameters.Get(_ai.OperationsParameters.RemakeDelay) * (100 - post.Relevance) / 100);
            if (reason == AiFailReason.Unreachable || reason == AiFailReason.Refused)
            {
                // not held, or the guard order refused (the cell is no longer free for a post): wait in full, never
                // the core posts' next tick (official-map runs 2026-12-11: one core post remade 2,491 times)
                post.RemakeAt = context.Tick + context.Parameters.Get(_ai.OperationsParameters.RemakeDelay);
            }
            else if (IsCore(in post))
            {
                post.RemakeAt = context.Tick + 1; // the settlement guard and the patrol are never left empty (a wave took them)
            }
        }
    }
}
