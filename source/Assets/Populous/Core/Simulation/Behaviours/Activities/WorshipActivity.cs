using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Navigation;
using Populous.Simulation.Worship;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// Worship at a site (order <c>Worship</c>): take a free, reachable pray position in front of the site (from the site's
    /// next position on), walk there, face the site, then pray (the pray clip) and rest (stand) in turns while the order lasts.
    /// Counted at the site while praying or resting. A site only shamans may worship refuses the others. The order ends when
    /// the site goes.
    /// <para>
    /// The vault of knowledge: she prays in front of its door until its trigger is met (the trigger then waits,
    /// <see cref="Triggers.TriggerTable.HeldBySite"/>); the door opens (<c>doorTurns</c>), she goes in, the trigger fires
    /// <c>fireTurns</c> later, she comes out <c>outTurns</c> after that, the door closes and the vault starts to sink
    /// (<see cref="SiteMotion.SinkVault"/>), and she walks <c>leaveUnits</c> off its front. Broken off, the vault sinks too.
    /// </para>
    /// </summary>
    public sealed class WorshipActivity : IUnitActivityHandler
    {
        /// <summary>Walking to the pray position (<see cref="UnitActivity.SubTimer"/> = its number, <see cref="UnitActivity.Point"/> = where, <see cref="UnitActivity.Timer"/> 1 = it was free).</summary>
        public const byte WalkStep = 0;

        /// <summary>Praying; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte PrayStep = 2;

        /// <summary>Resting between prayers; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte RestStep = 3;

        /// <summary>The vault: its door opens; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte DoorStep = 4;

        /// <summary>The vault: she walks in through the open door, straight to its inner point.</summary>
        public const byte WalkInStep = 5;

        /// <summary>The vault: she is inside until the trigger fires; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte InsideStep = 6;

        /// <summary>The vault: fired, she stays in; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte OutStep = 7;

        /// <summary>The vault: she walks back out, straight to where she prayed (substate 7).</summary>
        public const byte WalkOutStep = 8;

        /// <summary>The vault: its door closes in front of her; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte CloseStep = 9;

        /// <summary>The vault: she walks off its front.</summary>
        public const byte LeaveStep = 10;

        /// <summary>The walk failed or the person may not worship here.</summary>
        public const byte FailedStep = 255;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Worship;

        /// <summary>
        /// True while <paramref name="unit"/> is in the vault's sealed part (walking in, inside, walking out, until the door
        /// has closed): not selectable, as the original deselects her every turn. While the door opens she can still be
        /// ordered.
        /// </summary>
        public static bool IsSealed(in UnitData unit) =>
            unit.Activity.Kind == ActivityKinds.Worship && unit.Activity.Other.Kind == EntityKind.Building
            && unit.Activity.Step >= WalkInStep && unit.Activity.Step <= CloseStep;

        /// <summary>The site <paramref name="unit"/> counts at (praying or resting there), or none.</summary>
        public static EntityId CountsAt(in UnitData unit) =>
            unit.Activity.Kind == ActivityKinds.Worship && (unit.Activity.Step == PrayStep || unit.Activity.Step == RestStep)
                ? unit.Activity.Other
                : EntityId.None;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            a.Other = world.Orders.Get(a.Order).Target;
            WorshipSiteDefinition site = WorshipCommand.IsOpen(world, a.Other) ? WorshipSites.DefinitionOf(world, a.Other) : null;
            if (site == null || (site.IsShamanOnly && world.Definitions.Unit(unit.Definition).Role != UnitRole.Shaman))
            {
                a.Step = FailedStep;
                return;
            }

            if (WorshipSites.IsVault(world, a.Other))
            {
                // She prays in front of the door (Krampus's 1.5 capture; the original walks onto the vault's centre cell).
                a.SubTimer = 0;
                a.Point = Buildings.HutOccupancy.FrontCell(world, a.Other);
                a.Step = MovementOrders.Begin(world, context.Id, a.Point, context.Tick) ? WalkStep : FailedStep;
                return;
            }

            if (!TakeSlot(in context, ref unit, site))
            {
                a.Step = FailedStep; // none reachable from the site's next position on
            }
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            bool vault = a.Other.Kind == EntityKind.Building;
            if (a.Step == FailedStep || !WorshipCommand.IsSite(world, a.Other) || (!vault && !WorshipCommand.IsOpen(world, a.Other)))
            {
                // A spent site (its last use given) or one going down: its worshippers stop at once; a shaman in the vault goes
                // on with its sequence.
                return ActivityResult.Failed;
            }

            WorshipSiteDefinition site = WorshipSites.DefinitionOf(world, a.Other);
            if (vault && a.Step != WalkStep)
            {
                return VaultTurn(in context, ref unit, site);
            }

            switch (a.Step)
            {
                case WalkStep:
                    if (unit.Movement.IsMoving && !world.Map.Metrics.IsWithinUnits(unit.Transform.Position, a.Point, site.ArriveUnits))
                    {
                        return ActivityResult.Continue;
                    }

                    if (!world.Map.Metrics.IsWithinUnits(unit.Transform.Position, a.Point, site.StopShortUnits))
                    {
                        return ActivityResult.Failed;
                    }

                    MovementOrders.Stop(world, context.Id, context.Tick);
                    if (!vault && a.Timer != 0 && IsTaken(world, a.Point, context.Id))
                    {
                        // Free when it picked it, but someone stands on it now: it picks again from the site's next position. A
                        // position picked as taken (all were) it shares.
                        return TakeSlot(in context, ref unit, site) ? ActivityResult.Continue : ActivityResult.Failed;
                    }

                    if (unit.Transform.Position != a.Point)
                    {
                        world.Entities.MoveUnit(context.Id, a.Point, new Terrain.TerrainSampler(world.Map).HeightAt(a.Point), unit.Transform.Heading,
                            context.Tick);
                    }

                    IdleMoves.FaceTowards(in context, in unit, world.EffectServices.PositionOf(a.Other, a.Point), 4);
                    Pray(ref unit, site, context.Tick);
                    break;
                case PrayStep:
                    if (world.Definitions.Unit(unit.Definition).Role != UnitRole.Shaman)
                    {
                        // Each turn, not the shaman, 0x52 while silent (the recipe).
                        Units.PersonSoundCues.Emit(world, world.Definitions.Content.PersonSounds.HeadPray, context.Id);
                    }

                    if (a.Timer > 0 && --a.Timer > 0)
                    {
                        break;
                    }

                    // Substate 3: the pray clip stops on its first frame (arms down, frame 0) for 8 + rand 16 turns.
                    a.Step = RestStep;
                    a.Timer = (ushort)(site.RestTurns + world.Rng.NextInt(site.RestRandom));
                    UnitPoses.Set(ref unit, UnitPose.PrayResting, context.Tick);
                    break;
                case RestStep:
                    if (a.Timer > 0 && --a.Timer > 0)
                    {
                        break;
                    }

                    if (a.Point != PositionOf(world, site, a.Other, a.SubTimer))
                    {
                        // Its position is elsewhere since it knelt (a save from before the sites were centred): it goes to one of
                        // today's.
                        UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
                        return TakeSlot(in context, ref unit, site) ? ActivityResult.Continue : ActivityResult.Failed;
                    }

                    Pray(ref unit, site, context.Tick);
                    break;
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            if (a.Other.Kind == EntityKind.Building && a.Step >= DoorStep && a.Step != FailedStep)
            {
                // Broken off while in the vault: her straight walk in or out stops where she is (the next activity's own walk
                // starts in the vault's body and goes by its door first), and the vault sinks.
                if (reason != ActivityExit.Destroyed && a.Step >= WalkInStep && a.Step <= WalkOutStep)
                {
                    MovementOrders.Stop(world, context.Id, context.Tick);
                }

                // The vault sinks only once its trigger has fired; broken off before, the door closes and the vault stays, its
                // trigger still met, waiting for a shaman to pray again.
                int trigger = world.SiteBindings.TriggerOf(a.Other);
                if (trigger >= 0 && world.Entities.Buildings.IsAlive(a.Other))
                {
                    if (a.Step >= OutStep || world.Triggers.State(trigger).Spent)
                    {
                        SiteMotion.SinkVault(world, trigger, context.Tick);
                    }
                    else
                    {
                        world.SiteBindings.Runtime(trigger).Door = SiteDoor.Shut;
                        context.Events?.Emit(new SimEvent(context.Tick, SiteEvents.Door, trigger, 0, WorshipSites.DefinitionOf(world, a.Other).DoorTurns, 0));
                    }
                }
            }

            if ((unit.Pose == UnitPose.Praying || unit.Pose == UnitPose.PrayResting) && reason != ActivityExit.Destroyed)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            }
        }

        // The vault's sequence after the walk.
        private static ActivityResult VaultTurn(in ActivityContext context, ref UnitData unit, WorshipSiteDefinition site)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            int trigger = world.SiteBindings.TriggerOf(a.Other);
            switch (a.Step)
            {
                case PrayStep:
                    if (world.Triggers.IsHeld(trigger))
                    {
                        a.Step = DoorStep;
                        a.Timer = (ushort)System.Math.Max(1, site.DoorTurns);
                        world.SiteBindings.Runtime(trigger).Door = SiteDoor.Open;
                        context.Events?.Emit(new SimEvent(context.Tick, SiteEvents.Door, trigger, 1, site.DoorTurns, (long)a.Other.Raw)); // 0x9f, substate 3
                    }

                    return ActivityResult.Continue;
                case DoorStep:
                    if (--a.Timer > 0)
                    {
                        return ActivityResult.Continue;
                    }

                    // In through the door, walking; from here she takes no orders and cannot be picked (substates 4 … 8).
                    world.Selection.Deselect(ref unit);
                    a.Step = WalkInStep;
                    a.Point = EnterBuildingActivity.WalkInPoint(world, a.Other);
                    return MovementOrders.BeginStraight(world, context.Id, a.Point, context.Tick) ? ActivityResult.Continue : ActivityResult.Failed;
                case WalkInStep:
                    world.Selection.Deselect(ref unit);
                    if (unit.Movement.IsMoving && !world.Map.Metrics.IsWithinUnits(unit.Transform.Position, a.Point, site.ArriveUnits))
                    {
                        return ActivityResult.Continue;
                    }

                    MovementOrders.Stop(world, context.Id, context.Tick);
                    a.Step = InsideStep;
                    a.Timer = (ushort)System.Math.Max(1, site.FireTurns);
                    return ActivityResult.Continue;
                case InsideStep:
                    if (--a.Timer > 0)
                    {
                        return ActivityResult.Continue;
                    }

                    world.Triggers.Release(trigger);
                    a.Step = OutStep;
                    a.Timer = (ushort)System.Math.Max(1, site.OutTurns);
                    return ActivityResult.Continue;
                case OutStep:
                    if (--a.Timer > 0)
                    {
                        return ActivityResult.Continue;
                    }

                    // Back out the way she came, walking.
                    a.Step = WalkOutStep;
                    a.Point = Buildings.HutOccupancy.FrontCell(world, a.Other);
                    return MovementOrders.BeginStraight(world, context.Id, a.Point, context.Tick) ? ActivityResult.Continue : ActivityResult.Failed;
                case WalkOutStep:
                    world.Selection.Deselect(ref unit);
                    if (unit.Movement.IsMoving && !world.Map.Metrics.IsWithinUnits(unit.Transform.Position, a.Point, site.ArriveUnits))
                    {
                        return ActivityResult.Continue;
                    }

                    // Out, she stops; the door closes (substate 8) and the vault starts to sink.
                    MovementOrders.Stop(world, context.Id, context.Tick);
                    a.Step = CloseStep;
                    a.Timer = (ushort)System.Math.Max(1, site.DoorTurns);
                    context.Events?.Emit(new SimEvent(context.Tick, SiteEvents.Door, trigger, 0, site.DoorTurns, (long)a.Other.Raw)); // 0x9f, substate 8
                    SiteMotion.SinkVault(world, trigger, context.Tick);
                    return ActivityResult.Continue;
                case CloseStep:
                    world.Selection.Deselect(ref unit);
                    if (--a.Timer > 0)
                    {
                        return ActivityResult.Continue;
                    }

                    a.Step = LeaveStep;
                    a.Point = LeavePoint(world, a.Other, site.LeaveUnits);
                    return MovementOrders.Begin(world, context.Id, a.Point, context.Tick) ? ActivityResult.Continue : ActivityResult.Done;
                case LeaveStep:
                    return unit.Movement.IsMoving ? ActivityResult.Continue : ActivityResult.Done;
                default:
                    return ActivityResult.Failed;
            }
        }

        // leaveUnits from the vault's centre through its door (in the original: the centre point moved along heading + 0x400).
        private static WorldCoord LeavePoint(World world, EntityId vault, int units)
        {
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord centre = world.Entities.Buildings.Get(vault).Transform.Position;
            WorldCoord front = Buildings.HutOccupancy.FrontCell(world, vault);
            WorldOffset way = metrics.Offset(centre, front);
            long length = System.Math.Max(1L, Populous.Core.Mathematics.IntMath.Sqrt((ulong)way.LengthSquaredRaw()));
            return metrics.Wrap(centre + WorldOffset.FromUnits((int)(way.RawX * (long)units / length), (int)(way.RawZ * (long)units / length)));
        }

        private static void Pray(ref UnitData unit, WorshipSiteDefinition site, long tick)
        {
            unit.Activity.Step = PrayStep;
            unit.Activity.Timer = (ushort)System.Math.Max(1, site.PrayTurns);
            UnitPoses.Set(ref unit, UnitPose.Praying, tick);
        }

        // Picks a position and walks to it; Timer keeps whether it was free. False when none is reachable.
        private static bool TakeSlot(in ActivityContext context, ref UnitData unit, WorshipSiteDefinition site)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            int slot = PickSlot(world, site, a.Other, unit.Transform.Position, context.Id, out bool free);
            if (slot < 0)
            {
                return false;
            }

            a.SubTimer = (ushort)slot;
            a.Point = PositionOf(world, site, a.Other, slot);
            a.Timer = (ushort)(free ? 1 : 0);
            a.Step = WalkStep;
            if (unit.Transform.Position != a.Point
                && !MovementOrders.Begin(world, context.Id, a.Point, context.Tick, exact: true)) // to the point itself, not a waiting space
            {
                return false;
            }

            int trigger = world.SiteBindings.TriggerOf(a.Other);
            if (free && trigger >= 0)
            {
                ref SiteRuntime runtime = ref world.SiteBindings.Runtime(trigger);
                runtime.NextSlot = (slot + 1) % site.Slots; // only a free one moves it on
                runtime.SlotReset = site.SlotResetTurns; // back to 0 that many turns after the last pick
            }

            return true;
        }

        // The 1.5's pick: from the site's next position to the last, the first one nobody prays at that the person can reach
        // (free); a second pass from the same position takes any reachable one. −1 when none is (no wrap).
        private static int PickSlot(World world, WorshipSiteDefinition site, EntityId siteId, WorldCoord from, EntityId self, out bool free)
        {
            int slots = site.Slots;
            int trigger = world.SiteBindings.TriggerOf(siteId);
            int start = trigger >= 0 ? world.SiteBindings.Runtime(trigger).NextSlot % slots : 0;
            NavLayer land = world.Navigation[0];
            int fromNode = land.Grid.Metrics.NodeOf(from);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int slot = start; slot < slots; slot++)
                {
                    WorldCoord point = PositionOf(world, site, siteId, slot);
                    if ((pass == 0 && IsTaken(world, point, self)) || !land.Regions.AreConnected(fromNode, land.Grid.Metrics.NodeOf(point)))
                    {
                        continue;
                    }

                    free = pass == 0;
                    return slot;
                }
            }

            free = false;
            return -1;
        }

        // Pray position number slot of the site: the fan around its cell centre, in front of its face.
        private static WorldCoord PositionOf(World world, WorshipSiteDefinition site, EntityId siteId, int slot)
        {
            MapMetrics map = world.Map.Metrics;
            WorldCoord centre = map.CellCenter(map.CellOf(world.EffectServices.PositionOf(siteId, default)));
            Core.Mathematics.Angle heading = siteId.Kind == EntityKind.Scenery ? world.Entities.Scenery.Get(siteId).Transform.Heading
                : world.Entities.Buildings.Get(siteId).Transform.Heading;
            return PrayPositions.Of(site, centre, heading, slot, map);
        }

        private static bool IsTaken(World world, WorldCoord point, EntityId self)
        {
            Entities.EntityRegistry entities = world.Entities;
            MapMetrics map = world.Map.Metrics;
            for (int u = entities.UnitIndex.First(map.CellIndex(map.CellOf(point))); u >= 0; u = entities.UnitIndex.Next(u))
            {
                ref UnitData other = ref entities.Units.AtSlot(u);
                if (other.Transform.Position == point && !other.Movement.IsMoving && entities.Units.IdAt(u) != self)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
