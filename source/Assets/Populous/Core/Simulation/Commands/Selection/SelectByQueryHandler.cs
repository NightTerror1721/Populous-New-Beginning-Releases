using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Pieces;
using Populous.Simulation.Selection;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>Applies <see cref="SelectByQueryCommand"/> (plan F13.4). Grows its id buffer only when the tribe grows.</summary>
    public sealed class SelectByQueryHandler : CommandHandler<SelectByQueryCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "selection.query";

        private EntityId[] _ids = new EntityId[64];

        /// <inheritdoc/>
        public override string Name => CommandName;

        /// <inheritdoc/>
        protected override CommandRejectReason Validate(in SelectByQueryCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out _))
            {
                return CommandRejectReason.NotAllowed;
            }

            int units = context.World.Definitions.UnitCount;
            int buckets = (int)FollowerBucket.FirstVehicle + context.World.Definitions.VehicleCount;
            bool typeOk = command.Type == SelectByQueryCommand.AnyType || (command.Type >= 0 && command.Type < units);
            return !typeOk || command.Bucket < SelectByQueryCommand.AnyBucket || command.Bucket >= buckets || command.Limit < 0 || command.Mode > SelectionMode.Add
                ? CommandRejectReason.InvalidArguments
                : CommandRejectReason.None;
        }

        /// <inheritdoc/>
        protected override void Apply(in SelectByQueryCommand command, in CommandContext context)
        {
            World world = context.World;
            TribeId tribe = context.Origin.Tribe;
            int found = Collect(world, tribe, in command, preferUnselected: command.Limit > 0);
            if (found == 0 && command.Limit > 0)
            {
                found = Collect(world, tribe, in command, preferUnselected: false);
            }

            world.Selection.SelectListed(tribe, new ReadOnlySpan<EntityId>(_ids, 0, found), command.Mode, inside: true);
        }

        private int Collect(World world, TribeId tribe, in SelectByQueryCommand command, bool preferUnselected)
        {
            EntityRegistry entities = world.Entities;
            EntityPool<UnitData> units = entities.Units;
            PieceContent content = entities.Definitions.Content;
            var area = command.Local ? new FollowerRadius(world.Map.Metrics, command.Centre) : null;
            int limit = command.Limit > 0 ? command.Limit : int.MaxValue;
            int found = 0;
            for (int slot = 0; slot < units.HighWater && found < limit; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.ReadAtSlot(slot);
                // Any type = the followers (population weight > 0); a named type is taken as asked (the shaman's portrait).
                if (unit.Owner != tribe
                    || (command.Type == SelectByQueryCommand.AnyType ? entities.Definitions.Unit(unit.Definition).PopulationWeight <= 0
                        : unit.Definition.Value != command.Type)
                    || (content != null && content.IsSoul(in unit)) || (preferUnselected && unit.Selected)
                    || (area != null && !area.Contains(unit.Transform.Position)))
                {
                    continue;
                }

                bool inBucket = command.Bucket == SelectByQueryCommand.AnyBucket
                    || (command.Bucket == (int)FollowerBucket.Selected ? unit.Selected
                        : FollowerCensus.BucketOf(entities, in unit, world.OrderQueues.Count(slot) > 0) == command.Bucket);
                EntityId id = units.IdAt(slot);
                if (!inBucket || !world.Selection.IsListSelectable(id, tribe))
                {
                    continue;
                }

                if (found == _ids.Length)
                {
                    Array.Resize(ref _ids, _ids.Length * 2);
                }

                _ids[found++] = id;
            }

            return found;
        }
    }
}
