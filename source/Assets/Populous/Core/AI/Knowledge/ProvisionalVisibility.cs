using System;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// Sight until the fog of war exists (plan F15.3, step 3): a tribe sees every cell within <c>sightCells</c> of one of its
    /// live people, buildings or vehicles, as of its last <see cref="Recompute"/>. One bit per cell and tribe (a 256² map:
    /// 8 KB per tribe). Derived from the world at the recompute; no allocation after construction.
    /// </summary>
    public sealed class ProvisionalVisibility : IVisibilitySource
    {
        private const int Slots = TribeId.MaxTribes + 1;
        private readonly MapMetrics _metrics;
        private readonly ulong[][] _seen = new ulong[Slots][];

        /// <summary>Sight for a map of <paramref name="metrics"/>.</summary>
        public ProvisionalVisibility(MapMetrics metrics)
        {
            if (!metrics.IsValid)
            {
                throw new ArgumentException("invalid map", nameof(metrics));
            }

            _metrics = metrics;
        }

        /// <inheritdoc />
        public bool Sees(TribeId tribe, CellCoord cell)
        {
            ulong[] bits = _seen[tribe.Raw];
            if (bits == null)
            {
                return false;
            }

            int index = _metrics.CellIndex(cell);
            return (bits[index >> 6] & (1UL << (index & 63))) != 0;
        }

        /// <summary>Recomputes what <paramref name="tribe"/> sees from its people, buildings and vehicles.</summary>
        public void Recompute(IWorldView view, TribeId tribe, int sightCells)
        {
            ulong[] bits = _seen[tribe.Raw] ??= new ulong[(_metrics.CellCount + 63) >> 6];
            Array.Clear(bits, 0, bits.Length);
            int radius = Math.Max(0, sightCells);

            EntityPoolView<UnitData> units = view.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (units.IsAliveSlot(slot))
                {
                    ref readonly UnitData unit = ref units.Read(slot);
                    if (unit.Owner == tribe && unit.Health > 0)
                    {
                        Stamp(bits, _metrics.CellOf(unit.Transform.Position), radius);
                    }
                }
            }

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot))
                {
                    ref readonly BuildingData building = ref buildings.Read(slot);
                    if (building.Owner == tribe && building.Phase != BuildingPhase.None && building.Phase != BuildingPhase.Plan)
                    {
                        Stamp(bits, _metrics.CellOf(building.Transform.Position), radius);
                    }
                }
            }

            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (vehicles.IsAliveSlot(slot))
                {
                    ref readonly VehicleData vehicle = ref vehicles.Read(slot);
                    if (vehicle.Owner == tribe && vehicle.Health > 0)
                    {
                        Stamp(bits, _metrics.CellOf(vehicle.Transform.Position), radius);
                    }
                }
            }
        }

        // A disc of cells round `centre` (the map wraps).
        private void Stamp(ulong[] bits, CellCoord centre, int radius)
        {
            int squared = radius * radius;
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if ((dx * dx) + (dz * dz) > squared)
                    {
                        continue;
                    }

                    int index = _metrics.CellIndex(_metrics.WrapCell(centre.X + dx, centre.Z + dz));
                    bits[index >> 6] |= 1UL << (index & 63);
                }
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: _metrics
            writer.Add(_seen.Length);
            for (int i = 0; i < _seen.Length; i++)
            {
                writer.AddArray(_seen[i]); // null (a tribe never seen for) stays null
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_seen.Length);
            for (int i = 0; i < _seen.Length; i++)
            {
                reader.ReadArray(ref _seen[i], (_metrics.CellCount + 63) >> 6);
            }
        }
    }
}
