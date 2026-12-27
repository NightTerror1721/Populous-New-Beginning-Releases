using System;
using Populous.Simulation.Entities;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The work of each building definition, picked once from its roles: <c>garrison</c> → <see cref="GarrisonWork"/>,
    /// <c>housing</c> or <c>sprog</c> → <see cref="HousingWork"/>, <c>training</c> with a <c>trains</c> type →
    /// <see cref="TrainingWork"/> (plan F11.6), <c>vehicles</c> with a <c>makes</c> vehicle → <see cref="VehicleWork"/> (plan
    /// F12.1.5); any other building (the prison) has none yet and holds nobody, so a brave sent into it is refused instead of
    /// waiting inside forever. A mod gives a building a work through its roles.
    /// </summary>
    public sealed class BuildingWorks
    {
        private readonly IBuildingWork[] _byDefinition;

        /// <summary>The works of <paramref name="definitions"/>' buildings.</summary>
        public BuildingWorks(MatchDefinitions definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            var housing = new HousingWork(definitions);
            var garrison = new GarrisonWork();
            Training = new TrainingWork(definitions);
            Vehicles = new VehicleWork(definitions);
            _byDefinition = new IBuildingWork[definitions.BuildingCount];
            for (int i = 0; i < _byDefinition.Length; i++)
            {
                BuildingStats stats = definitions.Building(DefinitionIndex.FromInt(i));
                if (stats.Room <= 0)
                {
                    continue;
                }

                if (stats.Has(BuildingRoles.Garrison))
                {
                    _byDefinition[i] = garrison;
                }
                else if (stats.Has(BuildingRoles.Housing) || stats.Has(BuildingRoles.Sprog))
                {
                    _byDefinition[i] = housing;
                }
                else if (stats.Has(BuildingRoles.Training) && Training.TryProduced(DefinitionIndex.FromInt(i), out _))
                {
                    _byDefinition[i] = Training;
                }
                else if (stats.Has(BuildingRoles.Vehicles) && Vehicles.TryMakes(DefinitionIndex.FromInt(i), out _))
                {
                    _byDefinition[i] = Vehicles;
                }
            }
        }

        /// <summary>The vehicle work (what each vehicle hut makes; plan F12.1.5).</summary>
        public VehicleWork Vehicles { get; }

        /// <summary>The training work (what each training building makes).</summary>
        public TrainingWork Training { get; }

        /// <summary>The work of <paramref name="definition"/>, or null (it holds nobody).</summary>
        public IBuildingWork Of(DefinitionIndex definition) =>
            definition.Value < _byDefinition.Length ? _byDefinition[definition.Value] : null;
    }
}
