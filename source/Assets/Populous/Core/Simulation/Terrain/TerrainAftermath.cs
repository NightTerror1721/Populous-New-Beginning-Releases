using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// What follows a height change (plan F10.16), told of every refreshed region before buildings and navigation: scenery of
    /// the marked cells whose point is now sea starts sinking (<see cref="ScenerySinking.TryStart"/>). Then every standing
    /// piece of scenery in any refreshed region is put back on the ground under it (the notifier sets TF 4 on every thing of
    /// the square, and the scenery's next update): trees, rocks, fires, heads follow the land. People under the sea drown on
    /// their own turn (<see cref="Behaviours.Activities.DrowningActivity"/>).
    /// </summary>
    public sealed class TerrainAftermath : ITerrainChangeSink, IStateHashable
    {
        private readonly World _world;
        private readonly List<EntityId> _found = new List<EntityId>(16);
        private CellRegion _marked;
        private bool _hasMarked;

        internal TerrainAftermath(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>The next sink (buildings, then navigation).</summary>
        internal ITerrainChangeSink Next { get; set; }

        /// <summary>
        /// Marks cells changed by a terrain spell or tool (the original's notified region, the pieces' <c>refresh</c>): only
        /// marked cells get the aftermath.
        /// </summary>
        public void Mark(CellRegion cells)
        {
            _marked = _hasMarked ? _marked.Union(cells, _world.Map.Metrics) : cells;
            _hasMarked = true;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_hasMarked ? 1 : 0);
            if (_hasMarked)
            {
                hasher.Add(_marked.Origin.X | (_marked.Origin.Z << 16));
                hasher.Add(_marked.Width | (_marked.Height << 16));
            }
        }

        /// <inheritdoc />
        public void OnTerrainRefreshed(CellRegion cells, CellBlockSet changedBlocks)
        {
            if (_hasMarked)
            {
                _hasMarked = false;
                Settle(_marked.Expand(1, _world.Map.Metrics));
            }

            Ground(cells.Expand(1, _world.Map.Metrics));
            Next?.OnTerrainRefreshed(cells, changedBlocks);
        }

        private void Ground(CellRegion area)
        {
            MapMetrics metrics = _world.Map.Metrics;
            EntityRegistry entities = _world.Entities;
            var sampler = new TerrainSampler(_world.Map);
            for (int i = 0; i < area.Count; i++)
            {
                int cell = metrics.CellIndex(area.CellAt(i, metrics));
                for (int slot = entities.SceneryIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.SceneryIndex.Next(slot))
                {
                    ref SceneryData data = ref entities.Scenery.AtSlot(slot);
                    int ground = sampler.HeightAt(data.Transform.Position);
                    if (data.Transform.Altitude == ground || data.Sinking)
                    {
                        continue;
                    }

                    EntityId thing = entities.Scenery.IdAt(slot);
                    if (!entities.Scenery.IsDestroyRequested(thing) && !_world.Carries.IsCarried(thing))
                    {
                        // Same position: the piece stays in this cell's list.
                        entities.PlaceScenery(thing, data.Transform.Position, ground, data.Transform.Heading, _world.Tick);
                    }
                }
            }
        }

        private void Settle(CellRegion area)
        {
            MapMetrics metrics = _world.Map.Metrics;
            EntityRegistry entities = _world.Entities;
            for (int i = 0; i < area.Count; i++)
            {
                int cell = metrics.CellIndex(area.CellAt(i, metrics));
                _found.Clear();
                for (int slot = entities.SceneryIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.SceneryIndex.Next(slot))
                {
                    _found.Add(entities.Scenery.IdAt(slot));
                }

                foreach (EntityId thing in _found)
                {
                    if (!_world.Carries.IsCarried(thing))
                    {
                        ScenerySinking.TryStart(_world, thing);
                    }
                }
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_marked);
            writer.Add(_hasMarked);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            _marked = reader.ReadCellRegion(_world.Map.Metrics);
            _hasMarked = reader.ReadBool();
        }
    }
}
