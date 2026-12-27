using System;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// What one tribe can do now and soon, from the rules, never from the map author (plan F15.3, design module
    /// <c>capabilities</c>): the obtainability of every building, unit type, vehicle and spell, the spells' charges, the
    /// roles covered (from the <c>ai</c> blocks) and the discoveries still in the level. Content with no <c>ai</c> block is
    /// left out of the roles. Derived from the world at each <see cref="Recompute"/>, so not hashed. No allocation after
    /// construction (the reward pool grows once to the trigger count).
    /// </summary>
    public sealed class CapabilitySet
    {
        private readonly AiShared _shared;
        private readonly Obtainability[] _buildings;
        private readonly Obtainability[] _units;
        private readonly Obtainability[] _vehicles;
        private readonly Obtainability[] _spells;
        private readonly int[] _charges;

        /// <summary>The capabilities of <paramref name="tribe"/>.</summary>
        public CapabilitySet(TribeId tribe, AiShared shared)
        {
            _shared = shared ?? throw new ArgumentNullException(nameof(shared));
            Tribe = tribe;
            AiContentIndex content = shared.Content;
            _buildings = new Obtainability[content.BuildingCount];
            _units = new Obtainability[content.UnitCount];
            _vehicles = new Obtainability[content.VehicleCount];
            _spells = new Obtainability[content.SpellCount];
            _charges = new int[content.SpellCount];
        }

        /// <summary>The tribe.</summary>
        public TribeId Tribe { get; }

        /// <summary>The tick of the last recount (<see cref="long.MinValue"/> before the first).</summary>
        public long Tick { get; private set; } = long.MinValue;

        /// <summary>Roles of everything it has.</summary>
        public AiRoles RolesHave { get; private set; }

        /// <summary>Roles of everything it has or can get.</summary>
        public AiRoles RolesReachable { get; private set; }

        /// <summary>The discoveries still in the level.</summary>
        public RewardPool Rewards { get; } = new RewardPool();

        /// <summary>Whether it can have <paramref name="building"/>: Have = owns a finished one, CanGet = may place one.</summary>
        public Obtainability Building(int building) => building >= 0 && building < _buildings.Length ? _buildings[building] : Obtainability.Cannot;

        /// <summary>Whether it can have people of <paramref name="unit"/>: Have when it has some or a finished building trains or grows them.</summary>
        public Obtainability Unit(int unit) => unit >= 0 && unit < _units.Length ? _units[unit] : Obtainability.Cannot;

        /// <summary>Whether it can have <paramref name="vehicle"/>: Have when it has one or a finished building makes it.</summary>
        public Obtainability Vehicle(int vehicle) => vehicle >= 0 && vehicle < _vehicles.Length ? _vehicles[vehicle] : Obtainability.Cannot;

        /// <summary>Whether it has <paramref name="spell"/> (spell book index): available, or charges of it (a one-shot discovery).</summary>
        public Obtainability Spell(int spell) => spell >= 0 && spell < _spells.Length ? _spells[spell] : Obtainability.Cannot;

        /// <summary>Ready charges of <paramref name="spell"/>, bonus charges included.</summary>
        public int Charges(int spell) => spell >= 0 && spell < _charges.Length ? _charges[spell] : 0;

        /// <summary>Whether it has a role (Have).</summary>
        public bool Has(AiRoles role) => (RolesHave & role) == role;

        /// <summary>Recounts from the world (the shared census must be fresh).</summary>
        public void Recompute(IWorldView view)
        {
            AiContentIndex content = _shared.Content;
            AiWorldCensus census = _shared.Census;
            AiRoles have = AiRoles.None;
            AiRoles reachable = AiRoles.None;
            Array.Clear(_units, 0, _units.Length);
            Array.Clear(_vehicles, 0, _vehicles.Length);
            for (int b = 0; b < _buildings.Length; b++)
            {
                Obtainability building = census.BuildingsDone(Tribe, b) > 0
                    ? Obtainability.Have
                    : CanPlace(view, b) ? Obtainability.CanGet : Obtainability.Cannot;
                _buildings[b] = building;
                Raise(_units, content.TrainsUnit(b), building);
                Raise(_units, content.GrowsUnit(b), building);
                Raise(_vehicles, content.MakesVehicle(b), building);
                Add(content.Building(b).Roles, building, ref have, ref reachable);
            }

            for (int u = 0; u < _units.Length; u++)
            {
                // People it already has count, even with no building that makes them (placed warriors, the shaman).
                if (census.Units(Tribe, u) > 0)
                {
                    _units[u] = Obtainability.Have;
                }

                Add(content.Unit(u).Roles, _units[u], ref have, ref reachable);
            }

            for (int v = 0; v < _vehicles.Length; v++)
            {
                if (census.Vehicles(Tribe, v) > 0)
                {
                    _vehicles[v] = Obtainability.Have;
                }

                Add(content.Vehicle(v).Roles, _vehicles[v], ref have, ref reachable);
            }

            ISpellBookView spells = view.Spells;
            for (int s = 0; s < _spells.Length; s++)
            {
                ref readonly TribeSpellState state = ref spells.State(Tribe, s);
                int charges = state.Charges + state.BonusCharges;
                bool usable = content.IsSpellEnabled(s) && (state.Availability != SpellAvailability.None || charges > 0);
                _spells[s] = usable ? Obtainability.Have : Obtainability.Cannot;
                _charges[s] = usable ? charges : 0;
                Add(content.Spell(s).Roles, _spells[s], ref have, ref reachable);
            }

            RolesHave = have;
            RolesReachable = reachable;
            Rewards.Refresh(view);
            Tick = view.Tick;
        }

        // A tribe may place a building when it has the plan for good or uses left, and the level does not keep it to itself.
        private bool CanPlace(IWorldView view, int building)
        {
            DefinitionIndex index = DefinitionIndex.FromInt(building);
            return view.Tribes.IsAvailable(Tribe, index) && (view.Definitions.Building(index).Roles & BuildingRoles.LevelOnly) == 0;
        }

        private static void Raise(Obtainability[] values, int index, Obtainability value)
        {
            if (index >= 0 && index < values.Length && value > values[index])
            {
                values[index] = value;
            }
        }

        private static void Add(AiRoles roles, Obtainability value, ref AiRoles have, ref AiRoles reachable)
        {
            if (value == Obtainability.Have)
            {
                have |= roles;
            }

            if (value != Obtainability.Cannot)
            {
                reachable |= roles;
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_buildings.Length);
            for (int i = 0; i < _buildings.Length; i++)
            {
                writer.Add((byte)_buildings[i]);
            }

            writer.Add(_units.Length);
            for (int i = 0; i < _units.Length; i++)
            {
                writer.Add((byte)_units[i]);
            }

            writer.Add(_vehicles.Length);
            for (int i = 0; i < _vehicles.Length; i++)
            {
                writer.Add((byte)_vehicles[i]);
            }

            writer.Add(_spells.Length);
            for (int i = 0; i < _spells.Length; i++)
            {
                writer.Add((byte)_spells[i]);
            }

            writer.AddArray(_charges);
            // not saved, fixed at build: Tribe
            writer.Add(Tick);
            writer.Add((uint)RolesHave);
            writer.Add((uint)RolesReachable);
            Rewards.WriteState(writer);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            int savedBuildings = reader.ReadColumns(_buildings.Length, 1); // fewer when content was added since the save
            for (int i = 0; i < savedBuildings; i++)
            {
                _buildings[i] = (Populous.AI.Knowledge.Obtainability)reader.ReadByte();
            }

            int savedUnits = reader.ReadColumns(_units.Length, 1); // fewer when content was added since the save
            for (int i = 0; i < savedUnits; i++)
            {
                _units[i] = (Populous.AI.Knowledge.Obtainability)reader.ReadByte();
            }

            int savedVehicles = reader.ReadColumns(_vehicles.Length, 1); // fewer when content was added since the save
            for (int i = 0; i < savedVehicles; i++)
            {
                _vehicles[i] = (Populous.AI.Knowledge.Obtainability)reader.ReadByte();
            }

            int savedSpells = reader.ReadColumns(_spells.Length, 1); // fewer when content was added since the save
            for (int i = 0; i < savedSpells; i++)
            {
                _spells[i] = (Populous.AI.Knowledge.Obtainability)reader.ReadByte();
            }

            reader.ReadRows(_charges.AsSpan(), 1);
            Tick = reader.ReadLong();
            RolesHave = (Populous.Data.Definitions.AiRoles)reader.ReadUInt();
            RolesReachable = (Populous.Data.Definitions.AiRoles)reader.ReadUInt();
            Rewards.ReadState(reader);
        }
    }
}
