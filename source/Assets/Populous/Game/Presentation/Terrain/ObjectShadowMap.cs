using System;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Terrain;
using Populous.Simulation.Visibility;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// The objects' ground shadows (1.5 ObjectShadow): per cell 0 … 15, the sum of the definitions' <c>mapShadow</c> of the
    /// building whose body covers it (scaled by stage / 3 while it is built, unless it is an upgrade stage) and of the scenery
    /// on it. The terrain adds it to the light of the cell's grid point (its min corner), so the soft patch follows the ground
    /// and sits half a cell towards the map origin, one cell larger than the object. Rebuilt when building or scenery events
    /// arrive. View only.
    /// </summary>
    public sealed class ObjectShadowMap : ISimEventListener
    {
        private readonly MapMetrics _metrics;
        private byte[] _values;
        private byte[] _scratch;
        private bool _dirty = true;
        private int _sightVersion = int.MinValue;
        private Populous.Core.Identity.TribeId _viewer;

        /// <summary>A map for a world of <paramref name="metrics"/>.</summary>
        public ObjectShadowMap(MapMetrics metrics)
        {
            _metrics = metrics;
            _values = new byte[metrics.CellCount];
            _scratch = new byte[metrics.CellCount];
        }

        /// <summary>
        /// What the viewer is shown under the grey fog (F13.12; null: everything): things out of sight cast the shadow of what the
        /// viewer remembers of them.
        /// </summary>
        public Populous.Presentation.Fog.ViewerSight Sight { get; set; }

        /// <summary>Shadow of the grid point (<paramref name="x"/>, <paramref name="z"/>), 0 … 15.</summary>
        public int this[int x, int z] => _values[(x & _metrics.CellMask) + ((z & _metrics.CellMask) << _metrics.CellShift)];

        /// <summary>True when an event may have changed the shadows since the last <see cref="TryRebuild"/>.</summary>
        public bool IsDirty => _dirty;

        /// <inheritdoc />
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            foreach (SimEvent simEvent in events)
            {
                if (MovesShadows(simEvent.Kind))
                {
                    _dirty = true;
                    return;
                }
            }
        }

        // Events that add, remove or move a shadow caster or change a building's stage (taking wood from a tree does not).
        private static bool MovesShadows(SimEventKind kind) =>
            kind == SimEventKinds.EntityCreated || kind == SimEventKinds.EntityDestroyed || kind == SimEventKinds.SceneryRemoved
            || kind == SimEventKinds.WoodDropped || kind == SimEventKinds.BuildingPlaced || kind == SimEventKinds.BuildingRemoved
            || kind == SimEventKinds.BuildingStarted || kind == SimEventKinds.BuildingStage
            || kind == SimEventKinds.BuildingCompleted || kind == SimEventKinds.SiteCreated || kind == SimEventKinds.SiteMoved
            || kind == SimEventKinds.SiteRemoved;

        /// <summary>
        /// Recomputes the shadows from <paramref name="world"/> when dirty; true with the changed points' bounding
        /// <paramref name="changed"/> region when any value moved.
        /// </summary>
        public bool TryRebuild(IWorldView world, out CellRegion changed)
        {
            changed = default;
            if (Sight != null && (Sight.Version != _sightVersion || Sight.Viewer != _viewer))
            {
                _dirty = true;
                _sightVersion = Sight.Version;
                _viewer = Sight.Viewer;
            }

            if (!_dirty || world == null)
            {
                return false;
            }

            _dirty = false;
            Array.Clear(_scratch, 0, _scratch.Length);
            AddBuildings(world);
            AddScenery(world);
            int side = _metrics.CellsPerSide;
            int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
            for (int i = 0; i < _scratch.Length; i++)
            {
                if (_scratch[i] != _values[i])
                {
                    int x = i & _metrics.CellMask;
                    int z = i >> _metrics.CellShift;
                    minX = Math.Min(minX, x);
                    minZ = Math.Min(minZ, z);
                    maxX = Math.Max(maxX, x);
                    maxZ = Math.Max(maxZ, z);
                }
            }

            byte[] swap = _values;
            _values = _scratch;
            _scratch = swap;
            if (minX > maxX)
            {
                return false;
            }

            // A point lights the four cells around it: widen the region by one backwards, to the cells whose far corner moved.
            changed = new CellRegion(_metrics.WrapCell(minX - 1, minZ - 1), Math.Min(side, maxX - minX + 2), Math.Min(side, maxZ - minZ + 2),
                _metrics);
            return true;
        }

        private void AddBuildings(IWorldView world)
        {
            var buildings = world.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                if (Sight == null || !Sight.Hides(building.Owner, building.Transform.Position))
                {
                    AddBuilding(world, in building);
                }
            }

            MemoryRecords<BuildingData> known = Sight?.Buildings;
            for (int slot = 0; known != null && slot < known.HighWater; slot++)
            {
                if (!known.IdAt(slot).IsNone && Sight.Hides(known.At(slot).Owner, known.At(slot).Transform.Position))
                {
                    AddBuilding(world, in known.At(slot));
                }
            }
        }

        private void AddBuilding(IWorldView world, in BuildingData building)
        {
            BuildingStats stats = world.Definitions.Building(building.Definition);
            int shadow = stats.Definition.MapShadow;
            if (building.Phase == BuildingPhase.Plan || building.Phase == BuildingPhase.Construction)
            {
                // A building being built (state 1) darkens by its stage / 3, an upgrade stage fully.
                shadow = stats.IsUpgradeStage ? shadow : shadow * Math.Min(3, (int)building.Stage) / 3;
            }

            if (shadow <= 0)
            {
                return;
            }

            CellCoord anchor = _metrics.CellOf(building.Transform.Position);
            ReadOnlySpan<FootprintCell> cells = stats.Footprint.Cells(FootprintStats.QuarterOf(building.Transform.Heading));
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i].Has(FootprintCellFlags.Body))
                {
                    Add(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z, shadow);
                }
            }
        }

        private void AddScenery(IWorldView world)
        {
            var scenery = world.Entities.Scenery;
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (!scenery.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly SceneryData item = ref scenery.Read(slot);
                if (Sight == null || !Sight.Hides(item.Owner, item.Transform.Position))
                {
                    AddItem(world, in item);
                }
            }

            MemoryRecords<SceneryData> known = Sight?.Scenery;
            for (int slot = 0; known != null && slot < known.HighWater; slot++)
            {
                if (!known.IdAt(slot).IsNone && Sight.Hides(known.At(slot).Owner, known.At(slot).Transform.Position)) // own ones are cast live
                {
                    AddItem(world, in known.At(slot));
                }
            }
        }

        private void AddItem(IWorldView world, in SceneryData item)
        {
            int shadow = world.Definitions.Scenery(item.Definition).MapShadow;
            if (shadow > 0)
            {
                CellCoord cell = _metrics.CellOf(item.Transform.Position);
                Add(cell.X, cell.Z, shadow);
            }
        }

        private void Add(int x, int z, int shadow)
        {
            int index = (x & _metrics.CellMask) + ((z & _metrics.CellMask) << _metrics.CellShift);
            _scratch[index] = (byte)Math.Min(BuildingDefinition.MaxMapShadow, _scratch[index] + shadow);
        }
    }
}
