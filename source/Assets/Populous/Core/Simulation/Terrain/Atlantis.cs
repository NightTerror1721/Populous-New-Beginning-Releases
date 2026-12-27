using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// The one saved Atlantis area of a match (level effects 89 / 90): heights and things, sunk and later raised. Hashed.
    /// </summary>
    public sealed class Atlantis : IStateHashable
    {
        private readonly World _world;
        private readonly List<(EntityKind Kind, DefinitionIndex Definition, TribeId Owner, int Dx, int Dz, int Heading)> _things =
            new List<(EntityKind, DefinitionIndex, TribeId, int, int, int)>();

        private ushort[] _heights;
        private CellCoord _corner;
        private int _size;
        private WorldCoord _centre;

        internal Atlantis(World world)
        {
            _world = world;
        }

        /// <summary>True when an area is saved and not yet restored.</summary>
        public bool HasSaved => _heights != null;

        /// <summary>Saves and sinks the area; false when one is saved already.</summary>
        public bool Save(WorldCoord centre, int size, int maxThings)
        {
            if (_heights != null)
            {
                return false;
            }

            MapMetrics metrics = _world.Map.Metrics;
            HeightLayer heights = _world.Map.Heights;
            CellCoord c = TerrainEditor.NearestPoint(metrics, centre);
            _corner = new CellCoord(c.X - (size / 2), c.Z - (size / 2));
            _size = size;
            _centre = centre;
            _heights = new ushort[size * size];
            _things.Clear();
            EntityRegistry entities = _world.Entities;
            var doomed = new List<EntityId>();
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    int x = _corner.X + i;
                    int z = _corner.Z + j;
                    _heights[(j * size) + i] = (ushort)heights[x, z];
                    int cell = metrics.CellIndex(new CellCoord(x, z));
                    for (int slot = entities.SceneryIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.SceneryIndex.Next(slot))
                    {
                        ref SceneryData item = ref entities.Scenery.AtSlot(slot);
                        Keep(EntityKind.Scenery, item.Definition, item.Owner, item.Transform, maxThings);
                        doomed.Add(entities.Scenery.IdAt(slot));
                    }

                    for (int slot = entities.UnitIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.UnitIndex.Next(slot))
                    {
                        ref UnitData unit = ref entities.Units.AtSlot(slot);
                        if (_world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman)
                        {
                            continue; // a shaman is not saved away: she drowns in the sunk area and is reborn (her life rules stay whole)
                        }

                        Keep(EntityKind.Unit, unit.Definition, unit.Owner, unit.Transform, maxThings);
                        doomed.Add(entities.Units.IdAt(slot));
                    }
                }
            }

            foreach (EntityId thing in doomed)
            {
                if (thing.Kind == EntityKind.Unit)
                {
                    _world.Harm.Disarm(thing, ref entities.Units.Get(thing));
                }

                entities.RequestDestroy(thing);
            }

            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    heights.Set(_corner.X + i, _corner.Z + j, 0);
                }
            }

            _world.TerrainAftermath.Mark(CellRegion.Around(c, (size / 2) + 1, metrics));
            return true;
        }

        /// <summary>One turn of the rise: each point 1/<paramref name="turnsLeft"/> of the way back.</summary>
        public void RaiseStep(int turnsLeft)
        {
            if (_heights == null)
            {
                return;
            }

            HeightLayer heights = _world.Map.Heights;
            for (int j = 0; j < _size; j++)
            {
                for (int i = 0; i < _size; i++)
                {
                    int x = _corner.X + i;
                    int z = _corner.Z + j;
                    int h = heights[x, z];
                    int want = _heights[(j * _size) + i];
                    if (h != want)
                    {
                        heights.Set(x, z, h + ((want - h) / turnsLeft));
                    }
                }
            }
        }

        /// <summary>Puts the heights back exactly and recreates the saved things; the area is no longer saved.</summary>
        public void Restore()
        {
            if (_heights == null)
            {
                return;
            }

            RaiseStep(1);
            var ground = new TerrainSampler(_world.Map);
            MapMetrics metrics = _world.Map.Metrics;
            foreach ((EntityKind kind, DefinitionIndex definition, TribeId owner, int dx, int dz, int heading) in _things)
            {
                WorldCoord at = metrics.Wrap(WorldCoord.FromUnits(_centre.UnitsX + dx, _centre.UnitsZ + dz));
                int height = ground.HeightAt(at);
                if (kind == EntityKind.Scenery)
                {
                    _world.Entities.TryCreateScenery(definition, owner, at, Angle.FromSteps(heading), height, 0, out _);
                }
                else
                {
                    _world.Entities.TryCreateUnit(definition, owner, at, Angle.FromSteps(heading), height, _world.Tick, out _);
                }
            }

            _world.Tribes.Recount(_world.Entities);
            _heights = null;
            _things.Clear();
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_heights == null ? 0 : _heights.Length);
            if (_heights == null)
            {
                return;
            }

            hasher.Add(_corner.X | (_corner.Z << 16));
            foreach (ushort h in _heights)
            {
                hasher.Add(h);
            }

            hasher.Add(_things.Count);
            foreach ((EntityKind kind, DefinitionIndex definition, TribeId owner, int dx, int dz, int heading) in _things)
            {
                hasher.Add((uint)kind | ((uint)definition.Value << 8) | ((uint)owner.Raw << 24));
                hasher.Add(dx);
                hasher.Add(dz);
                hasher.Add(heading);
            }
        }

        private void Keep(EntityKind kind, DefinitionIndex definition, TribeId owner, EntityTransform transform, int max)
        {
            if (_things.Count >= max)
            {
                return;
            }

            WorldOffset offset = _world.Map.Metrics.Offset(_centre, transform.Position);
            _things.Add((kind, definition, owner, offset.RawX >> WorldCoord.SubUnitBits, offset.RawZ >> WorldCoord.SubUnitBits, transform.Heading.Steps));
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_heights);
            writer.Add(_corner);
            writer.Add(_size);
            writer.Add(_centre);
            writer.Add(_things.Count);
            for (int i = 0; i < _things.Count; i++)
            {
                writer.Add((byte)_things[i].Kind);
                writer.Add(_things[i].Definition);
                writer.Add(_things[i].Owner);
                writer.Add(_things[i].Dx);
                writer.Add(_things[i].Dz);
                writer.Add(_things[i].Heading);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _heights, 1 << 24);
            _corner = reader.ReadCellCoord();
            _size = reader.ReadInt();
            _centre = reader.ReadWorldCoord();
            _things.Clear();
            int things = reader.ReadCount(1 << 20);
            for (int i = 0; i < things; i++)
            {
                var kind = (EntityKind)reader.ReadByte();
                DefinitionIndex definition = reader.ReadDefinitionIndex();
                TribeId owner = reader.ReadTribeId();
                int dx = reader.ReadInt();
                int dz = reader.ReadInt();
                _things.Add((kind, definition, owner, dx, dz, reader.ReadInt()));
            }
        }
    }
}
