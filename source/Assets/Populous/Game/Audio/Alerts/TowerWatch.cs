using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;
using Populous.Simulation.Units;

namespace Populous.Audio.Alerts
{
    /// <summary>
    /// Finds an intruder in the sight of the local tribe's occupied towers: a living, visible (not invisible) person outside
    /// buildings and vehicles, of a tribe that is not ours, not neutral and not allied with us; a spy disguised as us only
    /// inside the watch of one of our towers holding a spy. Whether a warrior's tower watches the alarm cell is asked again at
    /// each ring. The original checks each person every 16 of its own turns; we scan everyone every 16 world updates [P].
    /// Read-only; no allocation after the first scans.
    /// </summary>
    public sealed class TowerWatch
    {
        /// <summary>World updates between scans.</summary>
        public const int ScanEvery = 16;

        private readonly List<Tower> _towers = new List<Tower>();

        private struct Tower
        {
            public CellCoord Cell;
            public int Radius;
            public bool Warrior;
            public bool Spy;
        }

        /// <summary>
        /// An intruder other than <paramref name="tracked"/> and its cell; false when none.
        /// </summary>
        public bool Scan(IWorldView world, TribeId local, EntityId tracked, out EntityId intruder, out CellCoord cell)
        {
            intruder = EntityId.None;
            cell = default;
            if (world == null || local.IsNeutral || !CollectTowers(world, local))
            {
                return false;
            }

            MapMetrics metrics = world.Map.Metrics;
            EntityPoolView<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData u = ref units.Read(slot);
                if (u.Owner == local || u.Owner.IsNeutral || u.Life != UnitLife.Alive || !u.Inside.IsNone
                    || world.Relations.IsAllied(local, u.Owner) || u.Statuses.Has(StatusModifierKind.HiddenFromOthers))
                {
                    continue;
                }

                EntityId id = units.IdAt(slot);
                if (id == tracked)
                {
                    continue;
                }

                CellCoord at = metrics.CellOf(u.Transform.Position);
                bool asUs = u.DisguisedAs == local;
                if (Sees(metrics, at, spyOnly: asUs, out _))
                {
                    intruder = id;
                    cell = at;
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when <paramref name="cell"/> is now in the sight of one of our towers held by a warrior.</summary>
        public bool WarriorWatches(IWorldView world, TribeId local, CellCoord cell)
        {
            if (world == null || local.IsNeutral || !CollectTowers(world, local))
            {
                return false;
            }

            return Sees(world.Map.Metrics, cell, spyOnly: false, out bool warrior) && warrior;
        }

        /// <summary>True while <paramref name="intruder"/> lives outside buildings and vehicles (else the alarm clears).</summary>
        public static bool Present(IWorldView world, EntityId intruder)
        {
            if (world == null || intruder.IsNone || !world.Entities.Units.TryRead(intruder, out int slot))
            {
                return false;
            }

            ref readonly UnitData u = ref world.Entities.Units.Read(slot);
            return u.Life == UnitLife.Alive && u.Inside.IsNone;
        }

        private bool Sees(in MapMetrics metrics, CellCoord at, bool spyOnly, out bool warrior)
        {
            warrior = false;
            bool seen = false;
            for (int i = 0; i < _towers.Count; i++)
            {
                Tower t = _towers[i];
                if (spyOnly && !t.Spy)
                {
                    continue;
                }

                int dx = Wrapped(at.X - t.Cell.X, metrics.CellsPerSide);
                int dz = Wrapped(at.Z - t.Cell.Z, metrics.CellsPerSide);
                if ((dx * dx) + (dz * dz) < (t.Radius + 1) * (t.Radius + 1))
                {
                    seen = true;
                    warrior |= t.Warrior;
                }
            }

            return seen;
        }

        private bool CollectTowers(IWorldView world, TribeId local)
        {
            _towers.Clear();
            var sampler = new TerrainSampler(world.Map);
            EntityPoolView<BuildingData> buildings = world.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot) || buildings.Read(slot).Owner != local)
                {
                    continue;
                }

                int r = TowerSight.RadiusOf(world, slot, sampler);
                if (r <= 0)
                {
                    continue;
                }

                var tower = new Tower { Cell = world.Map.Metrics.CellOf(buildings.Read(slot).Transform.Position), Radius = r };
                ReadOnlySpan<EntityId> occupants = world.Rosters.Of(slot, RosterKind.Occupants);
                for (int i = 0; i < occupants.Length; i++)
                {
                    if (world.Entities.Units.TryRead(occupants[i], out int o))
                    {
                        UnitRole role = world.Definitions.Unit(world.Entities.Units.Read(o).Definition).Role;
                        tower.Warrior |= role == UnitRole.Warrior;
                        tower.Spy |= role == UnitRole.Spy;
                    }
                }

                _towers.Add(tower);
            }

            return _towers.Count > 0;
        }

        private static int Wrapped(int d, int side)
        {
            int half = side / 2;
            if (d > half)
            {
                return d - side;
            }

            return d < -half ? d + side : d;
        }
    }
}
