using System;
using Populous.AI.Claims;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;

namespace Populous.AI.Operations
{
    /// <summary>
    /// <see cref="AiTaskKind.ConvertWild"/> (plan F15.5, design module <c>economy</c>) and <see cref="AiTaskKind.CastSpell"/>
    /// (plan F15.9a, design modules <c>spells</c> and <c>shaman</c>): the shaman the task holds casts spell
    /// <see cref="AiTask.DefinitionId"/> at <see cref="AiTask.TargetPoint"/>, the same command a player sends (the simulation
    /// walks her into range). It succeeds once the spell's cast count went up and her trance is over (so nothing interrupts
    /// it), fails Retreated when she is hurt (below <c>retreatHealth</c>) before her trance, and Lost when she stops without
    /// casting. A terrain cast (plan F15.9b, <see cref="AiTaskKind.Bridge"/> and the other terrain kinds) with
    /// <see cref="AiTask.CastMode"/> = <see cref="WalkFirst"/> first walks her to the centre of <see cref="AiTask.TargetCell"/>
    /// (the cast spot whose altitude gives the range) and casts from there. The module
    /// that made the task sets <see cref="CastPhase"/> when it sees the cast event, so a charge regained in the same turn does
    /// not hide it.
    /// </summary>
    public sealed class CastTaskHandler : IAiTaskHandler
    {
        /// <summary><see cref="AiTask.Phase"/> once the cast was seen.</summary>
        public const byte CastPhase = 1;

        /// <summary><see cref="AiTask.Phase"/> while she walks to the cast spot.</summary>
        public const byte WalkPhase = 2;

        /// <summary><see cref="AiTask.CastMode"/> value: walk to <see cref="AiTask.TargetCell"/> before casting.</summary>
        public const int WalkFirst = 1;

        /// <summary><see cref="AiTask.CastMode"/> value: walk towards <see cref="AiTask.TargetPoint"/>, then let the origin module aim (<see cref="IAiCastAim"/>).</summary>
        public const int Reaim = 2;

        /// <summary><see cref="AiTask.CastMode"/> value: a self-defence cast (Spells), not given up when she is hurt.</summary>
        public const int SelfDefence = 3;

        /// <summary><see cref="AiTask.CastMode"/> value: as <see cref="Reaim"/>, with her wave at an enemy base (Spells): any target there will do.</summary>
        public const int Unload = 4;

        /// <summary><see cref="AiTask.Phase"/> while she walks towards the targets before aiming.</summary>
        public const byte ApproachPhase = 3;

        /// <summary>She aims once the first point is this many cells inside her range (targets move).</summary>
        public const int AimMarginCells = 2;

        /// <summary>Most walk orders an approach sends (she is sent again when another order stopped her short).</summary>
        public const int MaxWalks = 3;

        /// <summary>The walk ends this close to the cast spot, in cells.</summary>
        public const int SpotCells = 1;

        private readonly EntityId[] _one = new EntityId[1];

        /// <summary>A handler for <paramref name="kind"/> (ConvertWild, CastSpell or a terrain cast).</summary>
        public CastTaskHandler(AiTaskKind kind)
        {
            if (kind != AiTaskKind.ConvertWild && kind != AiTaskKind.CastSpell && !IsTerrain(kind))
            {
                throw new ArgumentException("ConvertWild, CastSpell or a terrain kind only", nameof(kind));
            }

            Kind = kind;
            DefaultTimeoutTurns = 240;
            if (IsTerrain(kind))
            {
                DefaultTimeoutTurns = TerrainTimeoutTurns;
            }
        }

        /// <summary>Timeout of a terrain cast (she may cross her land mass to the spot first).</summary>
        public const int TerrainTimeoutTurns = 720;

        /// <inheritdoc />
        public AiTaskKind Kind { get; }

        /// <inheritdoc />
        public int DefaultTimeoutTurns { get; }

        /// <summary>True for the terrain cast kinds (Bridge, Pass, Cut, Swamp, Flatten).</summary>
        public static bool IsTerrain(AiTaskKind kind) => kind >= AiTaskKind.Bridge && kind <= AiTaskKind.Flatten;

        /// <inheritdoc />
        public AiTaskStatus Start(ref AiTask task, in AiContext context)
        {
            if (context.Claims.OwnerOf(task.TargetEntity) != ClaimOwner.ForTask(task.Id))
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            task.Phase = 0;
            task.CastsSeen = Casts(task, context);
            if (task.CastMode == WalkFirst)
            {
                _one[0] = task.TargetEntity;
                context.Orders.Send(MoveCommand.ForUnits(context.View.Map.Metrics.CellCenter(task.TargetCell), _one, 1), task.Id);
                task.Phase = WalkPhase;
                return AiTaskStatus.Running;
            }

            if (task.CastMode == Reaim || task.CastMode == Unload)
            {
                task.Phase = ApproachPhase;
                return Approach(ref task, context);
            }

            context.Orders.Send(new CastSpellCommand(task.DefinitionId, task.TargetPoint), task.Id);
            return AiTaskStatus.Running;
        }

        /// <inheritdoc />
        public AiTaskStatus Advance(ref AiTask task, in AiContext context)
        {
            if (task.Phase == CastPhase)
            {
                return AiTaskStatus.Succeeded;
            }

            if (!context.View.Entities.Units.TryRead(task.TargetEntity, out int slot))
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            ref readonly UnitData her = ref context.View.Entities.Units.Read(slot);
            if (task.Phase == WalkPhase)
            {
                return Walk(ref task, in her, context);
            }

            if (task.Phase == ApproachPhase)
            {
                if (GivesUp(in task, in her, context))
                {
                    task.FailReason = AiFailReason.Retreated;
                    return AiTaskStatus.Failed;
                }

                return Approach(ref task, context);
            }

            if (CastActivity.IsInTrance(in her))
            {
                return AiTaskStatus.Running; // she pays when the trance starts and shoots at its end: hold her until it is over
            }

            if (Casts(task, context) > task.CastsSeen)
            {
                return AiTaskStatus.Succeeded;
            }

            if (GivesUp(in task, in her, context))
            {
                task.FailReason = AiFailReason.Retreated; // let go on the way: the Shaman manager brings her home
                return AiTaskStatus.Failed;
            }

            if (!IsCasting(in her) && TaskUnits.IsIdle(context.View, task.TargetEntity))
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            return AiTaskStatus.Running;
        }

        // On the way to the cast spot: cast once there (or once she stops near enough), fail Lost when she stops short and
        // Retreated when hurt.
        private AiTaskStatus Walk(ref AiTask task, in UnitData her, in AiContext context)
        {
            if (GivesUp(in task, in her, context))
            {
                task.FailReason = AiFailReason.Retreated;
                return AiTaskStatus.Failed;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            WorldCoord spot = metrics.CellCenter(task.TargetCell);
            WorldCoord at = her.Transform.Position;
            int range = SpellRange.Of(context.View, task.TargetEntity, task.DefinitionId);
            bool there = metrics.IsWithinUnits(at, spot, SpotCells * MapMetrics.UnitsPerCell) && SpellRange.Contains(metrics, at, range, task.TargetPoint)
                && context.View.Visibility.IsExplored(context.Tribe, metrics.CellIndex(metrics.CellOf(task.TargetPoint))); // nobody casts into the dark: on, until she sees it
            if (!there)
            {
                if (!TaskUnits.IsIdle(context.View, task.TargetEntity))
                {
                    return AiTaskStatus.Running;
                }

                // Idle short of it: the order has not begun yet, or another one stopped her. Out of range the cast would send her on towards
                // a point she cannot walk to (across the water of a land bridge), and it was lost.
                if (task.Amount < MaxWalks)
                {
                    task.Amount++;
                    _one[0] = task.TargetEntity;
                    context.Orders.Send(MoveCommand.ForUnits(spot, _one, 1), task.Id);
                    return AiTaskStatus.Running;
                }

                if (!metrics.IsWithinUnits(at, spot, 3 * SpotCells * MapMetrics.UnitsPerCell)
                    || !SpellRange.Contains(metrics, at, range + (3 * SpotCells * MapMetrics.UnitsPerCell), task.TargetPoint))
                {
                    task.FailReason = AiFailReason.Lost;
                    return AiTaskStatus.Failed;
                }

                task.TargetPoint = Within(metrics, at, task.TargetPoint, range); // somebody stands on the spot: as far as she reaches from here
            }

            task.Phase = 0;
            context.Orders.Send(new CastSpellCommand(task.DefinitionId, task.TargetPoint), task.Id);
            return AiTaskStatus.Running;
        }

        // The point at most `range` from `at` on the way to `target`.
        private static WorldCoord Within(MapMetrics metrics, WorldCoord at, WorldCoord target, int range)
        {
            int distance = metrics.DistanceUnits(at, target);
            if (distance < range)
            {
                return target;
            }

            WorldOffset way = metrics.Offset(at, target);
            long reach = Math.Max(0, range - 1);
            return metrics.Wrap(at + WorldOffset.FromRaw((int)(way.RawX * reach / distance), (int)(way.RawZ * reach / distance)));
        }

        // Two steps (Reaim): walk towards the first point until it is AimMarginCells inside her range (or she stops), then
        // the origin module aims at what is there now and she casts; nothing left there = Lost (she stops where she is).
        private AiTaskStatus Approach(ref AiTask task, in AiContext context)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            if (!view.Entities.Units.TryRead(task.TargetEntity, out int slot))
            {
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            WorldCoord at = view.Entities.Units.Read(slot).Transform.Position;
            int range = SpellRange.Of(view, task.TargetEntity, task.DefinitionId);
            int near = Math.Max(0, range - (AimMarginCells * MapMetrics.UnitsPerCell));
            bool close = metrics.IsWithinUnits(at, task.TargetPoint, near);
            if (!close)
            {
                if (task.Amount > 0 && !TaskUnits.IsIdle(view, task.TargetEntity))
                {
                    return AiTaskStatus.Running;
                }

                // Idle short of the point (first time, or another order stopped her): walk (again), up to MaxWalks orders.
                if (task.Amount < MaxWalks)
                {
                    _one[0] = task.TargetEntity;
                    context.Orders.Send(MoveCommand.ForUnits(task.TargetPoint, _one, 1), task.Id);
                    task.Amount++; // walk orders sent
                    return AiTaskStatus.Running;
                }
            }

            if (task.OriginKind != AiTaskOriginKind.Module || !(context.Ai.Module(new AiModuleId((ushort)task.OriginId)) is IAiCastAim aim)
                || !aim.TryAim(task, context, at, range, out WorldCoord point))
            {
                _one[0] = task.TargetEntity;
                context.Orders.Send(MoveCommand.ForUnits(at, _one, 1), task.Id);
                task.FailReason = AiFailReason.Lost;
                return AiTaskStatus.Failed;
            }

            task.TargetPoint = point;
            task.Phase = 0;
            context.Orders.Send(new CastSpellCommand(task.DefinitionId, point), task.Id);
            return AiTaskStatus.Running;
        }

        /// <summary>True while <paramref name="unit"/> walks to or stands in a cast.</summary>
        public static bool IsCasting(in UnitData unit) => unit.Activity.Kind == ActivityKinds.Cast;

        // Hurt, she lets go and walks home; not from a self-defence cast, nor from a terrain cast while she is stranded (no way home).
        private static bool GivesUp(in AiTask task, in UnitData her, in AiContext context) =>
            IsHurt(in her, context) && task.CastMode != SelfDefence && !(IsTerrain(task.Kind) && ShamanModule.IsStranded(context, her.Transform.Position));

        /// <summary>True when <paramref name="unit"/>'s health is below <c>retreatHealth</c> percent of its maximum.</summary>
        public static bool IsHurt(in UnitData unit, in AiContext context) =>
            (long)unit.Health * 100 < (long)context.Parameters.Get(context.Ai.SpellParameters.RetreatHealth) * unit.MaxHealth;

        /// <inheritdoc />
        public void Cancel(ref AiTask task, in AiContext context)
        {
            // A terrain cast that ran out of time may leave her walking at a target out of her range: stop her where she
            // is (a cast she is in the trance of goes on: she paid already).
            if (!IsTerrain(task.Kind) || !context.View.Entities.Units.TryRead(task.TargetEntity, out int slot))
            {
                return;
            }

            ref readonly UnitData her = ref context.View.Entities.Units.Read(slot);
            if (IsCasting(in her) && !CastActivity.IsInTrance(in her))
            {
                _one[0] = task.TargetEntity;
                context.Orders.Send(MoveCommand.ForUnits(her.Transform.Position, _one, 1), task.Id);
            }
        }

        private static int Casts(in AiTask task, in AiContext context) =>
            context.View.Spells.State(context.Tribe, task.DefinitionId).CastCount;
    }
}
