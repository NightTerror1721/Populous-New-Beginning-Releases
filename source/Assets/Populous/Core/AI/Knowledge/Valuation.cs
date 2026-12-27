using System;
using Populous.AI.Parameters;
using Populous.AI.Saving;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// One tribe's prices (plan F15.3, design module <c>valuation</c>): everything in mana equivalents (ME, 1 ME = 1 mana).
    /// <list type="bullet">
    /// <item>ValueTable: base value per unit, building, vehicle and spell definition = the <c>ai</c> block's <c>value</c>, else
    /// derived (person = <c>valueBrave</c> + training mana; shaman = <c>shamanBase</c>; building and vehicle = wood ×
    /// <c>valueWood</c>; spell = its mana cost).</item>
    /// <item>Asset values: base × condition (health, invested wood); the last finished building that trains or makes something
    /// adds <c>capabilityValue</c> × <c>lastOfKind</c>; the shaman adds half the mana stock.</item>
    /// <item>Power per unit definition (dps against people and buildings, health, reach) and the battle estimate.</item>
    /// <item>Worth: the sum of the tribe's assets, its mana and its ready charges.</item>
    /// </list>
    /// Derived from the definitions, the parameters and the world at <see cref="Refresh"/>, so not hashed. Goal, zone and
    /// cascade multipliers come with the strategist and the map analysis (F15.4, F15.11a).
    /// </summary>
    public sealed class Valuation
    {
        private readonly AiShared _shared;
        private readonly int[] _units;
        private readonly int[] _buildings;
        private readonly int[] _vehicles;
        private readonly int[] _spells;
        private readonly int[] _manaCosts;
        private readonly UnitPower[] _power;
        private int _capabilityBonus;
        private int _shamanBase;

        /// <summary>The prices of <paramref name="tribe"/>.</summary>
        public Valuation(TribeId tribe, AiShared shared)
        {
            _shared = shared ?? throw new ArgumentNullException(nameof(shared));
            Tribe = tribe;
            AiContentIndex content = shared.Content;
            _units = new int[content.UnitCount];
            _buildings = new int[content.BuildingCount];
            _vehicles = new int[content.VehicleCount];
            _spells = new int[content.SpellCount];
            _manaCosts = new int[content.SpellCount];
            _power = new UnitPower[content.UnitCount];
        }

        /// <summary>The tribe.</summary>
        public TribeId Tribe { get; }

        /// <summary>The tick of the last refresh (<see cref="long.MinValue"/> before the first).</summary>
        public long Tick { get; private set; } = long.MinValue;

        /// <summary>What the tribe is worth now (its assets, mana and ready charges).</summary>
        public long Worth { get; private set; }

        /// <summary>Base value of unit definition <paramref name="unit"/>.</summary>
        public int UnitValue(int unit) => unit >= 0 && unit < _units.Length ? _units[unit] : 0;

        /// <summary>Base value of building definition <paramref name="building"/>.</summary>
        public int BuildingValue(int building) => building >= 0 && building < _buildings.Length ? _buildings[building] : 0;

        /// <summary>Base value of vehicle definition <paramref name="vehicle"/>.</summary>
        public int VehicleValue(int vehicle) => vehicle >= 0 && vehicle < _vehicles.Length ? _vehicles[vehicle] : 0;

        /// <summary>Base value of spell <paramref name="spell"/> (spell book index).</summary>
        public int SpellValue(int spell) => spell >= 0 && spell < _spells.Length ? _spells[spell] : 0;

        /// <summary>Mana one charge of spell <paramref name="spell"/> (spell book index) costs; 0 if unknown.</summary>
        public int ManaCost(int spell) => spell >= 0 && spell < _manaCosts.Length ? _manaCosts[spell] : 0;

        /// <summary>Fighting numbers of one unit of <paramref name="unit"/>.</summary>
        public ref readonly UnitPower Power(int unit) => ref _power[unit];

        /// <summary>Recomputes the table (parameters may have changed) and the tribe's worth.</summary>
        public void Refresh(IWorldView view, AiParameters parameters, AiKnowledgeParameters ids)
        {
            MatchDefinitions definitions = view.Definitions;
            AiContentIndex content = _shared.Content;
            int brave = parameters.Get(ids.ValueBrave);
            int wood = parameters.Get(ids.ValueWood);
            _shamanBase = parameters.Get(ids.ShamanBase);
            _capabilityBonus = (int)Math.Min(int.MaxValue, (long)parameters.Get(ids.CapabilityValue) * parameters.Get(ids.LastOfKind) / 100);
            int turnsPerSecond = Math.Max(1, definitions.Source.TimeBase.UnitsPerSecond);
            int unitsPerCell = Populous.Core.Spatial.MapMetrics.UnitsPerCell;

            for (int u = 0; u < _units.Length; u++)
            {
                ref readonly UnitStats stats = ref definitions.Unit(DefinitionIndex.FromInt(u));
                int derived = content.IsShaman(u) ? _shamanBase : brave + TrainingMana(definitions, stats.Id);
                _units[u] = Pick(content.Unit(u).Value, derived);
                _power[u] = PowerOf(in stats, content.Unit(u), turnsPerSecond, unitsPerCell);
            }

            for (int b = 0; b < _buildings.Length; b++)
            {
                _buildings[b] = Pick(content.Building(b).Value, Clamp((long)definitions.Building(DefinitionIndex.FromInt(b)).WoodCost * wood));
            }

            for (int v = 0; v < _vehicles.Length; v++)
            {
                _vehicles[v] = Pick(content.Vehicle(v).Value, Clamp((long)definitions.Vehicle(DefinitionIndex.FromInt(v)).Definition.WoodCost * wood));
            }

            for (int s = 0; s < _spells.Length; s++)
            {
                _manaCosts[s] = SpellCost(definitions, view.Spells, s);
                _spells[s] = Pick(content.Spell(s).Value, _manaCosts[s]);
            }

            Worth = ComputeWorth(view);
            Tick = view.Tick;
        }

        /// <summary>What <paramref name="unit"/> is worth to its owner now.</summary>
        public int ValueOf(IWorldView view, in UnitData unit)
        {
            int definition = unit.Definition.Value;
            if (_shared.Content.IsShaman(definition))
            {
                return Clamp(_shamanBase + ((long)view.Tribes[unit.Owner].Mana / 2));
            }

            long value = UnitValue(definition);
            if (unit.MaxHealth > 0 && unit.Health < unit.MaxHealth)
            {
                value = value * Math.Max(0, unit.Health) / unit.MaxHealth;
            }

            return Clamp(value);
        }

        /// <summary>What <paramref name="building"/> is worth to its owner now (<paramref name="finishedOfKind"/> = finished ones of its kind the owner has).</summary>
        public int ValueOf(IWorldView view, in BuildingData building, int finishedOfKind)
        {
            int definition = building.Definition.Value;
            long value = BuildingValue(definition);
            if (building.Phase == BuildingPhase.Plan)
            {
                return 0;
            }

            if (building.Phase != BuildingPhase.Active)
            {
                int cost = Math.Max(1, view.Definitions.Building(building.Definition).WoodCost);
                return Clamp(value * Math.Min(cost, Math.Max(0, building.Wood)) / cost);
            }

            AiContentIndex content = _shared.Content;
            bool gives = content.TrainsUnit(definition) >= 0 || content.MakesVehicle(definition) >= 0;
            if (gives && finishedOfKind <= 1)
            {
                value += _capabilityBonus;
            }

            return Clamp(value);
        }

        /// <summary>
        /// Percent chance that an attacker of strength <paramref name="attacker"/> wins locally against <paramref name="defender"/>:
        /// r^k / (1 + r^k) with r = attacker / defender (design part Battle). 100 against no defence, 0 with no attacker.
        /// </summary>
        public static int WinPercent(long attacker, long defender, int sharpness)
        {
            if (attacker <= 0)
            {
                return 0;
            }

            if (defender <= 0)
            {
                return 100;
            }

            // Shift both down until a^k × 100 cannot overflow: values below 2^(56 / k), so a^k < 2^56.
            int k = Math.Max(1, Math.Min(4, sharpness));
            long limit = 1L << (56 / k);
            while (attacker >= limit || defender >= limit)
            {
                attacker >>= 1;
                defender >>= 1;
            }

            long a = Math.Max(1, attacker);
            long d = Math.Max(1, defender);
            long ak = a;
            long dk = d;
            for (int i = 1; i < k; i++)
            {
                ak *= a;
                dk *= d;
            }

            return (int)(ak * 100 / (ak + dk));
        }

        // The tribe's people, buildings, vehicles, mana and ready charges.
        private long ComputeWorth(IWorldView view)
        {
            long worth = Math.Max(0, view.Tribes[Tribe].Mana);
            EntityPoolView<UnitData> units = view.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (units.IsAliveSlot(slot))
                {
                    ref readonly UnitData unit = ref units.Read(slot);
                    if (unit.Owner == Tribe && unit.Health > 0 && unit.Definition.Value < _units.Length)
                    {
                        worth += ValueOf(view, in unit);
                    }
                }
            }

            AiWorldCensus census = _shared.Census;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot))
                {
                    ref readonly BuildingData building = ref buildings.Read(slot);
                    if (building.Owner == Tribe && building.Definition.Value < _buildings.Length)
                    {
                        worth += ValueOf(view, in building, census.BuildingsDone(Tribe, building.Definition.Value));
                    }
                }
            }

            for (int v = 0; v < _vehicles.Length; v++)
            {
                worth += (long)census.Vehicles(Tribe, v) * _vehicles[v];
            }

            ISpellBookView spells = view.Spells;
            for (int s = 0; s < _spells.Length; s++)
            {
                ref readonly TribeSpellState state = ref spells.State(Tribe, s);
                worth += (long)(state.Charges + state.BonusCharges) * _spells[s];
            }

            return worth;
        }

        private static UnitPower PowerOf(in UnitStats stats, AiTraits traits, int turnsPerSecond, int unitsPerCell)
        {
            UnitCombat combat = stats.Combat;
            int strike = Math.Max(1, combat.StrikeTurnsLight);
            long dpsUnits = (long)stats.MeleeDamage * turnsPerSecond / strike;
            long dpsBuildings = (long)combat.BuildingHit * turnsPerSecond / strike;
            if (combat.ShotDamage > 0)
            {
                int shoot = Math.Max(1, Math.Max(combat.ShootTurns, combat.ShotRate));
                dpsUnits += (long)combat.ShotDamage * turnsPerSecond / shoot;
            }

            int range = traits.RangeCells;
            if (range == 0 && combat.ActionReachUnits > unitsPerCell)
            {
                range = combat.ActionReachUnits / unitsPerCell;
            }

            return new UnitPower(Clamp(dpsUnits), Clamp(dpsBuildings), stats.Life, range);
        }

        private static int TrainingMana(MatchDefinitions definitions, string unit)
        {
            var rows = definitions.Source.Economy.Training.Mana;
            for (int i = 0; i < rows.Count; i++)
            {
                if (string.Equals(rows[i].Unit, unit, StringComparison.Ordinal))
                {
                    return rows[i].Mana;
                }
            }

            return 0;
        }

        private static int SpellCost(MatchDefinitions definitions, ISpellBookView spells, int spell)
        {
            var list = definitions.Source.Spells;
            for (int i = 0; i < list.Count; i++)
            {
                if (spells.IndexOf(list[i].Id) == spell)
                {
                    return list[i].ManaCost;
                }
            }

            return 0;
        }

        private static int Pick(int given, int derived) => given > 0 ? given : derived;

        private static int Clamp(long value) => value > int.MaxValue ? int.MaxValue : value < 0 ? 0 : (int)value;

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_units);
            writer.AddArray(_buildings);
            writer.AddArray(_vehicles);
            writer.AddArray(_spells);
            writer.AddArray(_manaCosts);
            writer.Add(_power.Length);
            for (int i = 0; i < _power.Length; i++)
            {
                writer.Add(_power[i]);
            }

            writer.Add(_capabilityBonus);
            writer.Add(_shamanBase);
            // not saved, fixed at build: Tribe
            writer.Add(Tick);
            writer.Add(Worth);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            // Per definition: a save may have fewer (added to the content since); the new ones keep their built values.
            reader.ReadRows(_units.AsSpan(), 1);
            reader.ReadRows(_buildings.AsSpan(), 1);
            reader.ReadRows(_vehicles.AsSpan(), 1);
            reader.ReadRows(_spells.AsSpan(), 1);
            reader.ReadRows(_manaCosts.AsSpan(), 1);
            int savedPower = reader.ReadColumns(_power.Length, 1);
            for (int i = 0; i < savedPower; i++)
            {
                _power[i] = reader.ReadUnitPower();
            }

            _capabilityBonus = reader.ReadInt();
            _shamanBase = reader.ReadInt();
            Tick = reader.ReadLong();
            Worth = reader.ReadLong();
        }
    }
}
