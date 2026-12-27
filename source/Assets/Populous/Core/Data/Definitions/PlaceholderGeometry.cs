using System;
using Populous.Core.Spatial;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Definitions without the shapes of the original's models (plan F18.5.8, D9), as the shareable build ships them: the player's
    /// pack gives the real ones (<see cref="GameDefinitions.WithGeometryOf"/>). A building must have a footprint, so each gets one cell.
    /// </summary>
    public static class PlaceholderGeometry
    {
        /// <summary>The one-cell footprint.</summary>
        public static FootprintShape Shape { get; } = new FootprintShape(1, 1, new CellCoord(0, 0), default, default, default,
            Array.Empty<FootprintPoint>(), new[] { FootprintCellFlags.Body });

        /// <summary><paramref name="definitions"/> with every footprint, model face and attach point replaced by a placeholder.</summary>
        public static GameDefinitions Strip(GameDefinitions definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            var footprints = new FootprintDefinition[definitions.Footprints.Count];
            for (int i = 0; i < footprints.Length; i++)
            {
                footprints[i] = new FootprintDefinition(definitions.Footprints[i].Id, new[] { Shape });
            }

            var buildings = new BuildingDefinition[definitions.Buildings.Count];
            for (int i = 0; i < buildings.Length; i++)
            {
                buildings[i] = Bare(definitions.Buildings[i]);
            }

            return definitions.WithGeometryOf(new GameDefinitions(definitions.TimeBase, definitions.Rules, Array.Empty<UnitDefinition>(), buildings,
                Array.Empty<SpellDefinition>(), Array.Empty<SceneryDefinition>(), footprints: footprints));
        }

        /// <summary>True when <paramref name="definitions"/> hold no shape of the original.</summary>
        public static bool IsStripped(GameDefinitions definitions)
        {
            foreach (FootprintDefinition footprint in definitions.Footprints)
            {
                if (footprint.Shapes.Count != 1 || !footprint.Shapes[0].Equals(Shape))
                {
                    return false;
                }
            }

            foreach (BuildingDefinition building in definitions.Buildings)
            {
                if (building.Faces.Count != 0 || building.AttachOffsets.Count != 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static BuildingDefinition Bare(BuildingDefinition building) => new BuildingDefinition(building.Id, new BuildingDefinitionValues
        {
            Footprint = building.Footprint,
            Roles = building.Roles,
            Trains = building.Trains,
            Makes = building.Makes,
            UpgradeTo = building.UpgradeTo,
        });
    }
}
