using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Formats.Levels;

namespace Populous.Formats.Import
{
    /// <summary>
    /// The single source of truth of "original type and model → our concept" (the anti-corruption table of
    /// ARCHITECTURE §1). Ids come from <see cref="OriginalModels"/>; anything not in the table is unmapped and reported.
    /// </summary>
    public sealed class ObjectTranslationTable
    {
        /// <summary>Feature name of discoveries.</summary>
        public const string DiscoveryFeature = "discovery";

        /// <summary>Feature name of triggers.</summary>
        public const string TriggerFeature = "trigger";

        private readonly Dictionary<int, ObjectTranslation> _rows = new Dictionary<int, ObjectTranslation>();
        private readonly List<ObjectTranslation> _ordered = new List<ObjectTranslation>();

        /// <summary>Every row in the order it was added.</summary>
        public IReadOnlyList<ObjectTranslation> Rows => _ordered;

        /// <summary>The table for the shipped campaign.</summary>
        public static ObjectTranslationTable CreateDefault()
        {
            var table = new ObjectTranslationTable();
            for (int model = 1; model <= 8; model++)
            {
                table.Add(ObjectTranslation.Placement(OriginalObjectType.Person, (byte)model, EntityKind.Unit, OriginalModels.PersonId(model)));
                table.Add(ObjectTranslation.Placement(OriginalObjectType.Creature, (byte)model, EntityKind.Unit, OriginalModels.CreatureId(model)));
            }

            for (int model = 1; model <= OriginalModels.LastBuildingModel; model++)
            {
                string id = OriginalModels.BuildingId(model);
                table.Add(id == null
                    ? ObjectTranslation.Skipped(OriginalObjectType.Building, (byte)model, "the current-slot building is a run-time marker")
                    : ObjectTranslation.Placement(OriginalObjectType.Building, (byte)model, EntityKind.Building, id));
            }

            for (int model = 1; model <= 4; model++)
            {
                table.Add(ObjectTranslation.Placement(OriginalObjectType.Vehicle, (byte)model, EntityKind.Vehicle, OriginalModels.VehicleId(model)));
            }

            for (int model = 1; model <= OriginalModels.LastSceneryModel; model++)
            {
                table.Add(ObjectTranslation.Placement(OriginalObjectType.Scenery, (byte)model, EntityKind.Scenery, OriginalModels.SceneryId(model)));
            }

            table.Add(ObjectTranslation.Skipped(OriginalObjectType.General, 1, "lights are an editor aid"));
            table.Add(ObjectTranslation.Feature(OriginalObjectType.General, OriginalDiscovery.Model, DiscoveryFeature));
            for (int model = 3; model <= 5; model++)
            {
                table.Add(ObjectTranslation.Skipped(OriginalObjectType.General, (byte)model, "debug objects of the editor"));
            }

            table.Add(ObjectTranslation.Feature(OriginalObjectType.General, OriginalTrigger.Model, TriggerFeature));
            table.Add(ObjectTranslation.Skipped(OriginalObjectType.General, 7, "vehicle construction is a run-time object"));
            table.Add(ObjectTranslation.Skipped(OriginalObjectType.General, 8, "cell-list objects are run-time objects"));
            table.Add(ObjectTranslation.Skipped(OriginalObjectType.General, 9, "the loader never creates building add-ons"));
            table.Add(ObjectTranslation.Skipped(OriginalObjectType.General, 10, "the game adds discovery markers itself at load"));

            for (int model = 1; model <= 94; model++)
            {
                table.Add(model == 83
                    ? ObjectTranslation.Skipped(OriginalObjectType.Effect, (byte)model, "the loader never creates boat hut repairs")
                    : ObjectTranslation.Placement(OriginalObjectType.Effect, (byte)model, EntityKind.Effect, OriginalModels.EffectId(model)));
            }

            return table;
        }

        /// <summary>Adds a row.</summary>
        /// <exception cref="ArgumentException">The (type, model) is already in the table, or a placement has no id.</exception>
        public void Add(ObjectTranslation row)
        {
            if (row.Outcome == TranslationOutcome.Placement && string.IsNullOrEmpty(row.DefinitionId))
            {
                throw new ArgumentException("placement row " + row.Type + " " + row.Model + " has no definition id", nameof(row));
            }

            int key = Key(row.Type, row.Model);
            if (_rows.ContainsKey(key))
            {
                throw new ArgumentException("the table already has a row for " + row.Type + " " + row.Model, nameof(row));
            }

            _rows.Add(key, row);
            _ordered.Add(row);
        }

        /// <summary>Looks a (type, model) up. Shapes, shots, internal objects and spells are always skipped.</summary>
        public bool TryTranslate(OriginalObjectType type, byte model, out ObjectTranslation translation)
        {
            if (type == OriginalObjectType.Shape || type == OriginalObjectType.Shot || type == OriginalObjectType.Internal
                || type == OriginalObjectType.Spell)
            {
                translation = ObjectTranslation.Skipped(type, model, type == OriginalObjectType.Shape
                    ? "the loader never creates building plans" : "run-time objects are not part of a level");
                return true;
            }

            return _rows.TryGetValue(Key(type, model), out translation);
        }

        private static int Key(OriginalObjectType type, byte model) => ((int)type << 8) | model;
    }
}
