using System;
using System.Collections.Generic;
using Populous.Core.Diagnostics;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// The match's content as the AI reads it (plan F15.3): the <c>ai</c> block of every unit, building, vehicle and spell by
    /// index, and what each building gives (the unit it trains, the vehicle it makes, the people it grows). Built once per
    /// match; content without an <c>ai</c> block is ignored by the AI and logged once here.
    /// </summary>
    public sealed class AiContentIndex
    {
        private readonly AiTraits[] _units;
        private readonly AiTraits[] _buildings;
        private readonly AiTraits[] _vehicles;
        private readonly AiTraits[] _spells;
        private readonly int[] _trains;
        private readonly int[] _makes;
        private readonly int[] _sprogs;
        private readonly bool[] _shaman;
        private readonly bool[] _spellEnabled;

        /// <summary>The index of <paramref name="definitions"/> and the spells of <paramref name="spells"/>.</summary>
        public AiContentIndex(MatchDefinitions definitions, ISpellBookView spells, ILog log = null)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            GameDefinitions source = definitions.Source;
            AiTraitsTable table = source.Ai;
            var missing = new List<string>();
            _units = new AiTraits[definitions.UnitCount];
            _shaman = new bool[_units.Length];
            for (int i = 0; i < _units.Length; i++)
            {
                _units[i] = Traits(table, AiContentKind.Unit, definitions.Unit(DefinitionIndex.FromInt(i)).Id, missing);
                _shaman[i] = definitions.Unit(DefinitionIndex.FromInt(i)).Role == UnitRole.Shaman;
            }

            _buildings = new AiTraits[definitions.BuildingCount];
            _trains = new int[_buildings.Length];
            _makes = new int[_buildings.Length];
            _sprogs = new int[_buildings.Length];
            for (int i = 0; i < _buildings.Length; i++)
            {
                BuildingDefinition building = definitions.Building(DefinitionIndex.FromInt(i)).Definition;
                _buildings[i] = Traits(table, AiContentKind.Building, building.Id, missing);
                _trains[i] = building.Trains != null && definitions.TryFindUnit(building.Trains, out DefinitionIndex unit) ? unit.Value : -1;
                _makes[i] = building.Makes != null && definitions.TryFindVehicle(building.Makes, out DefinitionIndex vehicle) ? vehicle.Value : -1;
                _sprogs[i] = (building.Roles & BuildingRoles.Sprog) != 0 && definitions.TryFindUnit(building.SprogUnit, out DefinitionIndex born)
                    ? born.Value
                    : -1;
            }

            _vehicles = new AiTraits[definitions.VehicleCount];
            for (int i = 0; i < _vehicles.Length; i++)
            {
                _vehicles[i] = Traits(table, AiContentKind.Vehicle, definitions.Vehicle(DefinitionIndex.FromInt(i)).Id, missing);
            }

            int spellCount = spells?.SpellCount ?? 0;
            _spells = new AiTraits[spellCount];
            _spellEnabled = new bool[spellCount];
            for (int i = 0; i < _spells.Length; i++)
            {
                _spells[i] = AiTraits.None;
            }

            for (int d = 0; d < source.Spells.Count; d++)
            {
                SpellDefinition spell = source.Spells[d];
                int index = spells == null ? -1 : spells.IndexOf(spell.Id);
                if (index >= 0 && index < spellCount)
                {
                    _spells[index] = Traits(table, AiContentKind.Spell, spell.Id, missing);
                    _spellEnabled[index] = spell.Enabled;
                }
            }

            if (missing.Count > 0 && log != null && log.IsEnabled(LogLevel.Info))
            {
                log.Info(LogCategories.Ai, "Content the AI ignores (no ai block): " + string.Join(", ", missing));
            }
        }

        /// <summary>Unit definitions.</summary>
        public int UnitCount => _units.Length;

        /// <summary>Building definitions.</summary>
        public int BuildingCount => _buildings.Length;

        /// <summary>Vehicle definitions.</summary>
        public int VehicleCount => _vehicles.Length;

        /// <summary>Spells (spell book order).</summary>
        public int SpellCount => _spells.Length;

        /// <summary>The <c>ai</c> block of unit definition <paramref name="unit"/>.</summary>
        public AiTraits Unit(int unit) => _units[unit];

        /// <summary>The <c>ai</c> block of building definition <paramref name="building"/>.</summary>
        public AiTraits Building(int building) => _buildings[building];

        /// <summary>The <c>ai</c> block of vehicle definition <paramref name="vehicle"/>.</summary>
        public AiTraits Vehicle(int vehicle) => _vehicles[vehicle];

        /// <summary>The <c>ai</c> block of spell <paramref name="spell"/> (spell book index).</summary>
        public AiTraits Spell(int spell) => _spells[spell];

        /// <summary>Whether spell <paramref name="spell"/> (spell book index) is enabled in the definitions.</summary>
        public bool IsSpellEnabled(int spell) => spell >= 0 && spell < _spellEnabled.Length && _spellEnabled[spell];

        /// <summary>Whether unit definition <paramref name="unit"/> is a shaman.</summary>
        public bool IsShaman(int unit) => unit >= 0 && unit < _shaman.Length && _shaman[unit];

        /// <summary>The unit definition <paramref name="building"/> trains people into; −1 when none.</summary>
        public int TrainsUnit(int building) => _trains[building];

        /// <summary>The vehicle definition <paramref name="building"/> makes; −1 when none.</summary>
        public int MakesVehicle(int building) => _makes[building];

        /// <summary>The unit definition <paramref name="building"/> grows (huts: braves); −1 when none.</summary>
        public int GrowsUnit(int building) => _sprogs[building];

        // Content with no ai block is listed once (by id) and read as None.
        private static AiTraits Traits(AiTraitsTable table, AiContentKind kind, string id, List<string> missing)
        {
            if (table.Has(kind, id))
            {
                return table.For(kind, id);
            }

            missing.Add(id);
            return AiTraits.None;
        }
    }
}
