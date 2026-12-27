using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Visibility
{
    /// <summary>
    /// Refreshes the fog of war once per turn (plan F13.12 D3; the 1.5 every 32 turns): sight partners from the alliances, then
    /// every source's stamp: people outside buildings and vehicles, buildings past their plan, owned vehicles. Only a source whose
    /// cell, radius or tribe changed touches the counts. Runs after <c>entities.release</c>, before <c>terrain.refresh</c>.
    /// </summary>
    public sealed class VisibilitySystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "visibility.refresh";

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            World world = context.World;
            if (world.Visibility.Enabled && context.Tick % world.ActivityTicksPerTurn == 0)
            {
                Refresh(world);
                world.Visibility.Memory?.Update(world);
            }
        }

        /// <summary>The layer of a match on <paramref name="metrics"/> under <paramref name="level"/>'s rules.</summary>
        public static VisibilityLayer LayerFor(MapMetrics metrics, LevelRules level, VisibilityRules rules)
        {
            int discs = Math.Max(rules.MaxSightCells, Math.Max(rules.StartRevealCells, rules.RevealAreaCells));
            return new VisibilityLayer(metrics, level, discs);
        }

        /// <summary>
        /// The start of a level: each tribe has explored a disc round its start point, the human seat everything with
        /// <see cref="LevelRules.HumanShamanSeesAll"/>, then every source is stamped.
        /// </summary>
        public static void AtLevelStart(World world, LevelDefinition level)
        {
            VisibilityLayer layer = world.Visibility;
            if (!layer.Enabled)
            {
                return;
            }

            VisibilityRules rules = world.Definitions.Source.Economy.Visibility;
            MapMetrics metrics = world.Map.Metrics;
            byte tribes = 0;
            for (int i = 0; i < level.Tribes.Count; i++)
            {
                LevelTribe tribe = level.Tribes[i];
                if (tribe.Id.IsNeutral)
                {
                    continue;
                }

                tribes |= (byte)(1 << tribe.Id.Index);
                layer.Reveal((byte)(1 << tribe.Id.Index), metrics.CellOf(tribe.StartPosition), rules.StartRevealCells, forever: false);
                if (level.StartsWithMapExplored(tribe))
                {
                    layer.ExploreAll(tribe.Id);
                }
            }

            Refresh(world);
            layer.Memory?.AtLevelStart(world, tribes);
        }

        /// <summary>Brings the layer of <paramref name="world"/> up to date with its sources (also at the match start).</summary>
        public static void Refresh(World world)
        {
            VisibilityLayer layer = world.Visibility;
            if (!layer.Enabled)
            {
                return;
            }

            layer.RefreshPartners(world.Relations);
            VisibilityRules rules = world.Definitions.Source.Economy.Visibility;
            var sampler = new TerrainSampler(world.Map);
            MapMetrics metrics = world.Map.Metrics;
            Units(world, layer, rules, sampler, metrics);
            Buildings(world, layer, rules, sampler, metrics);
            Vehicles(world, layer, rules, sampler, metrics);
        }

        /// <summary>A sight of <paramref name="sight"/> cells from ground <paramref name="height"/>: + sight per <c>heightPerSight</c>.</summary>
        public static int RadiusAt(int sight, int height, VisibilityRules rules)
        {
            if (sight <= 0)
            {
                return 0;
            }

            int radius = sight + (int)((long)sight * Math.Max(0, height) / rules.HeightPerSight);
            return Math.Min(radius, rules.MaxSightCells);
        }

        private static void Units(World world, VisibilityLayer layer, VisibilityRules rules, TerrainSampler sampler, in MapMetrics metrics)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            int end = Math.Max(units.HighWater, layer.StampCapacity(SightPools.Units));
            for (int slot = 0; slot < end; slot++)
            {
                if (slot >= units.HighWater || !units.IsAliveSlot(slot))
                {
                    layer.Track(SightPools.Units, slot, 0, 0, 0);
                    continue;
                }

                ref readonly UnitData unit = ref units.ReadAtSlot(slot);
                if (unit.Owner.IsNeutral || unit.Health <= 0 || unit.DeathPlusOne != 0 || !unit.Inside.IsNone)
                {
                    layer.Track(SightPools.Units, slot, 0, 0, 0);
                    continue;
                }

                WorldCoord position = unit.Transform.Position;
                int sight = world.Definitions.Unit(unit.Definition).Combat.SightCells;
                int radius = RadiusAt(sight, sampler.HeightAt(position), rules);
                layer.Track(SightPools.Units, slot, unit.Owner.Index, metrics.CellIndex(metrics.CellOf(position)), radius);
            }
        }

        private static void Buildings(World world, VisibilityLayer layer, VisibilityRules rules, TerrainSampler sampler, in MapMetrics metrics)
        {
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            int end = Math.Max(buildings.HighWater, layer.StampCapacity(SightPools.Buildings));
            for (int slot = 0; slot < end; slot++)
            {
                if (slot >= buildings.HighWater || !buildings.IsAliveSlot(slot))
                {
                    layer.Track(SightPools.Buildings, slot, 0, 0, 0);
                    continue;
                }

                ref readonly BuildingData building = ref buildings.ReadAtSlot(slot);
                if (building.Owner.IsNeutral || building.Phase == BuildingPhase.None || building.Phase == BuildingPhase.Plan)
                {
                    layer.Track(SightPools.Buildings, slot, 0, 0, 0);
                    continue;
                }

                WorldCoord position = building.Transform.Position;
                int radius = RadiusAt(rules.BuildingSightCells, sampler.HeightAt(position), rules);
                radius = Math.Max(radius, Math.Min(TowerSight.RadiusOf(world, slot, sampler), rules.MaxSightCells));
                layer.Track(SightPools.Buildings, slot, building.Owner.Index, metrics.CellIndex(metrics.CellOf(position)), radius);
            }
        }

        private static void Vehicles(World world, VisibilityLayer layer, VisibilityRules rules, TerrainSampler sampler, in MapMetrics metrics)
        {
            EntityPool<VehicleData> vehicles = world.Entities.Vehicles;
            int end = Math.Max(vehicles.HighWater, layer.StampCapacity(SightPools.Vehicles));
            for (int slot = 0; slot < end; slot++)
            {
                if (slot >= vehicles.HighWater || !vehicles.IsAliveSlot(slot))
                {
                    layer.Track(SightPools.Vehicles, slot, 0, 0, 0);
                    continue;
                }

                ref readonly VehicleData vehicle = ref vehicles.ReadAtSlot(slot);
                if (vehicle.Owner.IsNeutral || vehicle.Health <= 0)
                {
                    layer.Track(SightPools.Vehicles, slot, 0, 0, 0);
                    continue;
                }

                WorldCoord position = vehicle.Transform.Position;
                int radius = RadiusAt(rules.VehicleSightCells, sampler.HeightAt(position), rules);
                layer.Track(SightPools.Vehicles, slot, vehicle.Owner.Index, metrics.CellIndex(metrics.CellOf(position)), radius);
            }
        }
    }
}
