using System.Collections.Generic;
using Populous.Data.Definitions;
using QFSW.QC;

namespace Populous.DevConsole.Suggestions
{
    /// <summary>
    /// Suggests the definition ids of the loaded game definitions for arguments marked with <see cref="DefinitionIdsAttribute"/>.
    /// Quantum Console creates suggestors by reflection, so they cannot be given dependencies: the definitions are read from
    /// the <see cref="Entities.EntityConsoleCommands"/> the composition root registered for the match (none: no suggestions).
    /// </summary>
    public sealed class DefinitionIdSuggestor : IQcSuggestor
    {
        /// <inheritdoc />
        public IEnumerable<IQcSuggestion> GetSuggestions(SuggestionContext context, SuggestorOptions options)
        {
            GameDefinitions definitions = RegisteredDefinitions();
            if (definitions == null || !context.HasTag<DefinitionIdsTag>())
            {
                yield break;
            }

            switch (context.GetTag<DefinitionIdsTag>().Kind)
            {
                case "unit":
                    foreach (UnitDefinition unit in definitions.Units)
                    {
                        yield return new RawSuggestion(unit.Id, true);
                    }

                    break;
                case "vehicle":
                    foreach (VehicleDefinition vehicle in definitions.Vehicles)
                    {
                        yield return new RawSuggestion(vehicle.Id, true);
                    }

                    break;
                case "building":
                    foreach (BuildingDefinition building in definitions.Buildings)
                    {
                        yield return new RawSuggestion(building.Id, true);
                    }

                    break;
                case "scenery":
                    foreach (SceneryDefinition item in definitions.Scenery)
                    {
                        yield return new RawSuggestion(item.Id, true);
                    }

                    break;
            }
        }

        private static GameDefinitions RegisteredDefinitions()
        {
            foreach (Entities.EntityConsoleCommands commands in QuantumRegistry.GetRegistryContents<Entities.EntityConsoleCommands>())
            {
                if (commands.Definitions != null)
                {
                    return commands.Definitions;
                }
            }

            return null;
        }
    }
}
