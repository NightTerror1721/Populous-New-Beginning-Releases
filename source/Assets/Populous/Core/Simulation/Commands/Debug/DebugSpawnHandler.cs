using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Applies <see cref="DebugSpawnCommand"/> (cheat): the entity stands on the ground (vessels at sea level).</summary>
    public sealed class DebugSpawnHandler : CommandHandler<DebugSpawnCommand>
    {
        /// <summary>The command's name.</summary>
        public const string CommandName = "debug.spawn";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugSpawnCommand command, in CommandContext context)
        {
            if (command.Tribe < 0 || command.Tribe > TribeId.MaxTribes)
            {
                return CommandRejectReason.InvalidArguments;
            }

            MatchDefinitions definitions = context.World.Entities.Definitions;
            int count = command.Kind switch
            {
                EntityKind.Unit => definitions.UnitCount,
                EntityKind.Vehicle => definitions.VehicleCount,
                EntityKind.Building => definitions.BuildingCount,
                EntityKind.Scenery => definitions.SceneryCount,
                _ => 0,
            };
            return command.Definition.Value < count ? CommandRejectReason.None : CommandRejectReason.InvalidArguments;
        }

        /// <inheritdoc />
        protected override void Apply(in DebugSpawnCommand command, in CommandContext context)
        {
            EntityRegistry entities = context.World.Entities;
            TribeId owner = TribeId.FromRaw(command.Tribe);
            int altitude = new TerrainSampler(context.World.Map).HeightAt(command.Position);
            switch (command.Kind)
            {
                case EntityKind.Unit:
                    entities.TryCreateUnit(command.Definition, owner, command.Position, Angle.Zero, altitude, context.Tick, out _);
                    break;
                case EntityKind.Vehicle:
                    bool sea = entities.Definitions.Vehicle(command.Definition).Movement.Profile.Height == HeightMode.SeaSurface;
                    entities.TryCreateVehicle(command.Definition, owner, command.Position, Angle.Zero, sea ? 0 : altitude, out _);
                    break;
                case EntityKind.Building:
                    entities.TryCreateBuilding(command.Definition, owner, command.Position, Angle.Zero, altitude, 0, out _);
                    break;
                case EntityKind.Scenery:
                    WorldCoord place = entities.SceneryPlace(command.Definition, command.Position);
                    int ground = new TerrainSampler(context.World.Map).HeightAt(place);
                    entities.TryCreateScenery(command.Definition, owner, place, Angle.Zero, ground, 0, out _);
                    break;
            }
        }
    }
}