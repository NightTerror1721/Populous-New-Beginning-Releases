using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Pieces;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Spells
{
    /// <summary>Handles <see cref="CastSpellCommand"/>.</summary>
    public sealed class CastSpellHandler : CommandHandler<CastSpellCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "spell.cast";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in CastSpellCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if ((command.Flags & ~CastFlags.ApproachOnly) != CastFlags.None && !context.CheatsAllowed)
            {
                return CommandRejectReason.NotAllowed;
            }

            World world = context.World;
            if ((uint)command.Spell >= (uint)world.Definitions.Source.Spells.Count)
            {
                return CommandRejectReason.InvalidArguments;
            }

            if ((command.Flags & CastFlags.Free) == 0 && world.SpellCharging.CanPay(tribe, command.Spell) != CastRefusal.None)
            {
                return CommandRejectReason.NotAllowed;
            }

            EntityId shaman = (command.Flags & CastFlags.FromSky) == 0 ? world.ShamanLife.ShamanOf(tribe) : EntityId.None;
            if (Casting.RefusesTarget(world, command.Spell, shaman, command.Target) != CastRefusal.None)
            {
                return CommandRejectReason.WrongTarget;
            }

            if ((command.Flags & CastFlags.FromSky) == 0 && (!Visibility.VisibilityGate.MayTarget(world, tribe, command.Target)
                || !Visibility.VisibilityGate.MayTarget(world, tribe, command.TargetEntity)))
            {
                return CommandRejectReason.NotVisible; // plan F13.12 A.5: no casting into the fog
            }

            return (command.Flags & CastFlags.FromSky) == 0 && shaman.IsNone ? CommandRejectReason.WrongTarget : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in CastSpellCommand command, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            WorldCoord target = world.Map.Metrics.Wrap(command.Target);
            if ((command.Flags & CastFlags.FromSky) != 0)
            {
                if (Casting.Launch(world, tribe, command.Spell, EntityId.None, target, command.TargetEntity, (command.Flags & CastFlags.Free) != 0))
                {
                    world.Events?.Emit(Casting.VoiceEvent(world.Tick, tribe, command.Spell, EntityId.None));
                }

                return;
            }

            EntityId shaman = world.ShamanLife.ShamanOf(tribe);
            if (!world.Entities.Units.IsAlive(shaman) || world.Entities.Units.IsDestroyRequested(shaman))
            {
                return;
            }

            bool approachOnly = (command.Flags & CastFlags.ApproachOnly) != 0;
            OrderFlags flags = approachOnly ? OrderFlags.ApproachOnly : OrderFlags.Interrupt;
            var record = OrderRecord.Create(OrderKind.Cast, flags, tribe, target, command.TargetEntity, context.Tick);
            record.Distribution = Casting.OrderValueOf(command.Spell);
            OrderHandle order = world.Orders.Create(record);
            if (approachOnly)
            {
                // Only a walk into range: an ordinary order that replaces hers, as before.
                OrderIssue.Issue(world, tribe, OrderSubject.Listed, new ReadOnlySpan<EntityId>(new[] { shaman }), order, OrderFlags.None, context.Tick, context.Events);
            }
            else
            {
                Interrupt(world, shaman, order, context.Tick, context.Events);
            }

            world.Orders.ReleaseIfUnreferenced(order);
        }

        /// <summary>
        /// Puts the cast in front of the shaman's orders: the original action 0x6e only sets her state to 38 and leaves her
        /// command list alone, and state 38 ends in her default state, which runs the current command again: a walk under way
        /// goes on after the cast. A cast already under way is replaced (0x6e overwrites state 38).
        /// </summary>
        internal static void Interrupt(World world, EntityId shaman, OrderHandle order, long tick, ISimEventWriter events)
        {
            ref UnitData unit = ref world.Entities.Units.Get(shaman);
            OrderQueues queues = world.OrderQueues;
            OrderHandle current = queues.Current(shaman.Index);
            if (!current.IsNone && world.Orders.Get(current).Kind == OrderKind.Cast)
            {
                queues.CompleteCurrent(shaman.Index);
            }

            queues.PushFront(shaman.Index, order);
            if (unit.InBuilding && !Behaviours.Activities.CastActivity.CastsFromInside(world, shaman, in unit))
            {
                HutOccupancy.Leave(world, shaman, tick, events); // out of range from her building: she comes out and walks
            }

            if (OrderIssue.RunsNoCommand(unit.Activity.Kind))
            {
                return; // states 41 / 42 and 2 run no command; the cast starts when the state ends (as OrderIssue.IssueOne)
            }

            ActivityContext c = ActivityContext.For(world, shaman, tick, events ?? NullEventWriter.Instance);
            if (ActivityMachine.Change(in c, ref unit, ActivitySelector.ForUnitOrder(in unit, OrderKind.Cast), order, ActivityExit.Replaced))
            {
                Behaviours.Activities.CastActivity.StartOrderedInRange(in c, ref unit);
            }
        }
    }
}
