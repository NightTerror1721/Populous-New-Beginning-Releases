using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// <c>scenery.sinking</c>: scenery whose point the sea took sinks (the scenery's state 2). Once a turn each sinking piece:
    /// back on land, it stands again (state 1, on the ground); otherwise it goes down its definition's
    /// <see cref="SceneryDefinition.SinkRate"/>, is gone (<see cref="SceneryRemoval.Sunk"/>) at
    /// <see cref="SceneryDefinition.SinkDepth"/> below the ground, and tips toward the first octant (from straight ahead,
    /// turning right) whose point 512 units away is open sea (<see cref="SinkTilt"/>; the buildings' tilt rate and limit).
    /// <see cref="TryStart"/> sets it going after a height change or a whirlwind's drop.
    /// </summary>
    public sealed class ScenerySinking : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "scenery.sinking";

        /// <summary>How far from its point the sea is looked for (units; in the original: 0x200).</summary>
        public const int LookUnits = 512;

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public ScenerySinking(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <summary>
        /// Sets <paramref name="scenery"/> sinking when its definition sinks and its point is not land; one that sinks at once
        /// (rate 0, the wood pile) is removed. It is put on the ground first. False when it does not sink (or is already
        /// sinking or gone). A whirlwind's carried thing is the caller's to skip.
        /// </summary>
        public static bool TryStart(World world, EntityId scenery)
        {
            EntityRegistry entities = world.Entities;
            if (!entities.Scenery.IsAlive(scenery) || entities.Scenery.IsDestroyRequested(scenery))
            {
                return false;
            }

            ref SceneryData data = ref entities.Scenery.Get(scenery);
            SceneryDefinition definition = world.Definitions.Source.Scenery[data.Definition.Value];
            if (data.Sinking || !definition.Sinks || ShoreLand.IsLandAt(world.Map, data.Transform.Position))
            {
                return false;
            }

            if (definition.SinkRate <= 0)
            {
                Wood.Remove(world, scenery, SceneryRemoval.Sunk, world.Tick, world.Events);
                return true;
            }

            data.Sinking = true;
            int ground = new TerrainSampler(world.Map).HeightAt(data.Transform.Position);
            if (data.Transform.Altitude != ground)
            {
                entities.PlaceScenery(scenery, data.Transform.Position, ground, data.Transform.Heading, world.Tick);
            }

            return true;
        }

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if (context.Tick % _world.ActivityTicksPerTurn != 0)
            {
                return;
            }

            EntityPool<SceneryData> scenery = _world.Entities.Scenery;
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (scenery.IsAliveSlot(slot) && scenery.AtSlot(slot).Sinking)
                {
                    EntityId id = scenery.IdAt(slot);
                    if (!scenery.IsDestroyRequested(id) && !_world.Carries.IsCarried(id))
                    {
                        Step(id, context);
                    }
                }
            }
        }

        private void Step(EntityId id, SimContext context)
        {
            EntityRegistry entities = _world.Entities;
            MapGrid map = _world.Map;
            ref SceneryData data = ref entities.Scenery.Get(id);
            WorldCoord at = data.Transform.Position;
            int ground = new TerrainSampler(map).HeightAt(at);
            if (ShoreLand.IsLandAt(map, at))
            {
                // Back on land (the sea went down again): it stands (state 1).
                data.Sinking = false;
                entities.PlaceScenery(id, at, ground, data.Transform.Heading, context.Tick);
                return;
            }

            SceneryDefinition definition = _world.Definitions.Source.Scenery[data.Definition.Value];
            int altitude = data.Transform.Altitude - definition.SinkRate;
            entities.PlaceScenery(id, at, altitude, data.Transform.Heading, context.Tick);
            if (altitude <= ground - definition.SinkDepth)
            {
                Wood.Remove(_world, id, SceneryRemoval.Sunk, context.Tick, context.Events);
                return;
            }

            int octant = SeaOctant(map, at);
            if (octant >= 0)
            {
                GroundRules rules = _world.Definitions.Source.Economy.Ground;
                int pitch = data.Pitch;
                int roll = data.Roll;
                SinkTilt.Toward(octant << 8, ref pitch, ref roll, rules.TiltRate, rules.TiltMax);
                data.Pitch = (short)pitch;
                data.Roll = (short)roll;
            }
        }

        // The first octant whose point LookUnits away is open sea, or −1.
        private static int SeaOctant(MapGrid map, WorldCoord at)
        {
            MapMetrics metrics = map.Metrics;
            for (int octant = 0; octant < 8; octant++)
            {
                Angle way = Angle.FromSteps(octant << 8);
                var step = WorldOffset.FromUnits((int)(((long)way.Sin().Raw * LookUnits) >> 16), (int)(((long)way.Cos().Raw * LookUnits) >> 16));
                CellCoord cell = metrics.CellOf(metrics.Wrap(at + step));
                if (ShoreShapes.ClassOf(map.Cells[cell].Shore) == TerrainClass.Sea)
                {
                    return octant;
                }
            }

            return -1;
        }
    }
}
