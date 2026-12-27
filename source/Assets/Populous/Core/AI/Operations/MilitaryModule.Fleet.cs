using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Ports;
using Populous.AI.Squads;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Where a wave gathers and, when it goes by boat or balloon (plan F15.10b), who fits aboard and where it gets off.
    /// </summary>
    public sealed partial class MilitaryModule
    {
        /// <summary>Step, in cells, the rally point is pulled back by while it is not on walkable land.</summary>
        public const int RallyStepCells = 2;

        /// <summary>How far, in cells, a rally point looks round itself for walkable land.</summary>
        public const int RallySnapCells = 2;

        /// <summary>A wave by boat or balloon is not made for fewer people than this (nor than <c>bandSizeMin</c>).</summary>
        public const int SmallestCrew = 2;

        /// <summary>A wave by boat or balloon waits for seats for this many (AI study 2026-12-26, P10: handfuls of four to nine crossed one after another and one in twelve got to fight).</summary>
        public const int LandingCrew = 12;

        /// <summary>…but no longer than this once it is due (3 min): then it goes with the seats there are.</summary>
        public const int LandingWaitTicks = 8640;

        // The fleet is asked of Transport for the wave and the wave waits until it is made; the wave is cut to the seats left
        // once those promised to other waves are taken off. Other modes are always ready.
        private bool ReadyFleet(in AiContext context, AttackMode mode, ref int count)
        {
            if (!IsVehicle(mode))
            {
                return true;
            }

            if (!(_ai.Ports.Fleet is IFleetPlanner transport))
            {
                return false;
            }

            transport.RequestFleet(mode, count, context.Tick + context.Clock.Ticks(TransportModule.RequestTicks));
            // Ready with the whole fleet asked for, or once it seats a smallest band (balloons carry one each: waiting for
            // all of them kept island waves at home).
            int band = context.Parameters.Get(_ai.MilitaryParameters.BandSizeMin);
            int fleet = transport.Fleet(context, mode);
            int per = transport.PeoplePer(context, mode);
            if (fleet == 0 || (fleet < transport.Target(context, mode) && (long)fleet * per < band))
            {
                return false;
            }

            int seats = Math.Min(fleet * per, transport.FreeSeats(context, mode) - SeatsPromised(context, mode));
            long due = Math.Max(_nextWave, context.Parameters.Get(_ai.MilitaryParameters.FirstAttackAfter));
            if (fleet < transport.Target(context, mode) && seats < Math.Min(count, LandingCrew) && context.Tick - due < context.Clock.Ticks(LandingWaitTicks))
            {
                return false; // more of the fleet is on its way: everybody lands together
            }

            count = Math.Min(count, seats);
            return count >= Math.Min(SmallestCrew, band);
        }

        // The shaman crosses with the wave, in the seat of its last member when it is a band: nobody else can follow it (she is let go
        // once ashore, SquadRunner, and empties her charges there). False when she is hurt, busy or cannot walk to the rally point.
        private bool TakesHer(in AiContext context, in Squad squad, int count, out EntityId shaman)
        {
            IWorldView view = context.View;
            shaman = view.ShamanLife.ShamanOf(context.Tribe);
            if (!IsVehicle(squad.Mode) || !squad.WithShaman || count <= SmallestCrew || shaman.IsNone || !view.Entities.Units.TryRead(shaman, out int slot))
            {
                return false;
            }

            ref readonly UnitData her = ref view.Entities.Units.Read(slot);
            return LifeMachine.CanTakeOrders(in her) && !her.InVehicle && !CastTaskHandler.IsCasting(in her) && !CastTaskHandler.IsHurt(in her, context)
                && ShamanModule.CanTakeForCast(context, shaman, true, out _) && SquadRunner.CanWalk(context, her.Transform.Position, squad.Rally);
        }

        // The members of the waves that gather or embark for a vehicle of the mode and are not aboard yet.
        private int SeatsPromised(in AiContext context, AttackMode mode)
        {
            SquadStore squads = _ai.Squads;
            Roster.OwnUnits units = _ai.Units;
            int promised = 0;
            for (int slot = 0; slot < SquadStore.Capacity; slot++)
            {
                if (!squads.IsUsed(slot) || squads.At(slot).Mode != mode || (squads.At(slot).State != SquadState.Gather && squads.At(slot).State != SquadState.Embark))
                {
                    continue;
                }

                ClaimOwner wave = ClaimOwner.ForTask(squads.At(slot).Task);
                for (int i = 0; i < units.Count; i++)
                {
                    if (units.At(i).Place != Roster.OwnUnitPlace.InVehicle && context.Claims.OwnerOf(units.At(i).Id) == wave)
                    {
                        promised++;
                    }
                }
            }

            return promised;
        }

        private static bool IsVehicle(AttackMode mode) => mode == AttackMode.Boat || mode == AttackMode.Balloon;

        // A balloon lets nobody off over a building: the wave lands on open ground by its target; with none there, the known
        // building of that enemy nearest to it that has some becomes the target.
        private static void LandBalloons(in AiContext context, ref Squad squad)
        {
            if (LandingGround.TryFind(context, squad.Enemy, squad.Target, squad.Home, out squad.Landing))
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            WorldCoord wanted = squad.Target;
            long nearest = long.MaxValue;
            var known = new KnownEnemyCursor(context.Knowledge, context.View, squad.Enemy, EntityKind.Building);
            while (known.MoveNext())
            {
                long away = metrics.DistanceUnits(wanted, known.Current.Position);
                if (away < nearest && LandingGround.TryFind(context, squad.Enemy, known.Current.Position, squad.Home, out WorldCoord landing))
                {
                    nearest = away;
                    squad.Landing = landing;
                    squad.Target = known.Current.Position;
                    squad.TargetEntity = known.Current.Id;
                }
            }
        }

        // The defence radius's edge towards the target, pulled back towards the base onto walkable land the base is joined to
        // (a rally point in the sea had the late members clicked there every think; on the next island nobody got there at
        // all); the base itself when none is, or when the target is closer.
        private static WorldCoord RallyPoint(in AiContext context, BaseLayout layout, WorldCoord target)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            WorldCoord home = HomeLand.Point(context, layout);
            long distance = metrics.DistanceUnits(layout.Centre, target);
            long radius = (long)layout.DefenceRadius * MapMetrics.UnitsPerCell;
            if (distance <= radius)
            {
                return home;
            }

            WorldOffset offset = metrics.Offset(layout.Centre, target);
            for (long reach = radius; reach > 0; reach -= RallyStepCells * MapMetrics.UnitsPerCell)
            {
                WorldCoord at = metrics.Wrap(layout.Centre + WorldOffset.FromRaw((int)(offset.RawX * reach / distance), (int)(offset.RawZ * reach / distance)));
                if (WalkableLand.TrySnap(context.View, at, RallySnapCells, out WorldCoord rally) && SquadRunner.CanWalk(context, home, rally))
                {
                    return rally;
                }
            }

            return home;
        }
    }
}
