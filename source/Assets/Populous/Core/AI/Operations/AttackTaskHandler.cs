using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Ports;
using Populous.AI.Squads;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.Attack"/> (plan F15.8a, design module <c>military</c>): runs the task's squad (gather, march,
    /// engage, retreat: <see cref="SquadRunner"/>) against the target tribe in <see cref="AiTask.TargetTribe"/>. While engaged, a
    /// target that is gone or no longer the enemy's is replaced by the nearest building of that tribe the AI remembers within
    /// <see cref="NextTargetCells"/> of the squad's target; with no building left it fights on round the place while enemy
    /// people it knows of stand there, then Succeeded, everyone walks home. Fails when the squad
    /// retreats (<see cref="AiFailReason.Retreated"/>) or every member is lost.
    /// </summary>
    public sealed class AttackTaskHandler : IAiTaskHandler
    {
        /// <summary>How far round the last target the squad looks for its next one.</summary>
        public const int NextTargetCells = 16;

        private readonly SquadRunner _runner = new SquadRunner();
        private readonly EntityId[] _members = new EntityId[Simulation.Commands.Orders.OrderLimits.MaxListedUnits];

        /// <inheritdoc />
        public AiTaskKind Kind => AiTaskKind.Attack;

        /// <inheritdoc />
        public int DefaultTimeoutTurns => 0;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context) => Advance(ref task, context);

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            int slot = context.Ai.Squads.IndexOf(task.Id);
            if (slot < 0)
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            ref Squad squad = ref context.Ai.Squads.At(slot);
            TribeId enemy = task.TargetTribe;
            if (context.View.Relations.IsAllied(context.Tribe, enemy))
            {
                _runner.SendAll(context, task, squad.Home); // allied since it left (a save of 0.1.0 loaded): everyone goes home
                return AiTaskStatus.Succeeded;
            }

            if (squad.State == SquadState.Hold && squad.HasOpener && squad.OpenerUntil == 0
                && context.View.Spells.State(context.Tribe, squad.Opener).CastCount == squad.OpenerCasts
                && context.Ai.Ports.Spells is ISpellPlanner spells)
            {
                if (ReadyToCast(ref squad, context, spells))
                {
                    spells.CastFor(context, squad.Opener, squad.OpenerAt); // the squad holds outside its danger zone (plan F15.9c)
                }
            }

            if (squad.SpellPlan != squad.SpellSent && squad.State != SquadState.Gather && squad.State != SquadState.Retreat
                && context.Ai.Ports.Spells is ISpellPlanner planned)
            {
                CastPlanned(ref squad, context, planned);
            }

            Follow(context, ref squad);
            Hunt(context, task, enemy, ref squad, slot);
            if (squad.State == SquadState.Engage && IsStanding(context, enemy, squad.TargetEntity) && Stuck(context, enemy, ref squad))
            {
                // 20 s on a building that loses no wood, nobody to fight: another one near, else on as if the area were clear.
                EntityId stuck = squad.TargetEntity;
                if (NextTarget(context, enemy, ref squad, stuck))
                {
                    squad.Ordered = false;
                }
                else if (Exploit(context, task, enemy, ref squad, stuck))
                {
                    return _runner.Step(ref squad, ref task, context);
                }
                else
                {
                    _runner.SendAll(context, task, squad.Home);
                    return AiTaskStatus.Succeeded;
                }
            }

            if (squad.State == SquadState.Engage && !IsStanding(context, enemy, squad.TargetEntity))
            {
                if (NextTarget(context, enemy, ref squad, EntityId.None))
                {
                    squad.Ordered = false;
                    squad.StallTick = 0;
                }
                else if (!EnemiesNear(context, enemy, squad.Target))
                {
                    if (Exploit(context, task, enemy, ref squad, EntityId.None))
                    {
                        return _runner.Step(ref squad, ref task, context); // on to a fleeing unit or the next building
                    }

                    _runner.SendAll(context, task, squad.Home);
                    return AiTaskStatus.Succeeded;
                }
                else if (!squad.TargetEntity.IsNone)
                {
                    squad.TargetEntity = EntityId.None; // fight on round the place
                    squad.Ordered = false;
                }
            }

            AiTaskStatus status = _runner.Step(ref squad, ref task, context);
            if ((status == AiTaskStatus.Failed || squad.State == SquadState.Retreat) && context.Ai.Ports.Spells is ISpellPlanner left)
            {
                SpendOpener(ref squad, context, left);
            }

            task.TargetPoint = squad.Target;
            task.TargetEntity = squad.TargetEntity;
            return status;
        }

        // Release spells once the squad has left its gathering, buffs once it engages (plan F15.9d), one cast at a time.
        // Buffs go on at the staging stop (the last regroup before the target), while holding for the opener or in the fight:
        // the shaman, a few cells behind, needs time to walk up and cast before the troops go in.
        private static bool NearFight(in Squad squad) =>
            squad.State == SquadState.Engage || squad.State == SquadState.Hold
            || (squad.State == SquadState.Regroup && squad.Staged);

        // A wave that falls or turns back before its opener still spends the charge held for it, at the enemy base it aimed at,
        // when the shaman is within openerSpendCells and the spell is still worth it there (PlanOpener with the held floor);
        // far away she keeps it for the next wave.
        private static void SpendOpener(ref Squad squad, in AiContext context, ISpellPlanner spells)
        {
            if (!squad.HasOpener || squad.OpenerDone || squad.OpenerUntil != 0
                || context.View.Spells.State(context.Tribe, squad.Opener).CastCount != squad.OpenerCasts)
            {
                return;
            }

            int reach = context.Parameters.Get(context.Ai.MilitaryParameters.OpenerSpendCells);
            EntityId shaman = context.View.ShamanLife.ShamanOf(context.Tribe);
            if (reach == 0 || shaman.IsNone || !context.View.Entities.Units.TryRead(shaman, out int slot)
                || !context.View.Map.Metrics.IsWithinUnits(context.View.Entities.Units.Read(slot).Transform.Position, squad.OpenerAt,
                    reach * MapMetrics.UnitsPerCell))
            {
                return;
            }

            // A departure already past: only charges held now count (none is asked for).
            if (!spells.PlanOpener(context, squad.OpenerAt, squad.OpenerAt, context.Tick - 1, out int spell, out WorldCoord aim)
                || !spells.HoldsCharge(context, spell))
            {
                squad.OpenerDone = true; // nothing there is worth a held charge now
                return;
            }

            if (spells.CastFor(context, spell, aim))
            {
                squad.OpenerDone = true;
            }
        }

        // At the hold the shaman stood 12-60 cells from the aim (range 6-8) and the cast timed out. The aim must lie within the
        // hold line's reach (else the target the wave holds at, if the spell is still worth it there; else the hold ends), and
        // the cast goes once she stands near the hold line (FollowArmy brings her up), not from far behind.
        private static bool ReadyToCast(ref Squad squad, in AiContext context, ISpellPlanner spells)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int reach = (SquadRunner.HoldCells(in squad, context) + AimSlackCells) * MapMetrics.UnitsPerCell;
            if (!metrics.IsWithinUnits(squad.Centre, squad.OpenerAt, reach))
            {
                if (spells.PlanOpener(context, squad.Target, squad.Target, context.Tick - 1, out int spell, out WorldCoord aim)
                    && spell == squad.Opener && metrics.IsWithinUnits(squad.Centre, aim, reach))
                {
                    squad.OpenerAt = aim;
                }
                else
                {
                    squad.OpenerDone = true;
                    return false;
                }
            }

            EntityId shaman = context.View.ShamanLife.ShamanOf(context.Tribe);
            return !shaman.IsNone && context.View.Entities.Units.TryRead(shaman, out int slot)
                && metrics.IsWithinUnits(context.View.Entities.Units.Read(slot).Transform.Position, squad.OpenerAt, reach + (AimSlackCells * MapMetrics.UnitsPerCell));
        }

        /// <summary>Cells past the hold distance the opener's aim may lie from the squad (and the shaman, twice that, to be sent).</summary>
        public const int AimSlackCells = 4;

        private static void CastPlanned(ref Squad squad, in AiContext context, ISpellPlanner spells)
        {
            long left = squad.SpellPlan & ~squad.SpellSent;
            for (int spell = 0; spell <= SpellsModule.MaxPlannedSpell && left != 0; spell++)
            {
                long bit = 1L << spell;
                // A spell with no charge yet does not block the ones after it (a missing release never holds the buffs).
                if ((left & bit) == 0 || (spells.IsBuff(spell) && !NearFight(in squad)) || !spells.HoldsCharge(context, spell))
                {
                    continue;
                }

                if (spells.CastFor(context, spell, squad.Centre))
                {
                    squad.SpellSent |= bit;
                }

                return; // the shaman takes one cast at a time
            }
        }

        /// <summary>An engaged target building that loses no wood for this long, with no enemy person near, is given up (20 s).</summary>
        public const int EngageStallTicks = 960;

        /// <summary>Troop share over the enemy force there that lets an exploiting squad go into a known tower's reach
        /// (Krampus, Q5).</summary>
        public const int TowerDarePercent = 200;

        // A person inside a building (a hut, a tower) cannot be attacked: the order would be refused.
        private static bool Housed(IWorldView view, EntityId id) =>
            id.Kind == EntityKind.Unit && view.Entities.Units.TryRead(id, out int slot) && !view.Entities.Units.Read(slot).Inside.IsNone;

        // A chased unit: the squad's target follows where the tribe last saw it.
        private static void Follow(in AiContext context, ref Squad squad)
        {
            if (squad.TargetEntity.Kind == EntityKind.Unit && context.Knowledge.TryLastSeen(context.View, squad.TargetEntity, out KnownEntity seen))
            {
                squad.Target = seen.Position;
            }
        }

        // True once the engaged building has lost no wood for EngageStallTicks and no known enemy person stands near it.
        private static bool Stuck(in AiContext context, TribeId enemy, ref Squad squad)
        {
            if (squad.TargetEntity.Kind != EntityKind.Building || !context.View.Entities.Buildings.TryRead(squad.TargetEntity, out int slot))
            {
                return false;
            }

            int wood = context.View.Entities.Buildings.Read(slot).Wood;
            if (squad.StallTick == 0 || wood < squad.StallWood)
            {
                squad.StallTick = context.Tick;
                squad.StallWood = wood;
                return false;
            }

            if (context.Tick - squad.StallTick < context.Clock.Ticks(EngageStallTicks) || EnemiesNear(context, enemy, squad.Target))
            {
                return false;
            }

            squad.StallTick = 0;
            return true;
        }

        // (attack plan Q5): the area is clear. With pursuitCells the squad hunts on inside the enemy base (maxRadius round its
        // known centre, or round the cleared place, plus pursuitCells): the nearest known enemy person first (the ones that
        // fled), else the nearest known standing building, reachable on foot, never into a known tower's reach unless it is
        // TowerDarePercent stronger than the enemy force there; `skip` (a stuck building) and people last seen within
        // engageRadius of the squad are passed over. False when nothing is left: the squad goes home.
        private bool Exploit(in AiContext context, in AiTask task, TribeId enemy, ref Squad squad, EntityId skip)
        {
            int pursuit = context.Parameters.Get(context.Ai.MilitaryParameters.PursuitCells);
            bool raid = squad.Role == SquadRole.Raid;
            if (pursuit <= 0 && !raid && squad.Role != SquadRole.Finish) // harass and finish sweep whatever pursuitCells says
            {
                return false;
            }

            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            // Their base as the tribe knows it; with no building of theirs left known, round the place just cleared.
            WorldCoord heart = squad.Target;
            EnemyEstimate estimate = context.Knowledge.Estimate(enemy, context.Tick, metrics);
            if (estimate.HasBase)
            {
                heart = estimate.BaseCentre;
            }

            int radius = context.Parameters.Get(context.Ai.OperationsParameters.MaxRadius);
            if (squad.Role == SquadRole.Finish)
            {
                radius *= 2; // a beaten tribe: its whole base, outposts included
            }

            int zone = (radius + System.Math.Max(0, pursuit)) * MapMetrics.UnitsPerCell;
            long own = -1;
            long arrived = (long)context.Parameters.Get(context.Ai.MilitaryParameters.EngageRadius) * MapMetrics.UnitsPerCell;
            for (int pass = raid ? 1 : 0; pass < 2; pass++) // a raid goes building to building (Q2)
            {
                EntityKind kind = pass == 0 ? EntityKind.Unit : EntityKind.Building;
                long bestDistance = long.MaxValue;
                KnownEntity best = default;
                var known = new KnownEnemyCursor(context.Knowledge, view, enemy, kind);
                while (known.MoveNext())
                {
                    KnownEntity entity = known.Current;
                    long distance = metrics.DistanceUnits(squad.Centre, entity.Position);
                    if (entity.Id == skip || (kind == EntityKind.Unit && distance <= arrived))
                    {
                        continue; // the stuck building; a person last seen where the squad already stands is not there
                    }

                    if (distance >= bestDistance || !metrics.IsWithinUnits(entity.Position, heart, zone)
                        || !Huntable(context, task, enemy, in squad, in entity, raid, ref own))
                    {
                        continue;
                    }

                    bestDistance = distance;
                    best = entity;
                }

                if (bestDistance != long.MaxValue)
                {
                    SquadRunner.Retarget(ref squad, context, best.Position, best.Id);
                    return true;
                }
            }

            return false;
        }

        // Whether the squad may go for `entity` (a known enemy person or building): standing, not inside a building (no order
        // reaches it there), not a person who just outran it (Squad.Escaped), reachable on foot, and out of a known tower's
        // reach unless the squad is TowerDarePercent stronger than the enemy force there (a raid never goes into it). `own`
        // caches the squad's strength (-1 = not measured yet).
        private bool Huntable(in AiContext context, in AiTask task, TribeId enemy, in Squad squad, in KnownEntity entity, bool raid, ref long own)
        {
            IWorldView view = context.View;
            if (!IsStanding(context, enemy, entity.Id) || Housed(view, entity.Id)
                || (entity.Id == squad.Escaped && context.Tick < squad.EscapedUntil)
                || !context.Map.Reachable(view, squad.Centre, entity.Position, MoveDomain.Foot))
            {
                return false;
            }

            if (!EnemyForce.InTowerReach(context, enemy, entity.Position))
            {
                return true;
            }

            if (raid)
            {
                return false; // harass only what is exposed
            }

            if (own < 0)
            {
                own = SquadRunner.StrengthOf(context, _members, TaskUnits.Collect(context, task, _members));
            }

            return EnemyForce.Beats(own, EnemyForce.NearAny(context, entity.Position, EnemyForce.TowerReachCells), TowerDarePercent);
        }

        /// <summary>Turns between two looks for the last people of a remnant tribe while the squad is on a building (huntRemnant).</summary>
        public const int HuntEveryTurns = 4;

        // huntRemnant: a tribe down to its last people (MilitaryModule.IsRemnant) is only beaten once they are dead, however
        // many buildings it keeps, and a human who can see them goes after them. So a wave at it (a Finish one, or an assault
        // already under way when it fell that low, which becomes one) on the march or in a fight goes for the nearest person of
        // it the tribe knows of (anywhere on the map: under fog only the ones seen, where they were last seen; Huntable) before
        // any building, even one fighting next to the squad's building; with nobody out in the open, the nearest building in
        // sight that people of theirs are inside (destroying it throws them out). Nobody of theirs known: the buildings, as
        // before. True when the squad was sent somewhere.
        private bool Hunt(in AiContext context, in AiTask task, TribeId enemy, ref Squad squad, int slot)
        {
            if ((squad.Role != SquadRole.Finish && squad.Role != SquadRole.Assault) || !Hunts(squad.State)
                || !MilitaryModule.IsRemnant(context, enemy))
            {
                return false;
            }

            squad.Role = SquadRole.Finish; // its last people: finish it
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            long arrived = (long)context.Parameters.Get(context.Ai.MilitaryParameters.EngageRadius) * MapMetrics.UnitsPerCell;
            bool lost = !IsStanding(context, enemy, squad.TargetEntity);
            if (squad.TargetEntity.Kind == EntityKind.Unit && !lost)
            {
                if (!LostTrail(context, in squad, arrived) && !Housed(view, squad.TargetEntity))
                {
                    return false; // on its trail
                }

                lost = true; // out of sight or gone inside: whoever is known, else the building they are in if seen
                squad.TargetEntity = EntityId.None; // nothing found: the place, then the buildings round it (as before)
                squad.Ordered = false;
            }
            else if (!lost && (context.Turn + slot) % HuntEveryTurns != 0)
            {
                return false; // on a building: look again every few turns
            }

            long own = -1;
            if (!NearestPerson(context, task, enemy, in squad, arrived, ref own, out KnownEntity best)
                && !NearestShelter(context, task, enemy, in squad, ref own, out best))
            {
                return false;
            }

            if (best.Id == squad.TargetEntity)
            {
                return false; // already on it
            }

            SquadRunner.Retarget(ref squad, context, best.Position, best.Id);
            return true;
        }

        // The nearest known person of `enemy` the squad may go for (Huntable); under fog one last seen within `arrived` of the
        // squad and not in sight at the last look is not there any more.
        private bool NearestPerson(in AiContext context, in AiTask task, TribeId enemy, in Squad squad, long arrived, ref long own, out KnownEntity best)
        {
            TribeKnowledge knowledge = context.Knowledge;
            MapMetrics metrics = context.View.Map.Metrics;
            long bestDistance = long.MaxValue;
            best = default;
            var known = new KnownEnemyCursor(knowledge, context.View, enemy, EntityKind.Unit);
            while (known.MoveNext())
            {
                KnownEntity entity = known.Current;
                long near = metrics.DistanceUnits(squad.Centre, entity.Position);
                long distance = near + ((long)Chasers(context, in squad, entity.Id) * ChasedCells * MapMetrics.UnitsPerCell);
                if (distance >= bestDistance || (!knowledge.Omniscient && entity.SeenTick < knowledge.RefreshedTick && near <= arrived)
                    || !Huntable(context, task, enemy, in squad, in entity, false, ref own))
                {
                    continue;
                }

                bestDistance = distance;
                best = entity;
            }

            return bestDistance != long.MaxValue;
        }

        /// <summary>Cells a person counts farther for each other squad of the tribe already after them (squads spread
        /// out).</summary>
        public const int ChasedCells = 24;

        // Other attack squads of the tribe whose target is `person`.
        private static int Chasers(in AiContext context, in Squad squad, EntityId person)
        {
            SquadStore squads = context.Ai.Squads;
            int chasers = 0;
            for (int slot = 0; slot < SquadStore.Capacity; slot++)
            {
                if (squads.IsUsed(slot) && squads.At(slot).Task != squad.Task && squads.At(slot).TargetEntity == person)
                {
                    chasers++;
                }
            }

            return chasers;
        }

        // With nobody of `enemy` out in the open: the nearest standing building of theirs with people inside that the tribe
        // knows and sees now (people go in and out of it under its eyes), Huntable (tower reach as for people).
        private bool NearestShelter(in AiContext context, in AiTask task, TribeId enemy, in Squad squad, ref long own, out KnownEntity best)
        {
            IWorldView view = context.View;
            TribeKnowledge knowledge = context.Knowledge;
            MapMetrics metrics = view.Map.Metrics;
            long bestDistance = long.MaxValue;
            best = default;
            EntityPoolView<UnitData> units = view.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (unit.Owner != enemy || unit.Health <= 0 || unit.Inside.Kind != EntityKind.Building
                    || !knowledge.TryLastSeen(view, unit.Inside, out KnownEntity house))
                {
                    continue;
                }

                long distance = metrics.DistanceUnits(squad.Centre, house.Position);
                if (distance >= bestDistance || !knowledge.Sees(metrics.CellOf(house.Position))
                    || !Huntable(context, task, enemy, in squad, in house, false, ref own))
                {
                    continue;
                }

                bestDistance = distance;
                best = house;
            }

            return bestDistance != long.MaxValue;
        }

        // A chased person the tribe no longer knows of (forgotten under fog), or not in sight now although the squad stands
        // where it was last seen: the trail is lost.
        private static bool LostTrail(in AiContext context, in Squad squad, long arrived)
        {
            TribeKnowledge knowledge = context.Knowledge;
            if (!knowledge.TryLastSeen(context.View, squad.TargetEntity, out KnownEntity seen))
            {
                return true;
            }

            return !knowledge.Omniscient && seen.SeenTick < knowledge.RefreshedTick
                && context.View.Map.Metrics.DistanceUnits(squad.Centre, seen.Position) <= arrived;
        }

        // The states a remnant hunt may turn a wave from: on its way or in a fight (not gathering, holding for an opener,
        // boarding, aboard or going home).
        private static bool Hunts(SquadState state) =>
            state == SquadState.Move || state == SquadState.Regroup || state == SquadState.Engage;

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
            int slot = context.Ai.Squads.IndexOf(task.Id);
            if (slot >= 0)
            {
                _runner.SendAll(context, task, context.Ai.Squads.At(slot).Home);
            }
        }

        // True while the target building (or unit) still stands and belongs to the enemy; an area target (none) never does,
        // so the squad looks for buildings round it.
        private static bool IsStanding(in AiContext context, TribeId enemy, EntityId target)
        {
            IWorldView view = context.View;
            if (target.Kind == EntityKind.Building && view.Entities.Buildings.TryRead(target, out int building))
            {
                ref readonly BuildingData data = ref view.Entities.Buildings.Read(building);
                return data.Owner == enemy && data.Phase != BuildingPhase.Collapsing;
            }

            if (target.Kind == EntityKind.Unit && view.Entities.Units.TryRead(target, out int unit))
            {
                return view.Entities.Units.Read(unit).Owner == enemy && view.Entities.Units.Read(unit).Health > 0;
            }

            return false;
        }

        // True while enemy people it knows of stand within engageRadius + DefenceMarginCells of the target (an area target
        // with no building left is fought for until they are gone).
        private static bool EnemiesNear(in AiContext context, TribeId enemy, WorldCoord target)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int reach = (context.Parameters.Get(context.Ai.MilitaryParameters.EngageRadius) + MilitaryModule.DefenceMarginCells) * MapMetrics.UnitsPerCell;
            var known = new KnownEnemyCursor(context.Knowledge, context.View, enemy, EntityKind.Unit);
            while (known.MoveNext())
            {
                if (metrics.IsWithinUnits(known.Current.Position, target, reach))
                {
                    return true;
                }
            }

            return false;
        }

        // The nearest known standing building of the enemy within NextTargetCells of the squad's target.
        private static bool NextTarget(in AiContext context, TribeId enemy, ref Squad squad, EntityId skip)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int bestDistance = NextTargetCells * MapMetrics.UnitsPerCell + 1;
            KnownEntity best = default;
            bool found = false;
            var known = new KnownEnemyCursor(context.Knowledge, context.View, enemy, EntityKind.Building);
            while (known.MoveNext())
            {
                if (known.Current.Id == skip || !IsStanding(context, enemy, known.Current.Id))
                {
                    continue;
                }

                int distance = metrics.DistanceUnits(known.Current.Position, squad.Target);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = known.Current;
                    found = true;
                }
            }

            if (!found)
            {
                return false;
            }

            squad.TargetEntity = best.Id;
            squad.Target = best.Position;
            return true;
        }
    }
}
