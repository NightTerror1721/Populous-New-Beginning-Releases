using System;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// <c>buildings.ground</c>: once in <c>ground.checkEveryTurns</c> of its turns (every turn for one that cannot sink) every
    /// uneven building, finished or being built, checks its level points against their average (at least 1; the building stands
    /// at that height from then on; a coastal building keeps its height, its sea-level points 0): more than
    /// <c>ground.sinkShare32</c>/32 of the points under water sinks it (when it can sink); a point off by more than the
    /// definition's explode limit collapses it (explode, a building being built too); else each point steps <c>settleStep</c>
    /// toward the target, but while the water countdown (<see cref="BuildingData.WaterGrace"/>) is 2 or more a point at sea
    /// level stays, so land lowered under it (erosion, a lowering tool) can sink it; with nothing off it is even again and its
    /// level points lose <see cref="FootprintCellState.GroundChanged"/> (the model stops bending with the land). Runs before
    /// the entity release; the terrain refresh at the end of the tick marks the buildings its changes touch
    /// (<see cref="BuildingGround"/>).
    /// </summary>
    public sealed class BuildingGroundSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "buildings.ground";

        private readonly World _world;

        /// <summary>The system for <paramref name="world"/>.</summary>
        public BuildingGroundSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            int every = Math.Max(1, _world.Definitions.Source.Economy.Ground.CheckEveryTurns);
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref BuildingData building = ref buildings.AtSlot(slot);
                if (!BuildingTurn.IsTurnTick(context.Tick, building.TurnSeed, ticksPerTurn) || !building.Uneven || !BuildingGround.FollowsGround(building.Phase) || buildings.IsDestroyRequested(buildings.IdAt(slot)))
                {
                    continue;
                }

                if (!BuildingTurn.Every(BuildingTurn.Own(context.Tick, building.TurnSeed, ticksPerTurn), every) && _world.Definitions.Building(building.Definition).Definition.CanSink)
                {
                    continue; // its check turn: once in four (the vault and the prison every turn)
                }

                Check(slot, ref building, BuildingTurn.Own(context.Tick, building.TurnSeed, ticksPerTurn));
            }
        }

        private void Check(int slot, ref BuildingData building, long own)
        {
            BuildingStats stats = _world.Definitions.Building(building.Definition);
            GroundRules rules = _world.Definitions.Source.Economy.Ground;
            MapMetrics metrics = _world.Map.Metrics;
            CellCoord anchor = metrics.CellOf(building.Transform.Position);
            ReadOnlySpan<FootprintCell> cells = stats.Footprint.Cells(FootprintStats.QuarterOf(building.Transform.Heading));
            HeightLayer heights = _world.Map.Heights;

            // The target: the average of the level points (at least 1), or the building's own height on the coast.
            long sum = 0;
            int points = 0;
            int water = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (!IsLevelPoint(cells[i].Flags))
                {
                    continue;
                }

                int height = heights[anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z];
                sum += height;
                points++;
                water += height <= 0 ? 1 : 0;
            }

            if (points == 0)
            {
                building.Uneven = false;
                return;
            }

            bool coastal = stats.Has(BuildingRoles.Coastal);
            int average = coastal ? building.TargetHeight : (int)Math.Max(1, sum / points);
            if (!coastal && building.Transform.Altitude != average)
            {
                _world.Entities.PlaceBuilding(_world.Entities.Buildings.IdAt(slot), building.Transform.Position, average, building.Transform.Heading, _world.Tick);
                building = ref _world.Entities.Buildings.AtSlot(slot);
            }

            if (stats.Definition.CanSink)
            {
                // A change in the count under water starts the water countdown, which runs down to 1 a check.
                if (building.WaterPoints != water)
                {
                    building.WaterGrace = (byte)Math.Min(byte.MaxValue, Math.Max(0, rules.WaterGraceTurns));
                    building.WaterPoints = (short)water;
                }

                if (building.WaterGrace > 1)
                {
                    building.WaterGrace--;
                }

                if (water * 32 > rules.SinkShare32 * points)
                {
                    building.Uneven = false;
                    BuildingDamage.StartCollapse(_world, _world.Entities.Buildings.IdAt(slot), CollapseCause.Sink);
                    return;
                }
            }

            // Settle: every point a step toward the target, but while the water countdown is 2 or more not a point at sea
            // level (so land sinking under a building is not lifted back at once). A point too far off explodes it.
            int limit = stats.Definition.ExplodeLimit;
            int step = Math.Max(1, stats.Definition.SettleStep);
            bool holdWater = building.WaterGrace >= 2;
            bool off = false;
            building.TargetHeight = average;
            for (int i = 0; i < cells.Length; i++)
            {
                if (!IsLevelPoint(cells[i].Flags))
                {
                    continue;
                }

                int target = coastal && (cells[i].Flags & FootprintCellFlags.SeaLevel) != 0 ? 0 : average;
                CellCoord point = metrics.WrapCell(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z);
                int height = heights[point.X, point.Z];
                if (height == target)
                {
                    continue;
                }

                off = true;
                if (limit > 0 && Math.Abs(height - target) > limit)
                {
                    // Still uneven: it is drawn bent and its faces fly from the bent model.
                    BuildingDamage.StartCollapse(_world, _world.Entities.Buildings.IdAt(slot), CollapseCause.Explode);
                    return;
                }

                if (holdWater && height <= 0)
                {
                    continue;
                }

                int move = Math.Min(step, Math.Abs(target - height));
                heights.Set(point.X, point.Z, height + (target < height ? -move : move));
            }

            // Uneven until no point is off (the original clears its flag only then).
            building.Uneven = off;
            if (!off)
            {
                for (int i = 0; i < cells.Length; i++)
                {
                    if (IsLevelPoint(cells[i].Flags))
                    {
                        _world.Footprints.SetGroundChanged(metrics.WrapCell(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z), false);
                    }
                }
            }

            // A coastal building checks its water channel once even again, and while still settling once in channelCheckEvery
            // of its turns (boathouses 13 / 14): no water access and no dig on its cell → the dig.
            if (coastal && (!off || BuildingTurn.Every(own, Math.Max(1, rules.ChannelCheckEvery))))
            {
                DigChannelIfShut(in building, stats);
            }
        }

        private void DigChannelIfShut(in BuildingData building, BuildingStats stats)
        {
            if (stats.Definition.ChannelEffect == null || !_world.Definitions.Content.TryFindEffect(stats.Definition.ChannelEffect, out int effect))
            {
                return;
            }

            int cell = _world.Map.Metrics.CellIndex(_world.Map.Metrics.CellOf(building.Transform.Position));
            if (Effects.OwnEffects.AnyOnCell(_world, cell, effect)
                || WaterChannel.HasAccess(_world, in building, _world.Definitions.Source.Economy.Ground.ChannelLength))
            {
                return;
            }

            _world.EffectServices.Spawner.Spawn(effect, new Effects.EffectSpawn { Owner = building.Owner, Target = building.Transform.Position });
        }

        private static bool IsLevelPoint(FootprintCellFlags flags) => (flags & (FootprintCellFlags.Level | FootprintCellFlags.SeaLevel)) != 0;
    }
}
