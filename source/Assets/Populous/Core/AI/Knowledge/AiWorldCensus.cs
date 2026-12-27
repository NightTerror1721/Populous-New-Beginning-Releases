using System;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// One counting pass over the world shared by every AI of the match (plan F15.3, design module <c>perception</c>, part
    /// Census): people, idle people, buildings and vehicles per tribe and definition, each tribe's base centre and shaman.
    /// It reads the world at most once every <see cref="EveryTicks"/> ticks (whichever AI asks first) instead of keeping
    /// counters from events, so it can never drift. Two views of the people: the true counts (a tribe's own census) and
    /// what the others can see (invisible people and disguised spies left out, like for a human). Derived from the world,
    /// so not hashed. No allocation after construction.
    /// </summary>
    public sealed class AiWorldCensus
    {
        /// <summary>Ticks a pass stays fresh (one AI turn at the default <c>aiTurnTicks</c>).</summary>
        public const int EveryTicks = 4;

        private const int Slots = TribeId.MaxTribes + 1;
        private readonly int _unitTypes;
        private readonly int _buildingTypes;
        private readonly int _vehicleTypes;
        private readonly int[] _units;
        private readonly int[] _unitsShown;
        private readonly int[] _idle;
        private readonly int[] _buildingsDone;
        private readonly int[] _buildingsBuilding;
        private readonly int[] _vehicles;
        private readonly TribeTotals[] _tribes = new TribeTotals[Slots];
        private long _tick = long.MinValue;

        /// <summary>A census for the definitions of <paramref name="content"/>.</summary>
        public AiWorldCensus(AiContentIndex content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            _unitTypes = content.UnitCount;
            _buildingTypes = content.BuildingCount;
            _vehicleTypes = content.VehicleCount;
            _units = new int[Slots * _unitTypes];
            _unitsShown = new int[Slots * _unitTypes];
            _idle = new int[Slots * _unitTypes];
            _buildingsDone = new int[Slots * _buildingTypes];
            _buildingsBuilding = new int[Slots * _buildingTypes];
            _vehicles = new int[Slots * _vehicleTypes];
        }

        /// <summary>The tick of the last pass (<see cref="long.MinValue"/> before the first).</summary>
        public long Tick => _tick;

        /// <summary>Counts again when the last pass is <see cref="EveryTicks"/> or more ticks old at 48 per second (or <paramref name="force"/>).</summary>
        public void Refresh(IWorldView view, bool force = false)
        {
            long tick = view.Tick;
            if (!force && _tick != long.MinValue && tick - _tick < new AiClock(view.Rate).Ticks(EveryTicks) && tick >= _tick)
            {
                return;
            }

            _tick = tick;
            Array.Clear(_units, 0, _units.Length);
            Array.Clear(_unitsShown, 0, _unitsShown.Length);
            Array.Clear(_idle, 0, _idle.Length);
            Array.Clear(_buildingsDone, 0, _buildingsDone.Length);
            Array.Clear(_buildingsBuilding, 0, _buildingsBuilding.Length);
            Array.Clear(_vehicles, 0, _vehicles.Length);
            Array.Clear(_tribes, 0, _tribes.Length);
            CountUnits(view);
            CountBuildings(view);
            CountVehicles(view);
        }

        /// <summary>Live people of <paramref name="tribe"/> and unit definition <paramref name="unit"/> (true count).</summary>
        public int Units(TribeId tribe, int unit) => unit >= 0 && unit < _unitTypes ? _units[(tribe.Raw * _unitTypes) + unit] : 0;

        /// <summary>The same people as the other tribes can see them (no invisible people, no disguised spies).</summary>
        public int UnitsShown(TribeId tribe, int unit) => unit >= 0 && unit < _unitTypes ? _unitsShown[(tribe.Raw * _unitTypes) + unit] : 0;

        /// <summary>People of <paramref name="tribe"/> and <paramref name="unit"/> outside buildings and vehicles with no order.</summary>
        public int Idle(TribeId tribe, int unit) => unit >= 0 && unit < _unitTypes ? _idle[(tribe.Raw * _unitTypes) + unit] : 0;

        /// <summary>Finished buildings of <paramref name="tribe"/> and definition <paramref name="building"/>.</summary>
        public int BuildingsDone(TribeId tribe, int building) =>
            building >= 0 && building < _buildingTypes ? _buildingsDone[(tribe.Raw * _buildingTypes) + building] : 0;

        /// <summary>Plans and buildings under construction of <paramref name="tribe"/> and definition <paramref name="building"/>.</summary>
        public int BuildingsUnfinished(TribeId tribe, int building) =>
            building >= 0 && building < _buildingTypes ? _buildingsBuilding[(tribe.Raw * _buildingTypes) + building] : 0;

        /// <summary>Vehicles of <paramref name="tribe"/> and definition <paramref name="vehicle"/>.</summary>
        public int Vehicles(TribeId tribe, int vehicle) =>
            vehicle >= 0 && vehicle < _vehicleTypes ? _vehicles[(tribe.Raw * _vehicleTypes) + vehicle] : 0;

        /// <summary>The totals of <paramref name="tribe"/>.</summary>
        public ref readonly TribeTotals Totals(TribeId tribe) => ref _tribes[tribe.Raw];

        private void CountUnits(IWorldView view)
        {
            EntityPoolView<UnitData> units = view.Entities.Units;
            var content = view.Definitions.Content;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (unit.Health <= 0 || unit.Definition.Value >= _unitTypes || (content != null && content.IsSoul(in unit)))
                {
                    continue;
                }

                int tribe = unit.Owner.Raw;
                int index = (tribe * _unitTypes) + unit.Definition.Value;
                _units[index]++;
                ref TribeTotals totals = ref _tribes[tribe];
                totals.People++;
                bool shown = !unit.Statuses.Has(StatusModifierKind.HiddenFromOthers) && !Disguise.IsShowing(in unit);
                if (shown)
                {
                    _unitsShown[index]++;
                    totals.PeopleShown++;
                }

                if (!unit.InBuilding && !unit.InVehicle && view.OrderQueues.Count(slot) == 0)
                {
                    _idle[index]++;
                }

                if (view.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman)
                {
                    totals.Shaman = units.IdAt(slot);
                    totals.ShamanPosition = unit.Transform.Position;
                    totals.ShamanShown = shown;
                }
            }
        }

        private void CountBuildings(IWorldView view)
        {
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            MapMetrics metrics = view.Map.Metrics;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                if (building.Definition.Value >= _buildingTypes)
                {
                    continue;
                }

                int index = (building.Owner.Raw * _buildingTypes) + building.Definition.Value;
                ref TribeTotals totals = ref _tribes[building.Owner.Raw];
                if (building.Phase == BuildingPhase.Active)
                {
                    _buildingsDone[index]++;
                }
                else if (building.Phase == BuildingPhase.Plan || building.Phase == BuildingPhase.Construction)
                {
                    _buildingsBuilding[index]++;
                }
                else
                {
                    continue;
                }

                // Centre of the base: mean offset from the first building, so a base across the map's wrap stays whole.
                if (totals.Buildings == 0)
                {
                    totals.BaseAnchor = building.Transform.Position;
                }

                WorldOffset offset = metrics.Offset(totals.BaseAnchor, building.Transform.Position);
                totals.SumX += offset.RawX;
                totals.SumZ += offset.RawZ;
                totals.Buildings++;
            }

            for (int tribe = 0; tribe < Slots; tribe++)
            {
                ref TribeTotals totals = ref _tribes[tribe];
                if (totals.Buildings > 0)
                {
                    totals.BaseCentre = metrics.Wrap(totals.BaseAnchor + WorldOffset.FromRaw((int)(totals.SumX / totals.Buildings), (int)(totals.SumZ / totals.Buildings)));
                }
            }
        }

        private void CountVehicles(IWorldView view)
        {
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (vehicles.IsAliveSlot(slot))
                {
                    ref readonly VehicleData vehicle = ref vehicles.Read(slot);
                    if (vehicle.Definition.Value < _vehicleTypes && vehicle.Health > 0)
                    {
                        _vehicles[(vehicle.Owner.Raw * _vehicleTypes) + vehicle.Definition.Value]++;
                    }
                }
            }
        }

        /// <summary>A tribe's totals from the last pass.</summary>
        public struct TribeTotals
        {
            /// <summary>Live people (true count).</summary>
            public int People;

            /// <summary>Live people the other tribes can see.</summary>
            public int PeopleShown;

            /// <summary>Finished buildings, plans and buildings under construction.</summary>
            public int Buildings;

            /// <summary>Mean position of its buildings (valid when <see cref="Buildings"/> &gt; 0).</summary>
            public WorldCoord BaseCentre;

            /// <summary>Its shaman (none when dead or absent).</summary>
            public EntityId Shaman;

            /// <summary>Where its shaman stands.</summary>
            public WorldCoord ShamanPosition;

            /// <summary>Whether the other tribes can see its shaman.</summary>
            public bool ShamanShown;

            internal WorldCoord BaseAnchor;
            internal long SumX;
            internal long SumZ;

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                writer.Add(People);
                writer.Add(PeopleShown);
                writer.Add(Buildings);
                writer.Add(BaseCentre);
                writer.Add(Shaman);
                writer.Add(ShamanPosition);
                writer.Add(ShamanShown);
                writer.Add(BaseAnchor);
                writer.Add(SumX);
                writer.Add(SumZ);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader)
            {
                People = reader.ReadInt();
                PeopleShown = reader.ReadInt();
                Buildings = reader.ReadInt();
                BaseCentre = reader.ReadWorldCoord();
                Shaman = reader.ReadEntityId();
                ShamanPosition = reader.ReadWorldCoord();
                ShamanShown = reader.ReadBool();
                BaseAnchor = reader.ReadWorldCoord();
                SumX = reader.ReadLong();
                SumZ = reader.ReadLong();
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _unitTypes
            // not saved, fixed at build: _buildingTypes
            // not saved, fixed at build: _vehicleTypes
            writer.AddArray(_units);
            writer.AddArray(_unitsShown);
            writer.AddArray(_idle);
            writer.AddArray(_buildingsDone);
            writer.AddArray(_buildingsBuilding);
            writer.AddArray(_vehicles);
            writer.Add(_tribes.Length);
            for (int i = 0; i < _tribes.Length; i++)
            {
                _tribes[i].WriteState(writer);
            }

            writer.Add(_tick);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            // Per tribe × definition: a save may have fewer definitions (added to the content since).
            reader.ReadRows(_units.AsSpan(), Slots);
            reader.ReadRows(_unitsShown.AsSpan(), Slots);
            reader.ReadRows(_idle.AsSpan(), Slots);
            reader.ReadRows(_buildingsDone.AsSpan(), Slots);
            reader.ReadRows(_buildingsBuilding.AsSpan(), Slots);
            reader.ReadRows(_vehicles.AsSpan(), Slots);
            reader.ExpectCount(_tribes.Length);
            for (int i = 0; i < _tribes.Length; i++)
            {
                _tribes[i].ReadState(reader);
            }

            _tick = reader.ReadLong();
        }
    }
}
