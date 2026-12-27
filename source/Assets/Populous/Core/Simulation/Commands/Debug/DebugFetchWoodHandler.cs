using System;
using Populous.Core.Identity;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>
    /// Applies <see cref="DebugFetchWoodCommand"/> (cheat, plan F8.5): each selected unit of the acting tribe that can carry
    /// wood drops its orders and starts <c>fetch-wood</c> for the consumer (what F9.4's build order will do).
    /// </summary>
    public sealed class DebugFetchWoodHandler : CommandHandler<DebugFetchWoodCommand>
    {
        /// <summary>The command's name.</summary>
        public const string CommandName = "debug.fetch-wood";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugFetchWoodCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if (!context.World.WoodConsumers.TryGetInfo(command.Consumer, out _))
            {
                return CommandRejectReason.WrongTarget;
            }

            return OrderSubjects.Count(context.World, tribe, OrderSubject.Selection, ReadOnlySpan<EntityId>.Empty) > 0
                ? CommandRejectReason.None
                : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in DebugFetchWoodCommand command, in CommandContext context)
        {
            var start = new Starter(context.World, command.Consumer, context.Tick, context.Events);
            OrderSubjects.ForEach(context.World, context.Origin.Tribe, OrderSubject.Selection, ReadOnlySpan<EntityId>.Empty, ref start);
        }

        private struct Starter : IOrderUnitVisitor
        {
            private readonly World _world;
            private readonly EntityId _consumer;
            private readonly long _tick;
            private readonly Events.ISimEventWriter _events;

            public Starter(World world, EntityId consumer, long tick, Events.ISimEventWriter events)
            {
                _world = world;
                _consumer = consumer;
                _tick = tick;
                _events = events;
            }

            public void Visit(EntityId id, ref UnitData unit)
            {
                if (_world.Definitions.Unit(unit.Definition).WoodCarry <= 0)
                {
                    return;
                }

                _world.OrderQueues.Clear(id.Index);
                ActivityContext c = ActivityContext.For(_world, id, _tick, _events);
                ActivityMachine.Change(in c, ref unit, ActivityKinds.FetchWood, OrderHandle.None, ActivityExit.Replaced);
                FetchWoodActivity.Start(in c, ref unit, _consumer);
            }
        }
    }
}
