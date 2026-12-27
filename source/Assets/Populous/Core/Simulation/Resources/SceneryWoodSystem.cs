using System;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// <c>scenery.wood</c>: every <c>growEveryTurns</c> turns of each scenery (staggered by slot), a living tree below its
    /// units gains its growth points, a unit every <c>pointsPerUnit</c>; wood piles age and vanish after
    /// <c>pileLifetimeTurns</c>. Once per turn the regrowth records count down; a due one replants a small tree
    /// (<c>regrowStartUnits</c>) on the nearest good cell within <c>regrowSearchCells</c>, or tries again in
    /// <c>regrowRetryTurns</c>. Wood searches idle too long are freed and the forest index is rebuilt. No allocation.
    /// </summary>
    public sealed class SceneryWoodSystem : ISimSystem, ISavedState
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "scenery.wood";

        private readonly World _world;
        private bool _forestBuilt;

        /// <summary>Wood upkeep of the scenery of <paramref name="world"/>.</summary>
        public SceneryWoodSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            WoodRules rules = _world.Definitions.Source.Behaviour.Wood;
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            int period = Math.Max(1, rules.GrowEveryTurns) * ticksPerTurn;
            long tick = context.Tick;
            EntityPool<SceneryData> scenery = _world.Entities.Scenery;
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (!scenery.IsAliveSlot(slot) || ((tick + slot) % period) != 0)
                {
                    continue;
                }

                EntityId id = scenery.IdAt(slot);
                if (scenery.IsDestroyRequested(id))
                {
                    continue;
                }

                ref SceneryData item = ref scenery.AtSlot(slot);
                ref readonly SceneryStats stats = ref _world.Definitions.Scenery(item.Definition);
                if ((stats.Roles & SceneryRoles.Pile) != 0)
                {
                    item.Age += rules.GrowEveryTurns;
                    if (item.Age >= rules.PileLifetimeTurns)
                    {
                        Wood.Remove(_world, id, SceneryRemoval.Destroyed, tick, context.Events);
                    }

                    continue;
                }

                if (stats.WoodGrowth > 0 && item.Wood < stats.Wood && (_world.Ignition.Count == 0 || !_world.Ignition.IsBurning(id))) // burning (state 5): no growth
                {
                    item.Growth += stats.WoodGrowth;
                    if (item.Growth >= rules.PointsPerUnit)
                    {
                        item.Growth -= rules.PointsPerUnit;
                        item.Wood++;
                    }
                }
            }

            if ((tick % ticksPerTurn) != 0)
            {
                return;
            }

            Regrow(rules, tick, context);
            _world.WoodSearches.Tick(_world.WoodConsumers, rules.FetchIdleReleaseTurns);
            if (!_forestBuilt || ((tick / ticksPerTurn) % Math.Max(1, rules.GrowEveryTurns)) == 0)
            {
                _world.Forest.Rebuild(_world.Entities);
                _forestBuilt = true;
            }
        }

        private void Regrow(WoodRules rules, long tick, SimContext context)
        {
            TreeRegrowths regrowths = _world.TreeRegrowths;
            MapMetrics map = _world.Map.Metrics;
            for (int i = 0; i < regrowths.Count; i++)
            {
                if (!regrowths.CountDown(i))
                {
                    continue;
                }

                CellCoord from = map.CellAt(regrowths.CellAt(i));
                DefinitionIndex definition = regrowths.DefinitionAt(i);
                if (RegrowSpots.Find(_world, from, rules.RegrowSearchCells, out CellCoord spot))
                {
                    WorldCoord at = map.CellCenter(spot);
                    int altitude = new Terrain.TerrainSampler(_world.Map).HeightAt(at);
                    if (_world.Entities.TryCreateScenery(definition, TribeId.Neutral, at, Core.Mathematics.Angle.Zero, altitude, 0, out EntityId tree))
                    {
                        ref SceneryData item = ref _world.Entities.Scenery.Get(tree);
                        item.Wood = Math.Min(rules.RegrowStartUnits, _world.Definitions.Scenery(definition).Wood);
                        item.Growth = 0;
                        regrowths.RemoveAt(i);
                        i--;
                        continue;
                    }
                }

                regrowths.Retry(i, rules.RegrowRetryTurns);
            }
        }

        /// <summary>Saves whether the forest index was built (plan F17.3).</summary>
        void ISavedState.WriteState(StateWriter writer) => writer.Add(_forestBuilt);

        /// <summary>Restores what the save wrote.</summary>
        void ISavedState.ReadState(StateReader reader) => _forestBuilt = reader.ReadBool();
    }
}
